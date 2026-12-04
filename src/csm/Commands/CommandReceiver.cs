using System.IO;
using CSM.API;
using CSM.API.Commands;
using CSM.Commands.Data.Internal;
using CSM.Commands.Handler.Internal;
using CSM.API.Networking.Status;
using CSM.Helpers;
using CSM.Networking;
using LiteNetLib;

namespace CSM.Commands
{
    public static class CommandReceiver
    {
        private class BufferedCommand
        {
            public CommandHandler Handler;
            public CommandBase Command;
        }

        private static readonly System.Collections.Generic.List<BufferedCommand> _loadingBuffer =
            new System.Collections.Generic.List<BufferedCommand>();

        private static bool ShouldBufferWhileLoading(CommandBase cmd)
        {
            if (MultiplayerManager.Instance.CurrentRole != MultiplayerRole.Client)
                return false;

            if (cmd is WorldTransferCommand)
                return false;

            ClientStatus status = MultiplayerManager.Instance.CurrentClient.Status;
            if (status == ClientStatus.Loading)
                return true;

            // Transfer in progress: the save was already created, so later commands are not part of it
            return status == ClientStatus.Downloading &&
                   CommandInternal.Instance.GetCommandHandler<WorldTransferCommand, WorldTransferHandler>().WorldFileCombiner != null;
        }

        /// <summary>
        ///     Applies all commands that were received while the world was loading.
        ///     Must be called on the simulation thread after the level was loaded.
        /// </summary>
        public static void ReplayLoadingBuffer()
        {
            BufferedCommand[] commands;
            lock (_loadingBuffer)
            {
                commands = _loadingBuffer.ToArray();
                _loadingBuffer.Clear();
            }

            if (commands.Length > 0)
            {
                Log.Info($"Applying {commands.Length} commands received while loading the world.");
            }

            foreach (BufferedCommand buffered in commands)
            {
                try
                {
                    if (!TransactionHandler.CheckReceived(buffered.Handler, buffered.Command))
                    {
                        buffered.Handler.Parse(buffered.Command);
                    }
                }
                catch (System.Exception ex)
                {
                    Log.Error($"Failed to apply buffered {buffered.Command.GetType().Name}", ex);
                }

                IdCollisionHelper.AfterCommand(buffered.Command.SenderId);
            }
        }

        public static void ClearLoadingBuffer()
        {
            lock (_loadingBuffer)
            {
                _loadingBuffer.Clear();
            }
        }

        /// <summary>
        ///     This method is used to parse an incoming message on the client
        ///     and execute the appropriate actions.
        /// </summary>
        /// <param name="reader">The incoming packet including the command type byte.</param>
        /// <param name="peer">The peer object of the sending client.</param>
        /// <returns>If the command should be forwarded to other clients.</returns>
        public static bool Parse(NetPacketReader reader, NetPeer peer)
        {
            Parse(reader, out CommandHandler handler, out CommandBase cmd);

            if (handler == null)
            {
                return false;
            }

            // While the client receives and loads the world, commands that were sent after the save
            // was created must not be applied to the old world (they were lost before, causing a
            // desync for everything built during a join or /sync). Buffer and replay them after loading.
            if (ShouldBufferWhileLoading(cmd))
            {
                lock (_loadingBuffer)
                {
                    _loadingBuffer.Add(new BufferedCommand { Handler = handler, Command = cmd });
                }
                return false;
            }

            // Handle connection request as special case
            if (cmd.GetType() == typeof(ConnectionRequestCommand))
            {
                ((ConnectionRequestHandler)handler).HandleOnServer((ConnectionRequestCommand)cmd, peer);
                return false;
            }

            // Make sure we know about the connected client on the server
            if (MultiplayerManager.Instance.CurrentRole == MultiplayerRole.Server && !MultiplayerManager.Instance.CurrentServer.ConnectedPlayers.ContainsKey(peer.Id))
            {
                Log.Warn("Client tried to send packet but never joined with a ConnectionRequestCommand. Ignoring...");
                return false;
            }

            if (TransactionHandler.CheckReceived(handler, cmd))
            {
                return handler.RelayOnServer;
            }

            handler.Parse(cmd);
            IdCollisionHelper.AfterCommand(cmd.SenderId);

            return handler.RelayOnServer;
        }

        /// <summary>
        ///     This method is used to extract the command type from an incoming message
        ///     and return the matching handler object.
        /// </summary>
        /// <param name="reader">The incoming packet including the command type byte.</param>
        /// <param name="handler">This returns the command handler object. May be null if the command was not found.</param>
        /// <param name="cmd">This returns the command data object.</param>
        private static void Parse(NetPacketReader reader, out CommandHandler handler, out CommandBase cmd)
        {
            cmd = Deserialize(reader.GetRemainingBytes());

            Log.Debug($"Received {cmd.GetType().Name}");

            handler = CommandInternal.Instance.GetCommandHandler(cmd.GetType());
            if (handler == null)
            {
                Log.Error($"Command {cmd.GetType().Name} not found!");
                return;
            }
        }

        /// <summary>
        ///     Deserialize the command from a byte array.
        /// </summary>
        /// <param name="message">A byte array of the message</param>
        /// <returns>The deserialized command.</returns>
        private static CommandBase Deserialize(byte[] message)
        {
            CommandBase result;

            using (MemoryStream stream = new MemoryStream(message))
            {
                result = (CommandBase)CommandInternal.Instance.Model.Deserialize(stream, null, typeof(CommandBase));
            }

            return result;
        }
    }
}

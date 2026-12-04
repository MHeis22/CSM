using System.Collections.Generic;
using System.Linq;
using CSM.API;
using CSM.API.Commands;
using CSM.API.Networking;
using CSM.API.Networking.Status;
using CSM.Commands.Data.Internal;
using CSM.Networking;

namespace CSM.Commands.Handler.Internal
{
    public class RequestWorldTransferHandler : CommandHandler<RequestWorldTransferCommand>
    {
        // /sync requests that arrived while another player was joining. Starting a second
        // transfer then overwrote the first one and left a player stuck at 0% forever.
        private static readonly List<int> _pending = new List<int>();

        public RequestWorldTransferHandler()
        {
            TransactionCmd = false;
            RelayOnServer = false;
        }

        protected override void Handle(RequestWorldTransferCommand command)
        {
            if (!_pending.Contains(command.SenderId))
            {
                _pending.Add(command.SenderId);
            }

            // Started from Server.ProcessEvents as soon as nobody else is joining
            ProcessPending();
        }

        /// <summary>
        ///     Starts the next queued world transfer if no other player is joining.
        /// </summary>
        public static void ProcessPending()
        {
            if (_pending.Count == 0)
                return;

            Server server = MultiplayerManager.Instance.CurrentServer;
            if (server == null || MultiplayerManager.Instance.GameBlocked ||
                ConnectionRequestHandler.WorldLoadingPlayer != null ||
                server.ConnectedPlayers.Values.Any(p => p.Status != ClientStatus.Connected))
            {
                return;
            }

            int senderId = _pending[0];
            _pending.RemoveAt(0);

            if (!server.ConnectedPlayers.TryGetValue(senderId, out CSMPlayer newPlayer))
            {
                Log.Warn($"Received world transfer request from unknown player {senderId}.");
                return;
            }

            ConnectionRequestHandler.PrepareWorldLoad(newPlayer);
        }

        public static void ClearPending()
        {
            _pending.Clear();
        }

        public override void OnClientDisconnect(Player player)
        {
            if (player is CSMPlayer csmPlayer)
            {
                _pending.Remove(csmPlayer.NetPeer.Id);
            }
        }
    }
}

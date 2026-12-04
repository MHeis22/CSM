using System;
using ColossalFramework;
using ColossalFramework.UI;
using CSM.API;
using CSM.API.Commands;
using CSM.API.Networking.Status;
using CSM.Commands;
using CSM.Commands.Data.Internal;
using CSM.Networking;
using ArrayHandler = CSM.BaseGame.Injections.ArrayHandler;

namespace CSM.Helpers
{
    /// <summary>
    ///     Reacts to id collisions (a received object whose id is already used locally).
    ///     The object is then created with another id, so the games disagree about ids from
    ///     that point on. Instead of asking the players to restart the session, the affected
    ///     client re-downloads the city automatically.
    /// </summary>
    public static class IdCollisionHelper
    {
        private static volatile bool _resyncPending;

        /// <summary>
        ///     Called on the simulation thread after a received command was applied.
        /// </summary>
        /// <param name="senderId">The player that sent the command (-1 = server, -2 = unknown)</param>
        public static void AfterCommand(int senderId)
        {
            if (!ArrayHandler.TakeCollisions())
                return;

            MultiplayerRole role = MultiplayerManager.Instance.CurrentRole;
            if (role == MultiplayerRole.Client)
            {
                RequestOwnResync();
            }
            else if (role == MultiplayerRole.Server)
            {
                Server server = MultiplayerManager.Instance.CurrentServer;
                if (senderId >= 0 && server != null && server.ConnectedPlayers.TryGetValue(senderId, out CSMPlayer player))
                {
                    Log.Warn($"Id collision with a command of {player.Username}, asking them to resync.");
                    Chat.Instance?.PrintGameMessage(Chat.MessageType.Warning,
                        $"Out of sync with {player.Username} (id collision). Their game will re-download the city.");
                    CommandInternal.Instance.SendToClient(player, new ResyncRequestCommand());
                }
                else
                {
                    Log.Warn("Id collision detected, but the sender is unknown.");
                }
            }
        }

        /// <summary>
        ///     Re-downloads the city as soon as possible (client only).
        /// </summary>
        public static void RequestOwnResync()
        {
            if (MultiplayerManager.Instance.CurrentRole != MultiplayerRole.Client || _resyncPending)
                return;

            // Already re-downloading (the host and this game may both detect the same collision)
            if (MultiplayerManager.Instance.CurrentClient.Status != ClientStatus.Connected)
                return;

            _resyncPending = true;
            Log.Warn("Id collision detected, re-downloading the city.");
            Chat.Instance?.PrintGameMessage(Chat.MessageType.Warning,
                "Out of sync with the host (id collision). Re-downloading the city...");
        }

        /// <summary>
        ///     Called at the end of every simulation tick. Starts a pending resync once nobody else is joining.
        /// </summary>
        public static void Tick()
        {
            // Collisions while applying something that is not tracked per sender
            AfterCommand(-2);

            if (!_resyncPending)
                return;

            if (MultiplayerManager.Instance.CurrentRole != MultiplayerRole.Client)
            {
                _resyncPending = false;
                return;
            }

            if (MultiplayerManager.Instance.GameBlocked ||
                MultiplayerManager.Instance.CurrentClient.Status != ClientStatus.Connected)
                return;

            _resyncPending = false;
            MultiplayerManager.QueueMainThread(() => StartResync());
        }

        /// <summary>
        ///     Requests the save game from the server, like the /sync chat command. Main thread only.
        /// </summary>
        public static bool StartResync()
        {
            if (MultiplayerManager.Instance.CurrentRole != MultiplayerRole.Client ||
                MultiplayerManager.Instance.CurrentClient.Status != ClientStatus.Connected)
                return false;

            if (MultiplayerManager.Instance.GameBlocked)
                return false;

            MultiplayerManager.Instance.CurrentClient.Status = ClientStatus.Downloading;

            // Get random instance of a panel and close all overlays
            UIView.GetAView()?.panelsLibrary.Get<LoadPanel>("LoadPanel")?.CloseEverything();

            MultiplayerManager.Instance.BlockGameReSync();

            Command.SendToServer(new RequestWorldTransferCommand());
            return true;
        }

        public static void Reset()
        {
            _resyncPending = false;
            ArrayHandler.TakeCollisions();
        }
    }
}

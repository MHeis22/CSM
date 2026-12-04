using CSM.API;
using CSM.API.Commands;
using CSM.API.Networking.Status;
using CSM.Commands.Data.Internal;
using CSM.Helpers;
using CSM.Networking;

namespace CSM.Commands.Handler.Internal
{
    public class WorldTransferHandler : CommandHandler<WorldTransferCommand>
    {
        public WorldFileCombiner WorldFileCombiner { get; private set; }
        
        public WorldTransferHandler()
        {
            TransactionCmd = false;
        }

        protected override void Handle(WorldTransferCommand command)
        {
            if (MultiplayerManager.Instance.CurrentClient.Status == ClientStatus.Downloading)
            {
                if (WorldFileCombiner == null || command.NewTransfer)
                {
                    if (!command.NewTransfer)
                    {
                        Log.Error("Initiated new world transfer without new transfer flag.");
                    }
                    WorldFileCombiner = new WorldFileCombiner(command.WorldSlice, command.RemainingBytes);
                }
                else
                {
                    WorldFileCombiner.AddSlice(command.WorldSlice, command.RemainingBytes);
                }
                if (WorldFileCombiner.RemainingBytes == 0)
                {
                    Log.Info("World has been received, preparing to load world.");
                    
                    MultiplayerManager.Instance.CurrentClient.Status = ClientStatus.Loading;
                    
                    MultiplayerManager.Instance.CurrentClient.StopMainMenuEventProcessor();

                    try
                    {
                        SaveHelpers.LoadLevel(WorldFileCombiner.GetWorldFile());
                    }
                    catch (System.Exception ex)
                    {
                        // Otherwise the client stays in the Loading state forever and the host stays blocked
                        Log.Error("Failed to load the received world", ex);
                        CleanUp();
                        MultiplayerManager.Instance.CurrentClient.Disconnect();
                        return;
                    }
                    
                    MultiplayerManager.Instance.UnblockGame();
                    
                    // See LoadingExtension for events after level loaded

                    CleanUp();
                }
            }
        }

        public void CleanUp()
        {
            WorldFileCombiner = null;
        }
    }
}

using System;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using CSM.API.Commands;
using CSM.API.Networking.Status;
using ArrayHandler = CSM.BaseGame.Injections.ArrayHandler;
using ResourceCommandHandler = CSM.BaseGame.Injections.ResourceCommandHandler;
using ZoneSyncState = CSM.BaseGame.Injections.ZoneSyncState;
using CSM.Commands;
using CSM.Commands.Data.Internal;
using CSM.Commands.Handler.Game;
using CSM.Helpers;
using CSM.Injections;
using CSM.Mods;
using CSM.Networking;
using CSM.Panels;
using ICities;
using Object = UnityEngine.Object;

namespace CSM.Extensions
{
    public class LoadingExtension : LoadingExtensionBase
    {
        public override void OnReleased()
        {
            // Stop everything
            MultiplayerManager.Instance.StopEverything();

            base.OnReleased();
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);

            ModSupport.Instance.OnLevelLoaded(mode);

            // Reset before queueing the client's event processing below, so the reset can't
            // race with (and wipe the state of) commands applied on the simulation thread
            ResetData();

            // When Client loads level then we process events to check if we are timed out while loading (not Client
            // anymore). After that we return, because Client disconnect unloads level.
            if (MultiplayerManager.Instance.CurrentRole == MultiplayerRole.Client)
            {
                Singleton<SimulationManager>.instance.m_ThreadingWrapper.QueueSimulationThread(() =>
                {
                    MultiplayerManager.Instance.ProcessEvents();
                    if (MultiplayerManager.Instance.CurrentRole != MultiplayerRole.Client)
                    {
                        return;
                    }

                    MultiplayerManager.Instance.CurrentClient.Status = ClientStatus.Connected;

                    // Apply what happened in the game while we were downloading/loading the world
                    CommandReceiver.ReplayLoadingBuffer();

                    CommandInternal.Instance.SendToServer(new ClientLevelLoadedCommand());
                });
            }

            // Add the chat log
            UIView.GetAView().AddUIComponent(typeof(ChatLogPanel));

            // Setup Pause menu.
            PauseMenuHandler.CreateOrUpdateMultiplayerButton();

            // Show release notes if not shown for this version
            Version version = Assembly.GetAssembly(typeof(CSM)).GetName().Version;
            string strVersion = $"{version.Major}.{version.Minor}";
            if (string.Compare(strVersion, CSM.Settings.LastSeenReleaseNotes) > 0)
            {
                MessagePanel panel = PanelManager.ShowPanel<MessagePanel>();
                if (panel)
                {
                    panel.DisplayReleaseNotes();
                    CSM.Settings.LastSeenReleaseNotes.value = strVersion;
                }
            }
        }

        private void ResetData()
        {
            // Pause simulation on game load and reset cached speed and pause states
            SpeedPauseHelper.ResetSpeedAndPauseState();
            
            // Reset waiting id as the last speed/pause request is no longer valid
            SpeedPauseResponseHandler.ResetWaitingId();
            
            // Don't handle dropped frames from before the map was loaded
            SlowdownHelper.ClearDropFrames();
            SlowdownHelper.ClearLocalDropFrames();

            // Don't send money changes or stale id state from a previous session
            ResourceCommandHandler.Clear();
            ArrayHandler.Reset();
            ZoneSyncState.Clear();
            IdCollisionHelper.Reset();

            // TODO: Check if we need to reset more caches
        }

        public override void OnLevelUnloading()
        {
            base.OnLevelUnloading();

            ModSupport.Instance.OnLevelUnloading();

            // Code below destroys any created UI from the screen (null-safe instead of catching exceptions)
            UIView view = UIView.GetAView();
            if (view == null)
                return;

            UIComponent chatLogPanel = view.FindUIComponent<UIComponent>("ChatLogPanel");
            if (chatLogPanel != null)
            {
                foreach (UIComponent child in chatLogPanel.GetComponentsInChildren<UIComponent>())
                {
                    Object.Destroy(child);
                }
            }

            // Destroy duplicated multiplayer button
            UIComponent connectionPanel = view.FindUIComponent("MPConnectionPanel");
            if (connectionPanel != null)
                Object.Destroy(connectionPanel);

            // Destroy multiplayer join panel
            UIComponent clientJoinPanel = view.FindUIComponent("MPClientJoinPanel");
            if (clientJoinPanel != null)
                Object.Destroy(clientJoinPanel);
        }
    }
}

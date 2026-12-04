using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Zones;
using CSM.BaseGame.Injections;

namespace CSM.BaseGame.Commands.Handler.Zones
{
    public class ZoneUpdateHandler : CommandHandler<ZoneUpdateCommand>
    {
        protected override void Handle(ZoneUpdateCommand command)
        {
            ZoneBlock[] blocks = ZoneManager.instance.m_blocks.m_buffer;

            // Block doesn't exist (anymore) locally
            if ((blocks[command.ZoneId].m_flags & ZoneBlock.FLAG_CREATED) == 0)
                return;

            if (command.HasMask)
            {
                // Merge only the cells the sender changed
                blocks[command.ZoneId].m_zone1 = (blocks[command.ZoneId].m_zone1 & ~command.Mask1) | (command.Zone1 & command.Mask1);
                blocks[command.ZoneId].m_zone2 = (blocks[command.ZoneId].m_zone2 & ~command.Mask2) | (command.Zone2 & command.Mask2);
            }
            else
            {
                blocks[command.ZoneId].m_zone1 = command.Zone1;
                blocks[command.ZoneId].m_zone2 = command.Zone2;
            }

            ZoneSyncState.Set(command.ZoneId, blocks[command.ZoneId].m_buildIndex,
                blocks[command.ZoneId].m_zone1, blocks[command.ZoneId].m_zone2);

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                // This Command is necessary to get the Zone to render, else it will first show when a building is build on it.
                blocks[command.ZoneId].RefreshZoning(command.ZoneId);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

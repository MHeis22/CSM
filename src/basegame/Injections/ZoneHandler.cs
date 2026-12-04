using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Zones;
using HarmonyLib;

namespace CSM.BaseGame.Injections
{
    /*
     * Notes:
     * - ZoneBlocks are created/destroyed by node segments, so we don't need to sync that
     * - We also don't need to sync the id, because the generated id is deterministic (the seed for the randomizer is the segment id)
     */

    [HarmonyPatch(typeof(ZoneBlock))]
    [HarmonyPatch("RefreshZoning")]
    public class RefreshZoning
    {
        /// <summary>
        ///     This method is executed after ZoneBlock::RefreshZoning is called.
        ///     RefreshZoning is called after the player changed any of the zones in the block.
        /// </summary>
        /// <param name="blockID">The id of the modified block.</param>
        /// <param name="___m_zone1">Zone storage attribute 1 (three underscores to access an attribute of the class)</param>
        /// <param name="___m_zone2">Zone storage attribute 2</param>
        public static void Postfix(ushort blockID, ulong ___m_zone1, ulong ___m_zone2)
        {
            if (IgnoreHelper.Instance.IsIgnored())
                return;

            uint buildIndex = ZoneManager.instance.m_blocks.m_buffer[blockID].m_buildIndex;
            ZoneSyncState.GetChangedMask(blockID, buildIndex, ___m_zone1, ___m_zone2, out ulong mask1, out ulong mask2);

            // Nothing changed compared to the last synced state
            if (mask1 == 0 && mask2 == 0)
                return;

            ZoneSyncState.Set(blockID, buildIndex, ___m_zone1, ___m_zone2);

            Command.SendToAll(new ZoneUpdateCommand
            {
                ZoneId = blockID,
                Zone1 = ___m_zone1,
                Zone2 = ___m_zone2,
                Mask1 = mask1,
                Mask2 = mask2,
                HasMask = true
            });
        }
    }

    /// <summary>
    ///     Remembers the last synced zones per block, to only send (and apply) changed cells.
    /// </summary>
    public static class ZoneSyncState
    {
        private struct Shadow
        {
            public uint BuildIndex;
            public ulong Zone1;
            public ulong Zone2;
        }

        private static readonly System.Collections.Generic.Dictionary<ushort, Shadow> _shadows =
            new System.Collections.Generic.Dictionary<ushort, Shadow>();

        public static void GetChangedMask(ushort block, uint buildIndex, ulong zone1, ulong zone2, out ulong mask1, out ulong mask2)
        {
            lock (_shadows)
            {
                // Unknown block or block id reused by a new block: everything counts as changed
                if (!_shadows.TryGetValue(block, out Shadow shadow) || shadow.BuildIndex != buildIndex)
                {
                    mask1 = ulong.MaxValue;
                    mask2 = ulong.MaxValue;
                    return;
                }

                mask1 = shadow.Zone1 ^ zone1;
                mask2 = shadow.Zone2 ^ zone2;
            }
        }

        public static void Set(ushort block, uint buildIndex, ulong zone1, ulong zone2)
        {
            lock (_shadows)
            {
                _shadows[block] = new Shadow { BuildIndex = buildIndex, Zone1 = zone1, Zone2 = zone2 };
            }
        }

        public static void Clear()
        {
            lock (_shadows)
            {
                _shadows.Clear();
            }
        }
    }
}

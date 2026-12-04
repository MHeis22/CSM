using CSM.API.Commands;
using ProtoBuf;

namespace CSM.BaseGame.Commands.Data.Zones
{
    /// <summary>
    ///     Called when the zoning is changed.
    /// </summary>
    /// Sent by:
    /// - ZoneHandler
    [ProtoContract]
    public class ZoneUpdateCommand : CommandBase
    {
        /// <summary>
        ///     The zone id to modify.
        /// </summary>
        [ProtoMember(1)]
        public ushort ZoneId { get; set; }

        /// <summary>
        ///     The data for the first half of the zone.
        /// </summary>
        [ProtoMember(2)]
        public ulong Zone1 { get; set; }

        /// <summary>
        ///     The data for the second half of the zone.
        /// </summary>
        [ProtoMember(3)]
        public ulong Zone2 { get; set; }

        /// <summary>
        ///     Bits of Zone1/Zone2 that were changed by the sender. Only these are applied, so two
        ///     players zoning cells of the same block at the same time don't overwrite each other.
        /// </summary>
        [ProtoMember(4)]
        public ulong Mask1 { get; set; }

        [ProtoMember(5)]
        public ulong Mask2 { get; set; }

        [ProtoMember(6)]
        public bool HasMask { get; set; }
    }
}

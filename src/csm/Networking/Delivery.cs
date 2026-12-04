using CSM.API.Commands;
using CSM.BaseGame.Injections.Tools;
using LiteNetLib;

namespace CSM.Networking
{
    /// <summary>
    ///     Chooses the LiteNetLib delivery method for a command.
    /// </summary>
    public static class Delivery
    {
        // Unreliable packets can't be fragmented, so larger ones stay reliable
        private const int MaxUnreliableSize = 1000;

        /// <summary>
        ///     Cursor/tool preview commands are sent very often (up to every frame) and only the
        ///     latest one matters. Sending them reliably ordered made a single lost cursor packet
        ///     delay all following building/road commands until it was resent. They are sent
        ///     sequenced instead: LiteNetLib keeps a separate queue per delivery method, so they
        ///     no longer block reliable commands, and outdated ones are dropped.
        ///     Transport tool commands stay reliable, because transport line commands depend on
        ///     the simulated tool state they set.
        /// </summary>
        public static DeliveryMethod For(CommandBase command, int size)
        {
            if (command is ToolCommandBase && !(command is PlayerTransportToolCommand) && size <= MaxUnreliableSize)
            {
                return DeliveryMethod.Sequenced;
            }

            return DeliveryMethod.ReliableOrdered;
        }
    }
}

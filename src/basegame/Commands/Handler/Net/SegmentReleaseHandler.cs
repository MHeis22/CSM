using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Net;

namespace CSM.BaseGame.Commands.Handler.Net
{
    public class SegmentReleaseHandler : CommandHandler<SegmentReleaseCommand>
    {
        protected override void Handle(SegmentReleaseCommand command)
        {
            // Skip if the segment is already released locally (avoids touching a reused slot)
            if (NetManager.instance.m_segments.m_buffer[command.SegmentId].m_flags == NetSegment.Flags.None)
                return;

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                NetManager.instance.ReleaseSegment(command.SegmentId, command.KeepNodes);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

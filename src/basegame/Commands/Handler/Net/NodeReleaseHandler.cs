using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Net;

namespace CSM.BaseGame.Commands.Handler.Net
{
    public class NodeReleaseHandler : CommandHandler<NodeReleaseCommand>
    {
        protected override void Handle(NodeReleaseCommand command)
        {
            // Skip if the node is already released locally (avoids touching a reused slot)
            if (NetManager.instance.m_nodes.m_buffer[command.NodeId].m_flags == NetNode.Flags.None)
                return;

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                NetManager.instance.ReleaseNode(command.NodeId);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

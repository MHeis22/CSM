using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Trees;

namespace CSM.BaseGame.Commands.Handler.Trees
{
    public class TreeReleaseHandler : CommandHandler<TreeReleaseCommand>
    {
        protected override void Handle(TreeReleaseCommand command)
        {
            // Skip if the tree is already released locally (avoids touching a reused slot)
            if (TreeManager.instance.m_trees.m_buffer[command.TreeId].m_flags == 0)
                return;

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                TreeManager.instance.ReleaseTree(command.TreeId);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Props;

namespace CSM.BaseGame.Commands.Handler.Props
{
    public class PropReleaseHandler : CommandHandler<PropReleaseCommand>
    {
        protected override void Handle(PropReleaseCommand command)
        {
            // Skip if the prop is already released locally (avoids touching a reused slot)
            if (PropManager.instance.m_props.m_buffer[command.PropId].m_flags == 0)
                return;

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                PropManager.instance.ReleaseProp(command.PropId);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

using CSM.API.Commands;
using CSM.Commands.Data.Internal;
using CSM.Helpers;

namespace CSM.Commands.Handler.Internal
{
    public class ResyncRequestHandler : CommandHandler<ResyncRequestCommand>
    {
        public ResyncRequestHandler()
        {
            TransactionCmd = false;
            RelayOnServer = false;
        }

        protected override void Handle(ResyncRequestCommand command)
        {
            IdCollisionHelper.RequestOwnResync();
        }
    }
}

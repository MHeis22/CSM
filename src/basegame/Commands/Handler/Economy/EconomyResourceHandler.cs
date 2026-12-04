using CSM.API.Commands;
using CSM.BaseGame.Commands.Data.Economy;
using CSM.BaseGame.Injections;

namespace CSM.BaseGame.Commands.Handler.Economy
{
    public class EconomyResourceHandler : CommandHandler<EconomyResourceCommand>
    {
        protected override void Handle(EconomyResourceCommand command)
        {
            // Grouped commands carry one amount per original call. Each one is applied
            // separately because the game rounds taxes per call and also records the
            // weekly income statistics per call.
            int[] amounts = command.Amounts;
            if (amounts == null || amounts.Length == 0)
            {
                Apply(command, command.ResourceAmount);
                return;
            }

            foreach (int amount in amounts)
            {
                Apply(command, amount);
            }
        }

        private static void Apply(EconomyResourceCommand command, int amount)
        {
            switch (command.Action)
            {
                case ResourceAction.ADD:
                    AddResource.DontRunPatch = true;
                    try
                    {
                        EconomyManager.instance.AddResource(command.ResourceType, amount, command.Service,
                            command.SubService, command.Level, command.Taxation);
                    }
                    finally
                    {
                        AddResource.DontRunPatch = false;
                    }
                    break;
                case ResourceAction.FETCH:
                    FetchResource.DontRunPatch = true;
                    try
                    {
                        EconomyManager.instance.FetchResource(command.ResourceType, amount, command.Service,
                            command.SubService, command.Level);
                    }
                    finally
                    {
                        FetchResource.DontRunPatch = false;
                    }
                    break;
                case ResourceAction.PRIVATE:
                    AddPrivateIncome.DontRunPatch = true;
                    try
                    {
                        EconomyManager.instance.AddPrivateIncome(amount, command.Service, command.SubService,
                            command.Level, command.TaxRate);
                    }
                    finally
                    {
                        AddPrivateIncome.DontRunPatch = false;
                    }
                    break;
            }
        }
    }
}

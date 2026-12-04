using System;
using System.Reflection;
using CSM.API;
using CSM.API.Commands;
using CSM.BaseGame.Commands.Data.Economy;
using CSM.BaseGame.Injections;

namespace CSM.BaseGame.Commands.Handler.Economy
{
    public class EconomyResourceHandler : CommandHandler<EconomyResourceCommand>
    {
        private static FieldInfo _cashField;

        protected override void Handle(EconomyResourceCommand command)
        {
            int result;
            if (command.Action == ResourceAction.ADD)
            {
                AddResource.DontRunPatch = true;
                try
                {
                    result = EconomyManager.instance.AddResource(command.ResourceType, command.ResourceAmount, command.Service,
                        command.SubService, command.Level, command.Taxation);
                }
                finally
                {
                    AddResource.DontRunPatch = false;
                }
            }
            else if (command.Action == ResourceAction.FETCH)
            {
                FetchResource.DontRunPatch = true;
                try
                {
                    EconomyManager.instance.FetchResource(command.ResourceType, command.ResourceAmount, command.Service,
                        command.SubService, command.Level);
                }
                finally
                {
                    FetchResource.DontRunPatch = false;
                }
                return;
            }
            else if (command.Action == ResourceAction.PRIVATE)
            {
                AddPrivateIncome.DontRunPatch = true;
                try
                {
                    result = EconomyManager.instance.AddPrivateIncome(command.ResourceAmount, command.Service, command.SubService,
                        command.Level, command.TaxRate);
                }
                finally
                {
                    AddPrivateIncome.DontRunPatch = false;
                }
            }
            else
            {
                return;
            }

            // Aggregated commands: the game rounds taxes per call, so the summed amount yields a
            // slightly different result than the sender got. Correct the cash by the difference.
            if (command.HasExpectedResult && command.ExpectedResult != result)
            {
                AdjustCash(command.ExpectedResult - result);
            }
        }

        private static void AdjustCash(long delta)
        {
            try
            {
                if (_cashField == null)
                {
                    _cashField = typeof(EconomyManager).GetField("m_cashAmount",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }

                if (_cashField == null)
                    return;

                long cash = Convert.ToInt64(_cashField.GetValue(EconomyManager.instance));
                _cashField.SetValue(EconomyManager.instance, Convert.ChangeType(cash + delta, _cashField.FieldType));
            }
            catch (Exception ex)
            {
                Log.Warn("Could not adjust cash amount", ex);
            }
        }
    }
}

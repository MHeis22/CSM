using ColossalFramework;
using CSM.API.Commands;
using CSM.BaseGame.Commands.Data.Zones;
using ICities;

namespace CSM.BaseGame.Extensions
{
    /// <summary>
    ///    This lets the serverside handle demand by setting the actual demand on the clients to 0, it also sync the demand shown on the UI by sending the servers UIdata to the Client.
    /// </summary>
    public class DemandExtension : DemandExtensionBase
    {
        private static int _lastResidential = -1, _lastCommercial = -1, _lastWorkplace = -1;
        private static System.DateTime _lastSent = System.DateTime.MinValue;

        public override int OnCalculateCommercialDemand(int originalDemand)
        {
            switch (Command.CurrentRole)
            {
                case MultiplayerRole.Client:
                    {
                        Singleton<ZoneManager>.instance.m_actualCommercialDemand = 0;
                        break;
                    }
            }
            return base.OnCalculateCommercialDemand(originalDemand);
        }

        public override int OnCalculateResidentialDemand(int originalDemand)
        {
            switch (Command.CurrentRole)
            {
                case MultiplayerRole.Client:
                    {
                        Singleton<ZoneManager>.instance.m_actualResidentialDemand = 0;
                        break;
                    }

                case MultiplayerRole.Server: //Sends the UI data of the different types of Demand
                    {
                        int ResidentialDemand = Singleton<ZoneManager>.instance.m_residentialDemand;
                        int CommercialDemand = Singleton<ZoneManager>.instance.m_commercialDemand;
                        int WorkplaceDemant = Singleton<ZoneManager>.instance.m_workplaceDemand;

                        // Only send when the values changed (at most once per second), plus every
                        // 10 seconds so newly joined players get the values (this is called several
                        // times per second)
                        double sinceLast = (System.DateTime.Now - _lastSent).TotalSeconds;
                        bool changed = ResidentialDemand != _lastResidential || CommercialDemand != _lastCommercial ||
                                       WorkplaceDemant != _lastWorkplace;
                        if (sinceLast < 1 || (!changed && sinceLast < 10))
                            break;

                        _lastResidential = ResidentialDemand;
                        _lastCommercial = CommercialDemand;
                        _lastWorkplace = WorkplaceDemant;
                        _lastSent = System.DateTime.Now;

                        Command.SendToClients(new DemandDisplayedCommand
                        {
                            ResidentialDemand = ResidentialDemand,
                            CommercialDemand = CommercialDemand,
                            WorkplaceDemand = WorkplaceDemant
                        });
                        break;
                    }
            }
            return base.OnCalculateResidentialDemand(originalDemand);
        }

        public override int OnCalculateWorkplaceDemand(int originalDemand)
        {
            switch (Command.CurrentRole)
            {
                case MultiplayerRole.Client:
                    {
                        Singleton<ZoneManager>.instance.m_actualWorkplaceDemand = 0;
                        break;
                    }
            }
            return base.OnCalculateWorkplaceDemand(originalDemand);
        }
    }
}

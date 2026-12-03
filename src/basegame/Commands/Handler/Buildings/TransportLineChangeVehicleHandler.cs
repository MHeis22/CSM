using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Buildings;

namespace CSM.BaseGame.Commands.Handler.Buildings
{
    public class ServiceBuildingChangeVehicleHandler : CommandHandler<ServiceBuildingChangeVehicleCommand>
    {
        protected override void Handle(ServiceBuildingChangeVehicleCommand command)
        {
            Building building = BuildingManager.instance.m_buildings.m_buffer[command.BuildingId];
            // The building may not exist locally (e.g. its creation failed on this side)
            if (building.m_flags == Building.Flags.None || building.Info == null)
                return;

            PlayerBuildingAI pbi = building.Info.m_buildingAI as PlayerBuildingAI;
            if (pbi == null)
                return;

            VehicleInfo vehicle = null;
            if (command.Vehicle.HasValue) {
                vehicle = PrefabCollection<VehicleInfo>.GetPrefab(command.Vehicle.Value);
            }

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                ReflectionHelper.Call(pbi, "ReplaceVehicles", new [] { typeof(ushort), typeof(VehicleInfo) }, command.BuildingId, vehicle);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

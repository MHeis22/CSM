using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Buildings;

namespace CSM.BaseGame.Commands.Handler.Buildings
{
    public class BuildingRemoveHandler : CommandHandler<BuildingRemoveCommand>
    {
        protected override void Handle(BuildingRemoveCommand command)
        {
            // Skip if the building is already released locally (avoids touching a reused slot)
            if (BuildingManager.instance.m_buildings.m_buffer[command.BuildingId].m_flags == Building.Flags.None)
                return;

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                BuildingManager.instance.ReleaseBuilding(command.BuildingId);
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

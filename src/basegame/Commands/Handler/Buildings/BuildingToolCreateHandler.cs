using System.Collections;
using CSM.API;
using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Buildings;
using CSM.BaseGame.Helpers;
using CSM.BaseGame.Injections;
using ColossalFramework;

namespace CSM.BaseGame.Commands.Handler.Buildings
{
    public class BuildingToolCreateHandler : CommandHandler<BuildingToolCreateCommand>
    {
        protected override void Handle(BuildingToolCreateCommand command)
        {
            BuildingTool tool = Singleton<ToolSimulator>.instance.GetTool<BuildingTool>(command.SenderId);

            IgnoreHelper.Instance.StartIgnore();
            ArrayHandler.StartApplying(command.Array16Ids, command.Array32Ids);

            BuildingInfo prefab = null;
            if (command.Relocate == 0)
                prefab = PrefabCollection<BuildingInfo>.GetPrefab(command.Prefab);

            tool.m_prefab = prefab;
            tool.m_relocate = command.Relocate;

            ReflectionHelper.SetAttr(tool, "m_mousePosition", command.MousePosition);
            ReflectionHelper.SetAttr(tool, "m_mouseAngle", command.MouseAngle);
            ReflectionHelper.SetAttr(tool, "m_elevation", command.Elevation);
            ReflectionHelper.SetAttr(tool, "m_placementErrors", ToolBase.ToolErrors.None);
            ReflectionHelper.SetAttr(tool, "m_constructionCost", 0);

            ToolController controller = ReflectionHelper.GetAttr<ToolController>(tool, "m_toolController");
            ReflectionHelper.SetAttr(controller, "m_collidingSegments1", command.CollidingSegments);
            ReflectionHelper.SetAttr(controller, "m_collidingBuildings1", command.CollidingBuildings);
            ReflectionHelper.SetAttr(controller, "m_collidingDepth", 1);

            try
            {
                ReflectionHelper.Call<IEnumerator>(tool, "CreateBuilding")?.MoveNext();
            }
            catch (System.Exception ex)
            {
                // Log which prefab failed, so issues like client-placed service buildings
                // not appearing on the host can be traced.
                Log.Error($"BuildingToolCreateHandler: Failed to create building (prefab: {prefab?.name ?? "relocate " + command.Relocate}) from player {command.SenderId}", ex);
                Chat.Instance?.PrintGameMessage(Chat.MessageType.Warning, $"Failed to sync a placed building ({prefab?.name}). Use /sync if the city looks different for other players.");
            }
            finally
            {
                ReflectionHelper.SetAttr(controller, "m_collidingDepth", 0);
                controller.ClearColliding();

                ArrayHandler.StopApplying();
                IgnoreHelper.Instance.EndIgnore();
            }
        }
    }
}

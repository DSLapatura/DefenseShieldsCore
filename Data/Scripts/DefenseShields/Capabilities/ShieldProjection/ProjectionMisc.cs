using System;
using System.Text;
using DefenseShields.Support;
using Sandbox.ModAPI;
using VRage.Game;

namespace DefenseShields
{
    public partial class ShieldProjectionCapability
    {
        private void StorageSetup()
        {
            EmiState = new EmitterState(Emitter);
            try
            {
                // A new component has no serialized value yet; do not deserialize an empty string.
                string saved;
                if (Session.Instance != null && Emitter.Storage != null &&
                    Emitter.Storage.TryGetValue(Session.Instance.EmitterStateGuid, out saved) && !string.IsNullOrEmpty(saved)) EmiState.LoadState();
            }
            catch (Exception ex) { Log.Line($"Projection state could not be loaded: {ex}"); }
            if (_isServer)
            {
                EmiState.State.Link = false;
                EmiState.State.Backup = false;
                EmiState.State.Suspend = true;
                EmiState.State.Compatible = false;
                EmiState.State.ActiveEmitterId = 0;
                EmiState.State.Mode = -1;
                EmiState.State.Los = true;
            }
        }

        private void RegisterEvents(bool register = true)
        {
            if (register == _eventsRegistered) return;
            _eventsRegistered = register;
            if (register)
            {
                Emitter.EnabledChanged += CheckEmitter;
                Emitter.AppendingCustomInfo += AppendingCustomInfo;
            }
            else
            {
                Emitter.EnabledChanged -= CheckEmitter;
                Emitter.AppendingCustomInfo -= AppendingCustomInfo;
            }
        }

        internal void TerminalRefresh()
        {
            Emitter.RefreshCustomInfo();
            if (InControlPanel && InThisTerminal) MyCube.UpdateTerminal();
        }

        private void AppendingCustomInfo(IMyTerminalBlock block, StringBuilder text)
        {
            var state = EmiState.State;
            text.Append("Projection: ").Append(_projectionDef.SupportedType)
                .Append("\nEffective mode: ").Append(state.Mode == 0 ? "Station" : state.Mode > 0 ? "Ship" : "Unavailable")
                .Append("\nController link: ").Append(state.Link)
                .Append("\nGrid compatible: ").Append(state.Compatible)
                .Append("\nProjection available: ").Append(!state.Suspend)
                .Append("\nLine of sight: ").Append(state.Los)
                .Append("\nStandby: ").Append(state.Backup)
                .Append("\nSource grid: ").Append(Emitter.CubeGrid.GridSizeEnum)
                .Append("\nApply priority: ").Append(_projectionDef.ApplyPriority);
        }


        internal static bool TryResolve(DS_Structure.ProjectionTypeEnum policy, bool isStatic, MyCubeSize gridSize, out int mode)
        {
            mode = -1;
            switch (policy)
            {
                case DS_Structure.ProjectionTypeEnum.Ship:
                    if (isStatic) return false;
                    break;
                case DS_Structure.ProjectionTypeEnum.Static:
                    if (!isStatic) return false;
                    mode = 0;
                    return true;
                case DS_Structure.ProjectionTypeEnum.Both:
                    break;
                case DS_Structure.ProjectionTypeEnum.AutoConvert:
                    if (isStatic) { mode = 0; return true; }
                    break;
                default:
                    return false;
            }
            mode = gridSize == MyCubeSize.Small ? 2 : 1;
            return true;
        }
    }
}

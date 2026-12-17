using Sandbox.ModAPI;

namespace DefenseShields
{
    public partial class ShieldProjectionCapability
    {
        protected override bool CheckControllerLink()
        {
            _resolvedMode = -1;
            if (_removed || _projectionDef == null || MyGrid == null) return false;
            if (!TryResolve(_projectionDef.SupportedType, MyGrid.IsStatic, MyGrid.GridSizeEnum, out _resolvedMode)) return false;
            EmitterMode = _resolvedMode == 0 ? EmitterType.Station : EmitterType.Ship;
            return MyCube.IsWorking && (Sink == null || Sink.IsPowerAvailable(_gId, _def.RequiredPowerMW));
        }

        protected override void OnControllerLinkChanged(ShieldGridComponent previousComp, DefenseShields previousController)
        {
            if (previousComp != ShieldComp && previousComp != null)
            {
                previousComp.ProjectionSources.Remove(this);
                previousComp.ProjectionSelectionDirty = true;
                RefreshSelection(previousComp);
            }
            if (!_removed && ShieldComp != null && !ShieldComp.ProjectionSources.Contains(this))
                ShieldComp.ProjectionSources.Add(this);
            if (ShieldComp != null) ShieldComp.ProjectionSelectionDirty = true;
            TookControl = true;
            _updateLosState = true;
        }

        internal static void RefreshSelection(ShieldGridComponent comp)
        {
            if (comp == null || MyAPIGateway.Session == null) return;
            var tick = Session.Instance?.Tick ?? 0;
            if (comp.ResolvingProjection || !comp.ProjectionSelectionDirty && comp.ProjectionSelectionTick == tick) return;
            comp.ResolvingProjection = true;
            comp.ProjectionSelectionDirty = false;
            comp.ProjectionSelectionTick = tick;
            try
            {
                ShieldProjectionCapability selected = null;
                var server = MyAPIGateway.Multiplayer.IsServer;
                var authoritativeId = comp.DefenseShields?.DsState?.State.ActiveEmitterId ?? 0;
                foreach (var candidate in comp.ProjectionSources.ToArray())
                {
                    if (candidate._removed || !candidate._bInit || !candidate.ControllerLink() || candidate.ShieldComp != comp) continue;
                    if (!server && candidate.Emitter.EntityId != authoritativeId) continue;
                    if (selected == null || TakesPrecedence(candidate._projectionDef.ApplyPriority, candidate.Emitter.EntityId,
                        selected._projectionDef.ApplyPriority, selected.Emitter.EntityId)) selected = candidate;
                }
                PublishSelection(comp, selected);
            }
            finally { comp.ResolvingProjection = false; }
        }

        private static void PublishSelection(ShieldGridComponent comp, ShieldProjectionCapability selected)
        {
            var sourceChanged = comp.ActiveProjection != selected;
            var mode = selected?._resolvedMode ?? -1;
            var physicalStatic = selected?.IsStatic ?? false;
            var gridSize = selected != null ? (int)selected.SourceGridSize : -1;
            var contextChanged = sourceChanged || comp.EmitterMode != mode || comp.ProjectionIsStatic != physicalStatic || comp.ProjectionGridSize != gridSize;
            var los = selected != null && selected.EmiState.State.Los;
            if (contextChanged || comp.EmitterLos != los) comp.EmitterEvent = true;
            if (sourceChanged && comp.ActiveProjection?.Animation != null) comp.ActiveProjection.Animation.BlockAnimationActive = false;
            comp.ActiveProjection = selected;
            comp.StationEmitter = mode == 0 ? selected : null;
            comp.ShipEmitter = mode > 0 ? selected : null;
            comp.EmitterMode = mode;
            comp.ActiveEmitterId = selected?.Emitter.EntityId ?? 0;
            comp.EmitterLos = los;
            comp.EmittersSuspended = selected == null;
            comp.ProjectionIsStatic = physicalStatic;
            comp.ProjectionGridSize = gridSize;
            if (contextChanged)
            {
                comp.ProjectionRevision++;
                comp.CheckEmitters = true;
                if (selected != null) { selected.TookControl = true; selected._updateLosState = true; }
            }
        }

        internal void UpdateState(EmitterStateValues newState)
        {
            if (!_isServer && newState.MId > EmiState.State.MId) EmiState.State = newState;
        }

        private void NeedUpdate()
        {
            if (!_isServer) return;
            _firstSync = true;
            EmiState.State.BoundingRange = LinkedController?.BoundingRange ?? 0;
            EmiState.SaveState(true);
            EmiState.NetworkUpdate();
        }

        private void CheckEmitter(IMyTerminalBlock block)
        {
            if (ShieldComp != null)
            {
                ShieldComp.CheckEmitters = true;
                ShieldComp.ProjectionSelectionDirty = true;
                RefreshSelection(ShieldComp);
            }
        }
    }
}

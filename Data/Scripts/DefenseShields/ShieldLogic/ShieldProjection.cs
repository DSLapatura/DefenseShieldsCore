using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage.Game;
using VRageMath;

namespace DefenseShields
{
    public partial class DefenseShields
    {
        private uint _projectionRevision;
        private bool _clampProjectionCharge;

        internal ShieldProjectionCapability Projection { get { return ShieldComp?.ActiveProjection; } }
        internal bool ManualProjectionDimensions { get { return Projection?.ShieldProjectionDef.ManualAdjustDimensions ?? true; } }
        private float ProjectionCellSize { get { return Projection?.Emitter.CubeGrid.GridSize ?? MyGrid.GridSize; } }

        private void RefreshProjectionContext()
        {
            ShieldProjectionCapability.RefreshSelection(ShieldComp);
            if (ShieldComp == null) return;
            var mode = _isServer ? ShieldComp.EmitterMode : DsState.State.Mode;
            var sourceId = _isServer ? ShieldComp.ActiveEmitterId : DsState.State.ActiveEmitterId;
            if (mode < 0 || sourceId == 0)
            {
                if (_isServer && (DsState.State.ActiveEmitterId != 0 || DsState.State.EmitterLos))
                {
                    DsState.State.ActiveEmitterId = 0;
                    DsState.State.EmitterLos = false;
                    StateChangeRequest = true;
                }
                return;
            }
            var changed = _projectionRevision != ShieldComp.ProjectionRevision || (int)ShieldMode != mode;
            _projectionRevision = ShieldComp.ProjectionRevision;
            if (!_allInited || !changed) return;

            var wasStation = ShieldMode == ShieldType.Station;
            if (_isServer && mode == 0 && !DsSet.Settings.StationDimensionsInitialized)
            {
                // Preserve existing station settings; initialize the first conversion from the construct.
                if (!wasStation) InitializeStationDimensions();
                DsSet.Settings.StationDimensionsInitialized = true;
                SettingsUpdated = SettingsChangeRequest = true;
            }
            SetShieldType(true);
            _shapeEvent = true;
            FitChanged = true;
            _updateMobileShape = true;
            UpdateDimensions = true;
            _updateCap = true;
            _clampProjectionCharge = true;
            ShieldComp.CheckEmitters = true;
            ShieldComp.O2Updated = true;
            if (wasStation && GridIsMobile) _ellipsoidOxyProvider.UpdateOxygenProvider(MatrixD.Zero, 0);
            if (_isServer)
            {
                DsState.State.ActiveEmitterId = sourceId;
                DsState.State.EmitterLos = ShieldComp.EmitterLos;
                StateChangeRequest = true;
            }
        }

        private void InitializeStationDimensions()
        {
            var half = ConstructAaab.HalfExtents;
            if (half.LengthSquared() <= 0) half = MyGrid.PositionComp.LocalAABB.HalfExtents;
            DsSet.Settings.Width = (float)MathHelper.Clamp(half.X, 30, 1000);
            DsSet.Settings.Height = (float)MathHelper.Clamp(half.Y, 30, 1000);
            DsSet.Settings.Depth = (float)MathHelper.Clamp(half.Z, 30, 1000);
        }

        private void ClampProjectionCharge()
        {
            if (!_clampProjectionCharge || !_isServer) return;
            _clampProjectionCharge = false;

            DsState.State.Charge = MathHelper.Clamp(DsState.State.Charge, 0, ShieldMaxCharge);
            var sides = DsState.State.ShieldSides;
            if (sides != null && sides.Length > 0)
                foreach (var side in sides) side.Charge = MathHelper.Clamp(side.Charge, 0, ShieldChargeBase / sides.Length);
            StateChangeRequest = true;
        }
    }
}

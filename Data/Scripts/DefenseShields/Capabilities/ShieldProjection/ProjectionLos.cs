using DefenseShields.Support;
using Sandbox.ModAPI;
using VRageMath;

namespace DefenseShields
{
    public partial class ShieldProjectionCapability
    {
        private uint _lastLosTick;

        private void LosLogic()
        {
            var controller = LinkedController;
            if (controller == null || ShieldComp?.ActiveProjection != this) return;
            if (!_isServer)
            {
                if (!EmiState.State.Los) DrawHelper();
                return;
            }
            if (!_projectionDef.LOSCheck || Session.Enforced.DisableLineOfSight == 1 || ShieldComp.SkipLos)
            {
                EmiState.State.Los = true;
                TookControl = false;
                ShieldComp.CheckEmitters = false;
                return;
            }
            // Projection publishes its source/mode before LOS, allowing the controller to create geometry.
            if (!controller.Warming || controller.ShieldEnt == null || controller.DsState.State.GridHalfExtents.LengthSquared() <= 0) return;
            if (!TookControl && !ShieldComp.CheckEmitters && _tick - _lastLosTick < 600) return;
            if (!UpdateLosState()) return;
            _lastLosTick = _tick;
            TookControl = false;
            ShieldComp.CheckEmitters = false;
            EmiState.State.Los = _vertsSighted.Count >= 50;
        }

        private bool UpdateLosState()
        {
            if (!UpdateUnitSphere()) return false;
            _blocksLos.Clear();
            _vertsSighted.Clear();
            var testCenter = MyCube.PositionComp.WorldAABB.Center;
            if (!testCenter.IsValid()) return false;
            MyAPIGateway.Parallel.For(0, _unitSpherePoints, i =>
            {
                var clear = true;
                if (ShieldComp.LinkedGrids.IsEmpty)
                {
                    var hit = MyGrid.RayCastBlocks(LosScaledCloud[i], testCenter);
                    clear = !hit.HasValue || MyGrid.GetCubeBlock(hit.Value) == MyCube.SlimBlock;
                }
                else foreach (var sub in ShieldComp.LinkedGrids.Keys)
                {
                    var hit = sub.RayCastBlocks(LosScaledCloud[i], testCenter);
                    if (hit.HasValue && sub.GetCubeBlock(hit.Value) != MyCube.SlimBlock) { clear = false; break; }
                }
                if (!clear) _blocksLos[i] = false;
            });
            for (var i = 0; i < _unitSpherePoints; i++) if (!_blocksLos.ContainsKey(i)) _vertsSighted.Add(i);
            return true;
        }

        private bool UpdateUnitSphere()
        {
            var controller = LinkedController;
            if (controller?.ShieldEnt == null || Session.Instance.LosPointSphere == null) return false;
            var points = Session.Instance.LosPointSphere;
            var radius = controller.DsState.State.GridHalfExtents.Length() + 20;
            var sphere = new BoundingSphereD(controller.MyGridCenter, radius);
            LosScaledCloud.Clear();
            UtilsStatic.UnitSphereTranslateScaleList(_unitSpherePoints, ref points, ref LosScaledCloud, ref sphere, controller.ShieldEnt, false, MyGrid);
            return LosScaledCloud.Count >= _unitSpherePoints;
        }

        private void DrawHelper()
        {
            var player = MyAPIGateway.Session?.Player;
            if (_isDedicated || player?.Character == null || LinkedController?.ShieldEnt == null) return;
            if (Vector3D.DistanceSquared(player.Character.GetPosition(), Emitter.GetPosition()) > 2250000) return;
            if (_count == 0 || _updateLosState)
            {
                if (!UpdateLosState()) return;
                _updateLosState = false;
                MyAPIGateway.Utilities.ShowNotification($"Projection LOS: {_vertsSighted.Count}/2000 clear; at least 50 required", 1000, "Red");
            }
            foreach (var clear in _vertsSighted)
                DsDebugDraw.DrawLosClear(LosScaledCloud[clear], MyGrid.PositionComp.LocalMatrixRef, LinkedController.BoundingRange / 25);
            if (_lCount % 2 == 0) foreach (var blocked in _blocksLos.Keys)
                DsDebugDraw.DrawLosBlocked(LosScaledCloud[blocked], MyGrid.PositionComp.LocalMatrixRef, LinkedController.BoundingRange / 25);
        }
    }
}

using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage.Utils;

namespace DefenseShields
{
    using System;
    using Support;
    using VRage.Game;
    using VRageMath;

    public partial class DefenseShields
    {
        #region Shield Shape
        public void ResetShape(bool background, bool newShape = false)
        {
            if (Session.Enforced.Debug == 3) Log.Line($"ResetShape: Mobile:{GridIsMobile} - Mode:{ShieldMode}/{DsState.State.Mode} - newShape:{newShape} - Offline:{!DsState.State.Online} - Sleeping:{DsState.State.Sleeping} - Suspend:{DsState.State.Suspended} - ELos:{ShieldComp.EmitterLos} - ShieldId [{Shield.EntityId}]");

            if (newShape)
            {
                UpdateSubGrids();
                BlockMonitor();
                if (_shapeEvent) CheckExtents();
                if (GridIsMobile) _updateMobileShape = true;
                return;
            }

            if (GridIsMobile) MobileUpdate();
            else
            {
                UpdateDimensions = true;
                if (UpdateDimensions) RefreshDimensions();
            }
        }

        public void MobileUpdate()
        {
            var checkForNewCenter = MyGrid.PositionComp.WorldAABB.Center;
            if (!checkForNewCenter.Equals(MyGridCenter, 1e-4))
            {
                ShieldComp.GridIsMoving = true;
                MyGridCenter = checkForNewCenter;
            }
            else
            {
                ShieldComp.GridIsMoving = false;
            }

            _shapeChanged = _halfExtentsChanged || !DsState.State.EllipsoidAdjust.Equals(_oldEllipsoidAdjust) || !DsState.State.ShieldFudge.Equals(_oldShieldFudge) || _updateMobileShape;
            _entityChanged = ShieldComp.GridIsMoving || _comingOnline || _shapeChanged;

            _halfExtentsChanged = false;
            _oldEllipsoidAdjust = DsState.State.EllipsoidAdjust;
            _oldShieldFudge = DsState.State.ShieldFudge;
            if (_entityChanged || BoundingRange <= 0) CreateShieldShape();
            if (_isServer && _tick300) CreateHalfExtents(false, true);
        }

        public void RefreshDimensions()
        {
            UpdateDimensions = false;
            _shapeChanged = true;
            CreateShieldShape();
        }

        public void CreateHalfExtents(bool forceUpdate = false, bool growOnly = false)
        {
            _oldGridHalfExtents = DsState.State.GridHalfExtents;
            var myAabb = MyGrid.PositionComp.LocalAABB;
            var shieldGrid = MyGrid;
            var expandedAabb = myAabb;

            if (ShieldComp.SubGrids.Count > 1)
            {
                foreach (var grid in ShieldComp.SubGrids.Keys)
                {
                    using (grid.Pin())
                    {
                        if (grid == shieldGrid || grid.MarkedForClose) continue;
                        var shieldMatrix = shieldGrid.PositionComp.WorldMatrixNormalizedInv;
                        var gQuaternion = Quaternion.CreateFromRotationMatrix(grid.WorldMatrix);
                        var gOriBBoxD = new MyOrientedBoundingBox(grid.PositionComp.WorldAABB.Center, grid.PositionComp.LocalAABB.HalfExtents, gQuaternion);
                        gOriBBoxD.Transform(shieldMatrix);
                        expandedAabb.Include(gOriBBoxD.GetAABB());
                    }
                }
            }

            if (_delayedCapTick == uint.MaxValue && _isServer && !MyUtils.IsEqual(ConstructAaab.HalfExtents, expandedAabb.HalfExtents))
                _delayedCapTick = _tick + 600;

            ConstructAaab = expandedAabb;
            DsState.State.RealGridHalfExtents = expandedAabb.HalfExtents;

            var fit = (float)UtilsStatic.GetFit(DsSet.Settings.Fit);
            if (DsSet.Settings.SphereFit)
            {
                var scaler = 4f;
                if (shieldGrid.GridSizeEnum == MyCubeSize.Small && DsSet.Settings.Fit < 15) scaler = 5;

                var size = expandedAabb.HalfExtents.Max() * fit * 0.5f;

                if (size < expandedAabb.HalfExtents.Max())
                    size = expandedAabb.HalfExtents.Max();


                var vectorSize = new Vector3D(size, size, size);
                var fudge = ProjectionCellSize * scaler;
                var extentsDiff = DsState.State.GridHalfExtents.LengthSquared() - vectorSize.LengthSquared();
                if (forceUpdate || extentsDiff < -1 || extentsDiff > 1 || DsState.State.GridHalfExtents == Vector3D.Zero || !fudge.Equals(DsState.State.ShieldFudge)) DsState.State.GridHalfExtents = vectorSize;
                DsState.State.ShieldFudge = fudge;
            }
            else
            {
                var offset = ProjectionCellSize * 0.5;
                DsState.State.ShieldFudge = 0f;
                var extentsDiff = DsState.State.GridHalfExtents.Length() - expandedAabb.HalfExtents.Length();
                var overThreshold = extentsDiff < -offset || extentsDiff > offset || forceUpdate; //first grow, second shrink
                if (overThreshold || DsState.State.GridHalfExtents == Vector3D.Zero) DsState.State.GridHalfExtents = expandedAabb.HalfExtents;
            }
            
            _halfExtentsChanged = !MyUtils.IsEqual(DsState.State.GridHalfExtents, _oldGridHalfExtents) || DsSet.Settings.SphereFit && SettingsUpdated;

            if (_halfExtentsChanged || SettingsUpdated)
            {
                _adjustShape = true;
            }
        }

        private void AdjustShape(bool backGround)
        {
            if (backGround) GetShapeAdjust();
            else GetShapeAdjust();
            _adjustShape = false;
        }

        private void GetShapeAdjust()
        {
            if (DsSet.Settings.SphereFit) DsState.State.EllipsoidAdjust = 1f;
            else DsState.State.EllipsoidAdjust = UtilsStatic.GetFit(DsSet.Settings.Fit);
        }

        private void CheckExtents()
        {
            var force = FitChanged || _shapeEvent;
            FitChanged = false;
            _shapeEvent = false;

            if (!_isServer || !GridIsMobile && ManualProjectionDimensions) return;
            CreateHalfExtents(force);
        }

        internal void CreateShieldShape()
        {
            var width = DsSet.Settings.Width;
            var height = DsSet.Settings.Height;
            var depth = DsSet.Settings.Depth;

            var maxMulti = ShieldMode != ShieldType.SmallGrid ? 0.33333f : 1f;

            var xMax = GridIsMobile ? DsState.State.GridHalfExtents.X * maxMulti : float.MaxValue;
            var yMax = GridIsMobile ? DsState.State.GridHalfExtents.Y * maxMulti : float.MaxValue;
            var zMax = GridIsMobile ? DsState.State.GridHalfExtents.Z * maxMulti : float.MaxValue;

            var offsetMulti = ShieldMode != ShieldType.SmallGrid ? 1 : 0.2f;

            var wOffset = MathHelper.Clamp(DsSet.Settings.ShieldOffset.X * offsetMulti, -xMax, xMax);
            var hOffset = MathHelper.Clamp(DsSet.Settings.ShieldOffset.Y * offsetMulti, -yMax, yMax);
            var dOffset = MathHelper.Clamp(DsSet.Settings.ShieldOffset.Z * offsetMulti, -zMax, zMax);
            var localOffsetMeters = new Vector3D(wOffset, hOffset, dOffset) * ProjectionCellSize;

            var gridMatrix = MyGrid.PositionComp.WorldMatrixRef;
            var worldOffset = Vector3D.TransformNormal(localOffsetMeters, gridMatrix); 

            if (GridIsMobile) {

                WorldEllipsoidCenter = MyGridCenter + worldOffset;

                _updateMobileShape = false;
                if (_shapeChanged) CreateMobileShape(localOffsetMeters);
                DetectionMatrix = ShieldShapeMatrix * gridMatrix;
                SQuaternion = Quaternion.CreateFromRotationMatrix(gridMatrix);
                ShieldSphere.Center = WorldEllipsoidCenter;
                ShieldSphere.Radius = ShieldSize.AbsMax();


            }
            else {

                IMyUpgradeModule emitter;
                if (_isServer) 
                    emitter = ShieldComp.ActiveProjection?.Emitter;
                else 
                    emitter = (IMyUpgradeModule)MyEntities.GetEntityById(DsState.State.ActiveEmitterId, true);

                if (emitter == null) {
                    UpdateDimensions = true;
                    return;
                }


                var blockGridPosMeters = new Vector3D(emitter.Position) * emitter.CubeGrid.GridSize;
                if (!ManualProjectionDimensions)
                {
                    var construct = ConstructAaab;
                    if (construct.HalfExtents.LengthSquared() <= 0) construct = MyGrid.PositionComp.LocalAABB;
                    var needed = construct.HalfExtents + Vector3D.Abs(construct.Center - blockGridPosMeters - localOffsetMeters);
                    width = (float)needed.X;
                    height = (float)needed.Y;
                    depth = (float)needed.Z;
                }
                var localOffsetPosMeters = localOffsetMeters + blockGridPosMeters; 
                var emitterCenter = emitter.PositionComp.GetPosition();
                var offsetLMatrix = Matrix.CreateWorld(localOffsetPosMeters, Vector3D.Forward, Vector3D.Up);

                var translationInWorldSpace = emitterCenter + worldOffset;

                OffsetEmitterWMatrix = MatrixD.CreateWorld(translationInWorldSpace, gridMatrix.Forward, gridMatrix.Up);

                WorldEllipsoidCenter = OffsetEmitterWMatrix.Translation;

                var halfDistToCenter = Math.Max(30, 1000 - Vector3D.Distance(WorldEllipsoidCenter, emitterCenter));
                var vectorScale = new Vector3D(MathHelper.Clamp(width, 30, halfDistToCenter), MathHelper.Clamp(height, 30, halfDistToCenter), MathHelper.Clamp(depth, 30, halfDistToCenter));
                float multiplier = Effects.GetModifiedValue(DS_Structure.ModifierParameter.RadiusModifier, 1, true, false, false, false);
                float addition = Effects.GetModifiedValue(DS_Structure.ModifierParameter.RadiusModifier, 0, false, true, false, true);
                vectorScale *= multiplier * (_def?.Configurations?.RadiusModifier ?? 1);
                vectorScale.X += addition * (vectorScale.X / vectorScale.Max());
                if (vectorScale.X < 0.1) vectorScale.X = 0.1;
                vectorScale.Y += addition * (vectorScale.Y / vectorScale.Max());
                if (vectorScale.Y < 0.1) vectorScale.Y = 0.1;
                vectorScale.Z += addition * (vectorScale.Z / vectorScale.Max());
                if (vectorScale.Z < 0.1) vectorScale.Z = 0.1;

                DetectionMatrix = MatrixD.Rescale(OffsetEmitterWMatrix, vectorScale);
                ShieldShapeMatrix = MatrixD.Rescale(offsetLMatrix, vectorScale);

                ShieldSize = DetectionMatrix.Scale;
                SQuaternion = Quaternion.CreateFromRotationMatrix(OffsetEmitterWMatrix);
                ShieldSphere.Center = WorldEllipsoidCenter;
                ShieldSphere.Radius = ShieldSize.AbsMax();
            }

            ShieldSphere3K.Center = WorldEllipsoidCenter;
            WebSphere.Center = WorldEllipsoidCenter;

            SOriBBoxD.Center = WorldEllipsoidCenter;
            SOriBBoxD.Orientation = SQuaternion;

            if (_shapeChanged) {

                SOriBBoxD.HalfExtent = ShieldSize;
                ShieldAabbScaled.Min = -ShieldSize;
                ShieldAabbScaled.Max = ShieldSize;
                _ellipsoidSa.Update(DetectMatrixOutside.Scale.X, DetectMatrixOutside.Scale.Y, DetectMatrixOutside.Scale.Z);
                BoundingRange = ShieldSize.AbsMax();
                ShieldSphere3K.Radius = BoundingRange + 3000;
                WebSphere.Radius = BoundingRange + (IsStatic ? 20 : 10);

                _ellipsoidSurfaceArea = _ellipsoidSa.Surface;


                //scale = Math.Sqrt(Area(ShieldEllipsoid) / Area(ReferenceEllipsoid));
                var referenceEllipsoidAreaMod = 1;
                var scaleSquared = _ellipsoidSurfaceArea / (DefaultReferenceEllipsoidArea * referenceEllipsoidAreaMod);
                var rawScaler = Math.Sqrt(scaleSquared);
                _sizeScaler = (float)rawScaler;

                var size = DsState.State.RealGridHalfExtents.Volume * 2;
                var scaleMod = size * (size * 0.00000012d);
                var scaleSqrt = Math.Sqrt(scaleMod) - 1d;
                var safeSqrt = scaleSqrt <= 0 ? 0.1d : scaleSqrt;
                var volumeModifier = Math.Log10(safeSqrt);

                if (ShieldMode != ShieldType.Station && DsState.State.BlockDensity >= 1 && volumeModifier >= 1)
                    _sizeScaler /= (float)volumeModifier;
                
                if (_isServer) {
                    StateChangeRequest = true;
                    ShieldComp.ShieldVolume = DetectMatrixOutside.Scale.Volume;
                }
            }

            if (_shapeChanged) {

                var zeroMatrix = Matrix.Zero;
                var shieldMatrix = (Matrix)ShieldShapeMatrix;
                if (!_isDedicated) {                    

                    _shellPassive.PositionComp.SetLocalMatrix(ref zeroMatrix, null, true);  // Bug - Cannot just change X coord, so I reset first.
                    ShellActive.PositionComp.SetLocalMatrix(ref zeroMatrix, null, true);
                    _shellPassive.PositionComp.SetLocalMatrix(ref shieldMatrix, null, true);
                    ShellActive.PositionComp.SetLocalMatrix(ref shieldMatrix, null, true);
                }
                ShieldEnt.PositionComp.SetLocalMatrix(ref zeroMatrix, null, true);
                ShieldEnt.PositionComp.SetLocalMatrix(ref shieldMatrix, null, true);
                ShieldEnt.PositionComp.LocalAABB = BoundingBox.CreateFromHalfExtent(Vector3.Zero, (float) ShieldSize.AbsMax());
                ShieldEnt.PositionComp.WorldMatrix *= MyGrid.PositionComp.WorldMatrix.GetOrientation();

                ShapeChangeTick = _tick;
            }
            ShieldEnt.PositionComp.SetPosition(WorldEllipsoidCenter);
            BoundingBoxD.CreateFromSphere(ref WebSphere, out WebBox);
            BoundingBoxD.CreateFromSphere(ref ShieldSphere3K, out ShieldBox3K);
        }

        private void CreateMobileShape(Vector3D localOffsetMeters)
        {
            Vector3D size = ((DsState.State.GridHalfExtents * DsState.State.EllipsoidAdjust) + DsState.State.ShieldFudge) * (_def?.Configurations?.RadiusModifier ?? 1);

            float multiplier = Effects.GetModifiedValue(DS_Structure.ModifierParameter.RadiusModifier, 1, true, false, false, false);
            float addition = Effects.GetModifiedValue(DS_Structure.ModifierParameter.RadiusModifier, 0, false, true, false, false);
            size *= multiplier;
            size.X += addition * (size.X / size.Max());
            if (size.X < 0.1) size.X = 0.1;
            size.Y += addition * (size.Y / size.Max());
            if (size.Y < 0.1) size.Y = 0.1;
            size.Z += addition * (size.Z / size.Max());
            if (size.Z < 0.1) size.Z = 0.1;

            ShieldSize = size;

            var mobileMatrix = MatrixD.Rescale(MatrixD.Identity, ShieldSize);
            mobileMatrix.Translation = MyGrid.PositionComp.LocalAABB.Center + localOffsetMeters;
            ShieldShapeMatrix = mobileMatrix;
        }
        #endregion
    }
}

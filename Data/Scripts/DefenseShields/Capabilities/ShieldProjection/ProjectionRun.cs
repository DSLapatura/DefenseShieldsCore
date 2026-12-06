using VRage.Utils;

namespace DefenseShields
{
    using System;
    using Support;
    using Sandbox.Common.ObjectBuilders;
    using Sandbox.Game.Entities;
    using Sandbox.ModAPI;
    using VRage.Game.Components;
    using VRage.ModAPI;
    using VRage.ObjectBuilders;

    public partial class ShieldProjectionCapability
    {
        IMyEntity Entity => blockComp?.Entity;
        public override void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            base.Init(definition);

            if (definition.Projection == null) return;
            _projectionDef = definition.Projection;
            if (!ContainerInited)
            {
                PowerPreInit();
                UpdateBeforeNextFrame = true;
                if (!MyAPIGateway.Utilities.IsDedicated) blockComp.NeedsUpdate |= MyEntityUpdateEnum.EACH_FRAME;
                else blockComp.NeedsUpdate |= MyEntityUpdateEnum.EACH_10TH_FRAME;
                Emitter = (IMyUpgradeModule)Entity;
                ContainerInited = true;
                if (Session.Enforced.Debug == 3) Log.Line($"ContainerInited: EmitterId [{Emitter.EntityId}]");
            }

            StorageSetup();
        }

        public override bool IsSerialized()
        {
            if (MyAPIGateway.Multiplayer.IsServer)
            {
                if (Emitter.Storage != null) EmiState.SaveState();
            }
            return false;
        }

        private bool _addedToScene;
        public override void OnAddedToScene()
        {
            base.OnAddedToScene();
            _addedToScene = true;
            MyGrid = (MyCubeGrid)Emitter.CubeGrid;
            MyCube = Emitter as MyCubeBlock;
            if (MyCube != null) MyCube.NeedsWorldMatrix = true;
            SetEmitterType();
            RegisterEvents();
            if (Session.Enforced.Debug == 3) Log.Line($"OnAddedToScene: {EmitterMode} - EmitterId [{Emitter.EntityId}]");

        }

        public override void UpdateOnceBeforeFrame()
        {
            base.UpdateOnceBeforeFrame();
            if (!_bInit) BeforeInit();
            else if (_bCount < SyncCount * _bTime)
            {
                UpdateBeforeNextFrame = true;
                if (ShieldComp?.DefenseShields?.MyGrid == MyGrid) _bCount++;
            }
            else _readyToSync = true;

        }

        public override void UpdateBeforeSimulation()
        {
            try
            {
                base.UpdateBeforeSimulation();
                _tick = Session.Instance.Tick;
                _tick60 = _tick % 60 == 0;
                var wait = _isServer && !_tick60 && EmiState.State.Backup;
                MyGrid = MyCube.CubeGrid;
                if (wait || MyGrid?.Physics == null) return;

                IsStatic = MyGrid.IsStatic;
                Timing();
                if (ControllerLink())
                {
                    Animation.BlockAnimationActive = true;
                }
                else
                {
                    Animation.BlockAnimationActive = false;
                    return;
                }

                if (!_isDedicated && UtilsStatic.DistanceCheck(Emitter, 1000, EmiState.State.BoundingRange))
                {
                    var blockCam = MyCube.PositionComp.WorldVolume;
                    if (MyAPIGateway.Session.Camera.IsInFrustum(ref blockCam)) UpdateEmissiveColor();
                }
            }
            catch (Exception ex) { Log.Line($"Exception in UpdateBeforeSimulation: {ex}"); }
        }

        public override void UpdateBeforeSimulation10()
        {
            try
            {
                base.UpdateBeforeSimulation10();
                if (_count++ == 5) _count = 0;
                var wait = _isServer && _count != 0 && EmiState.State.Backup;

                MyGrid = MyCube.CubeGrid;
                if (wait || MyGrid?.Physics == null) return;
                IsStatic = MyGrid.IsStatic;

                ControllerLink();
            }
            catch (Exception ex) { Log.Line($"Exception in UpdateBeforeSimulation10: {ex}"); }
        }

        public override void OnRemovedFromScene()
        {
            base.OnRemovedFromScene();
            if (Session.Enforced.Debug == 3) Log.Line($"OnRemovedFromScene: {EmitterMode} - EmitterId [{Emitter.EntityId}]");
            if (ShieldComp?.StationEmitter == this) ShieldComp.StationEmitter = null;
            if (ShieldComp?.ShipEmitter == this) ShieldComp.ShipEmitter = null;
            RegisterEvents(false);
        }

        public override void OnBeforeRemovedFromContainer()
        {
            base.OnBeforeRemovedFromContainer();
            if (Entity.InScene) OnRemovedFromScene();
        }

        public override void Close()
        {
            base.Close();
            if (Session.Enforced.Debug == 3) Log.Line($"Close: {EmitterMode} - EmitterId [{Entity.EntityId}]");
            //if (Session.Instance.Emitters.Contains(this)) Session.Instance.Emitters.Remove(this);

            if (ShieldComp?.StationEmitter == this)
            {
                if ((int)EmitterMode == ShieldComp.EmitterMode)
                {
                    ShieldComp.EmitterLos = false;
                    ShieldComp.EmitterEvent = true;
                }
                ShieldComp.StationEmitter = null;
            }
            else if (ShieldComp?.ShipEmitter == this)
            {
                if ((int)EmitterMode == ShieldComp.EmitterMode)
                {
                    ShieldComp.EmitterLos = false;
                    ShieldComp.EmitterEvent = true;
                }
                ShieldComp.ShipEmitter = null;
            }
            ShieldComp = null;
            if (Sink != null)
            {
                ResourceInfo = new MyResourceSinkInfo
                {
                    ResourceTypeId = _gId,
                    MaxRequiredInput = 0f,
                    RequiredInputFunc = null
                };
                Sink.Init(MyStringHash.GetOrCompute("Utility"), ResourceInfo);
                Sink = null;
            }
        }

        public override void MarkForClose()
        {
            if (Session.Enforced.Debug == 3) Log.Line($"MarkForClose: {EmitterMode} - EmitterId [{Entity.EntityId}]");
        }
    }
}
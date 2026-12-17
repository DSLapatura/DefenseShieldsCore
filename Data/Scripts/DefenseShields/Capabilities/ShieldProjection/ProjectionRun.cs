using System;
using DefenseShields.Support;
using Sandbox.ModAPI;
using VRage.ModAPI;

namespace DefenseShields
{
    public partial class ShieldProjectionCapability
    {
        public override void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            base.Init(definition);
            _projectionDef = definition.Projection;
            Emitter = Block;
            _isServer = MyAPIGateway.Multiplayer.IsServer;
            _isDedicated = MyAPIGateway.Utilities.IsDedicated;
            Sink = blockComp.EnsurePowerSink(definition.RequiredPowerMW);
            StorageSetup();
            blockComp.NeedsUpdate |= _isDedicated ? MyEntityUpdateEnum.EACH_10TH_FRAME : MyEntityUpdateEnum.EACH_FRAME;
            UpdateBeforeNextFrame = true;
        }

        public override void OnAddedToScene()
        {
            if (_addedToScene) return;
            base.OnAddedToScene();
            _removed = false;
            _addedToScene = true;
            RegisterEvents();
            ControllerLink();
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (!_addedToScene && Emitter.InScene) OnAddedToScene();
            if (Session.Instance == null || MyGrid?.Physics == null)
            {
                UpdateBeforeNextFrame = true;
                return;
            }
            _bInit = true;
            Sink?.Update();
            UpdateProjection();
        }

        public override void UpdateBeforeSimulation() { if (!_isDedicated) UpdateProjection(); }
        public override void UpdateBeforeSimulation10() { if (_isDedicated) UpdateProjection(); }

        private void UpdateProjection()
        {
            if (_removed || !_bInit || Session.Instance == null) return;
            try
            {
                _tick = Session.Instance.Tick;
                _count = (int)(_tick % 60);
                _lCount = (int)(_tick / 60 % 10);
                var available = ControllerLink();
                RefreshSelection(ShieldComp);
                if (!_isServer)
                {
                    if (ShieldComp?.ActiveProjection == this && !EmiState.State.Los) LosLogic();
                    UpdateAnimation();
                    return;
                }

                var state = EmiState.State;
                var link = Linked;
                var backup = available && ShieldComp.ActiveProjection != this;
                var activeId = available && !backup ? Emitter.EntityId : 0;
                var changed = state.Link != link || state.Backup != backup || state.Suspend == available ||
                    state.Compatible != (_resolvedMode >= 0) || state.Mode != _resolvedMode || state.ActiveEmitterId != activeId;
                state.Link = link;
                state.Backup = backup;
                state.Suspend = !available;
                state.Compatible = _resolvedMode >= 0;
                state.Mode = _resolvedMode;
                state.ActiveEmitterId = activeId;
                var oldLos = state.Los;
                if (activeId != 0)
                {
                    LosLogic();
                    PublishSelection(ShieldComp, this);
                }
                changed |= oldLos != state.Los;
                if (changed || !_firstSync || _tick % 180 == 0) NeedUpdate();
                UpdateAnimation();
                if (!_isDedicated && _count == 29) TerminalRefresh();
            }
            catch (Exception ex) { Log.Line($"Exception in Projection update: {ex}"); }
        }

        public override bool IsSerialized()
        {
            if (_isServer && Emitter != null) EmiState?.SaveState(true);
            return false;
        }

        public override void OnRemovedFromScene()
        {
            _removed = true;
            _addedToScene = false;
            if (Animation != null) Animation.BlockAnimationActive = false;
            RegisterEvents(false);
            base.OnRemovedFromScene();
        }

        public override void Close()
        {
            OnRemovedFromScene();
            base.Close();
        }

        public override void MarkForClose() { OnRemovedFromScene(); }
    }
}

using System;
using System.Text;
using DefenseShields.Support;
using Sandbox.ModAPI;
using VRage.ModAPI;

namespace DefenseShields
{
    // Shared lifecycle for support abilities. Projection keeps its LOS-specific update path.
    public abstract class ShieldLinkedCapability : CapabilityBase
    {
        internal bool Available;
        protected bool IsServer;
        private bool _ready, _inScene, _removed;
        private uint _lastSyncTick;
        protected abstract bool ValidDefinition { get; }
        protected abstract void RegisterSource(ShieldGridComponent comp);
        protected abstract void UnregisterSource(ShieldGridComponent comp);
        protected abstract void Synchronize(bool force);
        protected virtual void CreateControls() { }
        protected virtual string CapabilityName { get { return this is ShieldEnhancementCapability ? "Enhancement" : "Damage modulation"; } }
        protected virtual void AppendDetails(StringBuilder text) { }

        public override void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            base.Init(definition);
            IsServer = MyAPIGateway.Multiplayer.IsServer;
            Sink = blockComp.EnsurePowerSink(definition.RequiredPowerMW);
            blockComp.NeedsUpdate |= MyAPIGateway.Utilities.IsDedicated ? MyEntityUpdateEnum.EACH_10TH_FRAME : MyEntityUpdateEnum.EACH_FRAME;
            UpdateBeforeNextFrame = true;
        }

        public override void OnAddedToScene()
        {
            if (_inScene) return;
            base.OnAddedToScene();
            _inScene = true;
            _removed = false;
            Block.AppendingCustomInfo += AppendInfo;
            ControllerLink();
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (!_inScene && Block.InScene) OnAddedToScene();
            if (Session.Instance == null || MyGrid?.Physics == null) { UpdateBeforeNextFrame = true; return; }
            _ready = true;
            if (ValidDefinition) CreateControls();
            UpdateSupport();
        }

        internal bool RefreshAvailability()
        {
            return Available = !_removed && _ready && ControllerLink();
        }

        protected override bool CheckControllerLink()
        {
            return !_removed && _ready && ValidDefinition && MyCube.IsWorking &&
                (Sink == null || Sink.IsPowerAvailable(_gId, _def.RequiredPowerMW));
        }

        protected override void OnControllerLinkChanged(ShieldGridComponent previousComp, DefenseShields previousController)
        {
            if (previousComp != ShieldComp && previousComp != null) UnregisterSource(previousComp);
            if (!_removed && ShieldComp != null) RegisterSource(ShieldComp);
            previousController?.RefreshSupportCapabilities();
        }

        public override void UpdateBeforeSimulation() { if (!MyAPIGateway.Utilities.IsDedicated) UpdateSupport(); }
        public override void UpdateBeforeSimulation10() { if (MyAPIGateway.Utilities.IsDedicated) UpdateSupport(); }

        private void UpdateSupport()
        {
            if (!_ready || _removed || Session.Instance == null) return;
            try
            {
                RefreshAvailability();
                var tick = Session.Instance.Tick;
                var force = tick - _lastSyncTick >= 180;
                if (force) _lastSyncTick = tick;
                Synchronize(force);
            }
            catch (Exception ex) { Log.Line($"Exception in support capability {GetType().Name}: {ex}"); }
        }

        public override bool WantsAnimation { get { return Available && Selected && LinkedController?.DsState?.State.Online == true; } }
        protected abstract bool Selected { get; }

        private void AppendInfo(IMyTerminalBlock block, StringBuilder text)
        {
            text.AppendLine().Append(CapabilityName)
                .Append(" — ").Append(!ValidDefinition ? "Invalid definition" : RequiresController && !Linked ? "No compatible controller" :
                    !Available ? "Unavailable" : Selected ? "Active" : "Standby").AppendLine();
            AppendDetails(text);
        }

        public override void OnRemovedFromScene()
        {
            if (_inScene) Block.AppendingCustomInfo -= AppendInfo;
            _removed = true;
            _inScene = false;
            Available = false;
            base.OnRemovedFromScene();
        }

        public override void MarkForClose() { OnRemovedFromScene(); }
        public override void Close() { OnRemovedFromScene(); base.Close(); }
    }
}

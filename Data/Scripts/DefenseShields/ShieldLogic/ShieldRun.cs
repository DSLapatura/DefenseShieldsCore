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

    using DSEnhancedVisuals;

    public partial class DefenseShields
    {
        public DefenseShieldsBlock blockComp;

        public IMyEntity Entity => blockComp?.Entity;

        #region Simulation

        public void Init(DS_Structure.ShieldControllerDefinition definition)
        {
            _def = definition;

            if (!_containerInited)
            {
                PowerPreInit();
                blockComp.NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
                blockComp.NeedsUpdate |= MyEntityUpdateEnum.EACH_FRAME;

                _containerInited = true;
            }

            SetEnforcements();

            MaxString = Localization.GetText("InfoShieldMaxString");
            CapString = Localization.GetText("InfoShieldCapString");
            Shield = (IMyUpgradeModule)Entity;
            SuppressHex = !_def?.Visuals?.AlwaysHideHitFaces ?? false;//Shield.BlockDefinition.SubtypeName.Contains("GFA");
            MyCube = (MyCubeBlock)Entity;
            StorageSetup();
            if (Entity.InScene) OnAddedToScene();
        }

        public void OnAddedToScene()
        {

            if (Session.Enforced.Debug == 3) Log.Line($"OnAddedToScene: GridId:{Shield.CubeGrid.EntityId} - ShieldId [{Shield.EntityId}]");

            MyGrid = MyCube?.CubeGrid;
            RegisterEvents();
            AssignSlots();
            _resetEntity = true;

        }

        public void UpdateOnceBeforeFrame()
        {
            if (!_bInit) BeforeInit();
            else if (_bCount < SyncCount * _bTime)
            {
                blockComp.NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
                if (ShieldComp?.DefenseShields != null && ShieldComp.DefenseShields.Warming) _bCount++;
            }
            else _readyToSync = true;
        }

        public void UpdateBeforeSimulation()
        {
            try
            {
                ShieldRun();
                UpdateProjectileDetector();

                if (StateChangeRequest)
                    ShieldChangeState();
            }
            catch (Exception ex) { Log.Line($"Exception in UpdateBeforeSimulation: {ex}"); }
        }

        public bool IsSerialized()
        {
            if (MyAPIGateway.Multiplayer.IsServer)
            {
                if (Shield.Storage != null)
                {
                    DsState.SaveState();
                    DsSet.SaveSettings();
                }
            }
            return false;
        }

        public void OnRemovedFromScene()
        {
            RemoveIntegrityProtection();
            EnhancedVisuals.Remove(this);
            if (!_allInited) return;
            if (Session.Enforced.Debug >= 3) Log.Line($"OnRemovedFromScene: {ShieldMode} - GridId:{Shield.CubeGrid.EntityId} - ShieldId [{Shield.EntityId}]");

            if (ShieldComp?.DefenseShields == this)
            {
                OfflineShield(true, false, true);
                UnloadProjectileDetector();
                ShieldComp.DefenseShields = null;
            }

            RegisterEvents(false);
            InitEntities(false);
            _shellPassive?.Render?.RemoveRenderObjects();
            ShellActive?.Render?.RemoveRenderObjects();
            ShieldEnt?.Render?.RemoveRenderObjects();
        }

        public void Close()
        {
            RemoveIntegrityProtection();
            EnhancedVisuals.Remove(this);
            if (!_allInited) return;
            if (Session.Enforced.Debug >= 3) Log.Line($"Close: {ShieldMode} - ShieldId [{Shield.EntityId}]");

            if (ShieldComp?.DefenseShields == this)
            {
                OfflineShield(true, false, true);
                UnloadProjectileDetector();
                ShieldComp.DefenseShields = null;
            }

            if (Session.Instance.Controllers.Contains(this)) Session.Instance.Controllers.Remove(this);
            bool value1;

            if (Session.Instance.FunctionalShields.ContainsKey(this)) Session.Instance.FunctionalShields.TryRemove(this, out value1);

            Icosphere = null;
            InitEntities(false);
            MyAPIGateway.Session.OxygenProviderSystem.RemoveOxygenGenerator(_ellipsoidOxyProvider);
            if (_sink != null)
            {
                _resourceInfo = new MyResourceSinkInfo
                {
                    ResourceTypeId = GId,
                    MaxRequiredInput = 0f,
                    RequiredInputFunc = null
                };
                _sink.Init(MyStringHash.GetOrCompute("Defense"), _resourceInfo);
                _sink = null;
            }

            ShieldComp = null;

        }
        #endregion
    }
}

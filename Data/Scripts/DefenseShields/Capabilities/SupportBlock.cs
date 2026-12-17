using VRage.Utils;

namespace DefenseShields
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Support;
    using Sandbox.Common.ObjectBuilders;
    using Sandbox.Game.Entities;
    using Sandbox.Game.EntityComponents;
    using Sandbox.ModAPI;
    using VRage.Game;
    using VRage.Game.ObjectBuilders.Definitions;
    using VRage.Game.Components;
    using VRage.ModAPI;
    using VRage.ObjectBuilders;

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_UpgradeModule), false)]
    public partial class ShieldSupportBlock : MyGameLogicComponent
    {
        public bool inited = false;
        public bool isDS = true;
        public List<CapabilityBase> Capabilities;
        public BlockAnimation Animation;
        internal MyResourceSinkComponent PowerSink { get { return _power?.Sink; } }
        private SupportPowerSink _power;
        private bool _animationWasActive;

        internal MyResourceSinkComponent EnsurePowerSink(float requiredPower)
        {
            if (_power == null)
            {
                var block = (IMyFunctionalBlock)Entity;
                _power = new SupportPowerSink(Entity.Components.Get<MyResourceSinkComponent>(),
                    () => block.Enabled && block.IsFunctional, (MyCubeBlock)Entity);
                if (_power.OwnsSink)
                {
                    Entity.Components.Add(PowerSink);
                    // The block is already registered by this deferred initialization.
                    // Later grid/group transfers register its attached sink through the game.
                    if (Entity.InScene) GetPowerDistributor()?.AddSink(PowerSink);
                }
            }
            _power.Require(requiredPower);
            return PowerSink;
        }

        private MyResourceDistributorComponent GetPowerDistributor()
        {
            return ((IMyFunctionalBlock)Entity).CubeGrid.ResourceDistributor as MyResourceDistributorComponent;
        }

        private void ReleasePowerSink()
        {
            if (_power == null) return;
            if (_power.OwnsSink)
            {
                // Scene removal normally unregisters it. Also handle removal of this logic alone.
                if (Entity.InScene) GetPowerDistributor()?.RemoveSink(PowerSink);
                if (Entity.Components.Get<MyResourceSinkComponent>() == PowerSink)
                    Entity.Components.Remove<MyResourceSinkComponent>();
            }
            else _power.Restore();
            _power = null;
        }

        #region Simulation
        public override void OnAddedToContainer()
        {

        }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            base.Init(objectBuilder);
            // All mods finish definition registration before the first simulation frame.
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        private void InitializeCapabilities()
        {
            var block = Entity as IMyTerminalBlock;
            ShieldCustomData.Refresh(block);
            DS_Structure.ShieldSupportBlockDefinition definition = null;
            if (block != null && DefenseShieldInit.ShieldSupportBlockDefinitions.TryGetValue(block.BlockDefinition.SubtypeName, out definition))
            {
                InitializeSupportSettings(definition);
                Capabilities = new List<CapabilityBase>();
                Animation = new BlockAnimation(block, definition.BlockAnim);

                if (definition.Effects != null && definition.Effects.Length > 0)
                {
                    var cap = new ShieldEnhancementCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }

                if (definition.Projection != null)
                {
                    var cap = new ShieldProjectionCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }
                if (definition.Modulation != null)
                {
                    var cap = new ShieldDamageModulationCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }
                if (definition.EwarProtection != null)
                {
                    var cap = new ShieldEwarProtectionCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }
                if (definition.IntegrityProtection != null)
                {
                    var cap = new ShieldIntegrityProtectionCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }
                if (definition.Authentication != null)
                {
                    var cap = new ShieldAuthenticationCapability();
                    cap.blockComp = this;
                    cap.Animation = Animation;
                    cap.Init(definition);
                    Capabilities.Add(cap);
                }
            }
            else
            {
                isDS = false;
                inited = true;
                return;
            }
            inited = true;
            if (Entity.InScene) OnAddedToScene();
        }

        public override void OnAddedToScene()
        {
            if (!isDS || Capabilities == null) return;
            foreach (var cap in Capabilities)
            {
                cap.OnAddedToScene();
            }
        }

        public override void UpdateOnceBeforeFrame()
        {
            base.UpdateOnceBeforeFrame();
            if (!inited) InitializeCapabilities();
            if (!isDS || Capabilities == null) return;
            foreach (var cap in Capabilities)
            {
                if (cap.UpdateBeforeNextFrame)
                {
                    cap.UpdateBeforeNextFrame = false;
                    cap.UpdateOnceBeforeFrame();
                } 
            }
        }

        public override void UpdateBeforeSimulation()
        {
            if (!isDS || Capabilities == null) return;
            _power?.Update();
            foreach (var cap in Capabilities)
            {
                cap.UpdateBeforeSimulation();
            }
            SynchronizeSupport();
            var animated = Capabilities.FirstOrDefault(cap => cap.WantsAnimation);
            if (Animation != null)
            {
                if (animated == null && _animationWasActive) Animation.BlockReset(true);
                Animation.BlockAnimationActive = animated != null;
                _animationWasActive = animated != null;
                if (animated != null) Animation.EmissiveColor = animated.AnimationColor;
                Animation.BlockMoveAnimation();
            }
        }

        internal T GetCapability<T>() where T : CapabilityBase
        {
            return Capabilities?.OfType<T>().FirstOrDefault();
        }

        public override void UpdateBeforeSimulation10()
        {
            if (!isDS || Capabilities == null) return;
            _power?.Update();
            foreach (var cap in Capabilities) cap.UpdateBeforeSimulation10();
            SynchronizeSupport();
        }

        public override bool IsSerialized()
        {
            if (!isDS || Capabilities == null) return false;
            SaveSupportSettings();
            foreach (var cap in Capabilities)
            {
                cap.IsSerialized();
            }
            return false;
        }

        public override void OnBeforeRemovedFromContainer()
        {
            if (Entity.InScene) OnRemovedFromScene();
        }

        public override void OnRemovedFromScene()
        {
            if (!isDS || Capabilities == null) return;
            foreach (var cap in Capabilities)
            {
                cap.OnRemovedFromScene();
            }
        }

        public override void MarkForClose()
        {
            if (Capabilities != null) foreach (var cap in Capabilities) cap.MarkForClose();
            base.MarkForClose();
        }

        public override void Close()
        {
            base.Close();
            if (!isDS || Capabilities == null) return;
            foreach (var cap in Capabilities)
            {
                cap.Close();
            }
            ReleasePowerSink();
            SaveSupportSettings();
        }
        #endregion
    }
}

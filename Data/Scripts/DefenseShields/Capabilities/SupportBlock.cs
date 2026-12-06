using VRage.Utils;

namespace DefenseShields
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Support;
    using Sandbox.Common.ObjectBuilders;
    using Sandbox.Game.Entities;
    using Sandbox.ModAPI;
    using VRage.Game.Components;
    using VRage.ModAPI;
    using VRage.ObjectBuilders;

    public partial class ShieldSupportBlock : MyGameLogicComponent
    {
        public bool inited = false;
        public bool isDS = true;
        public List<CapabilityBase> Capabilities;
        public BlockAnimation Animation;

        #region Simulation
        public override void OnAddedToContainer()
        {

        }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            base.Init(objectBuilder);
            var block = Entity as IMyTerminalBlock;
            DS_Structure.ShieldSupportBlockDefinition definition = null;
            if (DefenseShieldInit.ShieldSupportBlockDefinitions.TryGetValue(block.BlockDefinition.SubtypeName, out definition))
            {
                Capabilities = new List<CapabilityBase>();
                Animation = new BlockAnimation(block, definition.BlockAnim);

                if (definition.Projection != null)
                {
                    var cap = new ShieldProjectionCapability();
                    cap.blockComp = this;
                    cap.Init(definition);
                    cap.Animation = Animation;
                    Capabilities.Add(cap);
                }
            }
            else
            {
                isDS = false;
                return;
            }
            inited = true;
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
            if (!isDS || Capabilities == null) return;
            foreach (var cap in Capabilities)
            {
                if (cap.UpdateBeforeNextFrame)
                {
                    cap.UpdateOnceBeforeFrame();
                    cap.UpdateBeforeNextFrame = false;
                } 
            }
        }

        public override void UpdateBeforeSimulation()
        {
            if (!isDS || Capabilities == null) return;
            Animation?.BlockMoveAnimation();
            foreach (var cap in Capabilities)
            {
                cap.UpdateBeforeSimulation();
            }
        }

        public override bool IsSerialized()
        {
            if (!isDS || Capabilities == null) return false;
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
        }
        #endregion
    }
}
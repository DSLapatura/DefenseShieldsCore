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

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_UpgradeModule), false, "DSControlLarge", "DSControlSmall", "DSControlTable", "NPCControlSB", "NPCControlLB")]
    public partial class DefenseShieldsBlock : MyGameLogicComponent
    {
        public bool inited = false;
        public bool isDS = true;
        public DefenseShields shieldLogic;


        #region Simulation
        public override void OnAddedToContainer()
        {

        }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            base.Init(objectBuilder);
            var block = Entity as IMyTerminalBlock;
            DS_Structure.ShieldControllerDefinition definition;
            if (DefenseShieldInit.ShieldControllerDefinitions.TryGetValue(block.BlockDefinition.SubtypeName, out definition))
            {
                shieldLogic = new DefenseShields();
                shieldLogic.blockComp = this;
                shieldLogic?.Init(definition);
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
            if (!isDS) return;
            shieldLogic?.OnAddedToScene();
        }

        public override void UpdateOnceBeforeFrame()
        {
            base.UpdateOnceBeforeFrame();
            if (!isDS) return;
            shieldLogic?.UpdateOnceBeforeFrame();
        }

        public override void UpdateBeforeSimulation()
        {
            if (!isDS) return;
            shieldLogic?.UpdateBeforeSimulation();
        }

        public override bool IsSerialized()
        {
            if (!isDS) return false;
            return shieldLogic?.IsSerialized() ?? false;
        }

        public override void OnBeforeRemovedFromContainer()
        {
            if (Entity.InScene) OnRemovedFromScene();
        }

        public override void OnRemovedFromScene()
        {
            if (!isDS) return;
            shieldLogic?.OnRemovedFromScene();
        }

        public override void MarkForClose()
        {
            base.MarkForClose();
        }

        public override void Close()
        {
            base.Close();
            if (!isDS) return;
            shieldLogic?.Close();
        }
        #endregion
    }
}
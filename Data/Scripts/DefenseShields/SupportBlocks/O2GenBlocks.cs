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

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_OxygenGenerator), false, "DSSupergen")]
    public partial class O2GeneratorsBlock : MyGameLogicComponent
    {
        public bool inited = false;
        public bool isDS = true;
        public O2Generators o2GenLogic;


        #region Simulation
        public override void OnAddedToContainer()
        {

        }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            base.Init(objectBuilder);
            var block = Entity as IMyTerminalBlock;
            DS_Structure.ShieldO2GeneratorDefinition definition;
            if (DefenseShieldInit.ShieldO2GeneratorDefinitions.TryGetValue(block.BlockDefinition.SubtypeName, out definition))
            {
                o2GenLogic = new O2Generators();
                o2GenLogic.blockComp = this;
                o2GenLogic?.Init(definition);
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
            o2GenLogic?.OnAddedToScene();
        }

        public override void UpdateOnceBeforeFrame()
        {
            base.UpdateOnceBeforeFrame();
            if (!isDS) return;
            o2GenLogic?.UpdateOnceBeforeFrame();
        }

        public override void UpdateBeforeSimulation10()
        {
            if (!isDS) return;
            o2GenLogic?.UpdateBeforeSimulation10();
        }

        public override bool IsSerialized()
        {
            if (!isDS) return false;
            return o2GenLogic?.IsSerialized() ?? false;
        }

        public override void OnBeforeRemovedFromContainer()
        {
            if (Entity.InScene) OnRemovedFromScene();
        }

        public override void OnRemovedFromScene()
        {
            if (!isDS) return;
            o2GenLogic?.OnRemovedFromScene();
        }

        public override void MarkForClose()
        {
            base.MarkForClose();
        }

        public override void Close()
        {
            base.Close();
            if (!isDS) return;
            o2GenLogic?.Close();
        }
        #endregion
    }
}
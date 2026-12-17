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

    public partial class CapabilityBase
    {
        public ShieldSupportBlock blockComp;
        IMyEntity Entity => blockComp?.Entity;
        public virtual void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            _def = definition;
            Block = (IMyUpgradeModule)Entity;
        }

        public virtual bool IsSerialized()
        {
            return false;
        }

        public virtual void OnAddedToScene()
        {
            MyCube = Block as MyCubeBlock;
            MyGrid = (MyCubeGrid)Block.CubeGrid;

            if (MyCube != null) MyCube.NeedsWorldMatrix = true;
        }

        public virtual void UpdateOnceBeforeFrame()
        {

        }

        public virtual void UpdateBeforeSimulation()
        {
            try
            {
                //MyGrid = MyCube.CubeGrid;
            }
            catch (Exception ex) { Log.Line($"Exception in UpdateBeforeSimulation: {ex}"); }
        }

        public virtual void UpdateBeforeSimulation10()
        {
            try
            {
                //MyGrid = MyCube.CubeGrid;
            }
            catch (Exception ex) { Log.Line($"Exception in UpdateBeforeSimulation10: {ex}"); }
        }

        public virtual void OnRemovedFromScene()
        {
            ClearControllerLink();
        }

        public virtual void OnBeforeRemovedFromContainer()
        {

        }

        public virtual void Close()
        {
            ClearControllerLink();
            if (Sink != null && Sink != blockComp?.PowerSink)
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
            Sink = null;
        }

        public virtual void MarkForClose()
        {

        }
    }
}

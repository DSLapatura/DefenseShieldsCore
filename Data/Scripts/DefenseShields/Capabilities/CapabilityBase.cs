using System.Collections.Concurrent;
using System.Collections.Generic;
using DefenseShields.Support;
using Sandbox.Game.Entities;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace DefenseShields
{
    public partial class CapabilityBase
    {
        internal ShieldGridComponent ShieldComp;
        internal bool Linked = false;

        internal MyResourceSinkInfo ResourceInfo;
        internal bool InControlPanel => MyAPIGateway.Gui.GetCurrentScreen == MyTerminalPageEnum.ControlPanel;
        internal bool InThisTerminal => Session.Instance.LastTerminalId == Block.EntityId;

        protected const int SyncCount = 60;

        protected readonly MyDefinitionId _gId = new MyDefinitionId(typeof(MyObjectBuilder_GasProperties), "Electricity");

        internal DSUtils _dsUtil = new DSUtils();

        protected DS_Structure.ShieldSupportBlockDefinition _def;
        public DS_Structure.ShieldSupportBlockDefinition SupportBlockDef
        {
            get { return _def; }
        }

        public BlockAnimation Animation;

        internal MyResourceSinkComponent Sink { get; set; }

        internal bool ContainerInited { get; set; }
        internal IMyUpgradeModule Block { get; set; }
        internal MyCubeGrid MyGrid { get; set; }
        internal MyCubeBlock MyCube { get; set; }

        internal bool UpdateBeforeNextFrame
        {
            get { return _updateBeforeNextFrame; }
            set 
            {
                if (value)
                {
                    blockComp.NeedsUpdate |= VRage.ModAPI.MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
                }
                _updateBeforeNextFrame = value;
            }
        }

        bool _updateBeforeNextFrame;
    }
}

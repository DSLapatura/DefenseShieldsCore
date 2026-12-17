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
        internal DefenseShields LinkedController { get; private set; }

        // Finding a controller must not depend on the shield already being online.
        protected bool ControllerLink()
        {
            var previousComp = ShieldComp;
            var previousController = LinkedController;
            MyCube = Block as MyCubeBlock;
            MyGrid = Block?.CubeGrid as MyCubeGrid;
            ShieldComp = null;
            LinkedController = null;
            if (MyGrid != null && !MyGrid.MarkedForClose && MyGrid.Physics != null)
            {
                MyGrid.Components.TryGet(out ShieldComp);
                if (ShieldComp == null)
                {
                    ShieldComp = new ShieldGridComponent(null);
                    MyGrid.Components.Add(ShieldComp);
                }
                var controller = ShieldComp.DefenseShields;
                if (controller == null)
                {
                    // Before the first projection is published the controller has not claimed the bus.
                    foreach (var cube in MyGrid.GetFatBlocks())
                    {
                        var candidate = cube.GameLogic?.GetAs<DefenseShieldsBlock>()?.shieldLogic;
                        if (!MatchesController(candidate)) continue;
                        if (controller == null || candidate.Entity.EntityId < controller.Entity.EntityId) controller = candidate;
                    }
                }
                if (MatchesController(controller)) LinkedController = controller;
            }
            Linked = LinkedController != null;
            if (previousComp != ShieldComp || previousController != LinkedController)
                OnControllerLinkChanged(previousComp, previousController);
            return MyGrid != null && !MyGrid.MarkedForClose && MyGrid.Physics != null && (Linked || !RequiresController) && CheckControllerLink();
        }

        private bool MatchesController(DefenseShields controller)
        {
            return _def != null && controller?.Shield != null && controller.MyCube != null && controller.MyGrid == MyGrid &&
                !controller.Entity.MarkedForClose && controller.MyCube.IsFunctional &&
                MatchesController(_def.ControllerSubtypeIds, controller.Shield.BlockDefinition.SubtypeName);
        }

        protected virtual bool CheckControllerLink() { return true; }
        protected virtual bool RequiresController { get { return true; } }
        protected virtual void OnControllerLinkChanged(ShieldGridComponent previousComp, DefenseShields previousController) { }

        protected void ClearControllerLink()
        {
            var previousComp = ShieldComp;
            var previousController = LinkedController;
            ShieldComp = null;
            LinkedController = null;
            Linked = false;
            if (previousComp != null || previousController != null) OnControllerLinkChanged(previousComp, previousController);
        }

        internal static bool TakesPrecedence(int priority, long entityId, int otherPriority, long otherEntityId)
        {
            return priority > otherPriority || priority == otherPriority && entityId < otherEntityId;
        }

        internal static bool MatchesController(string[] subtypes, string subtype)
        {
            if (subtypes == null || subtypes.Length == 0) return true;
            foreach (var allowed in subtypes) if (allowed == subtype) return true;
            return false;
        }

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
        public virtual bool WantsAnimation { get { return false; } }
        public virtual Color AnimationColor { get { return LinkedController?.DsState != null ? UtilsStatic.GetShieldColorFromFloat(LinkedController.DsState.State.ShieldPercent) : Color.White; } }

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

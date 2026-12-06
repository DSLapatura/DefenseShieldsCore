using Sandbox.Game.Entities;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Definitions;

namespace DefenseShields
{
    public partial class ShieldEnhancementCapability : CapabilityBase
    {

        private const float Power = 0.01f;

        private uint _tick;
        private int _count = -1;
        private int _bCount;
        private int _bTime;
        private bool _firstLoop = true;
        private bool _readyToSync;
        private bool _firstSync;
        private bool _tick60;
        private bool _isServer;
        private bool _isDedicated;
        private bool _bInit;

        private DS_Structure.ShieldEnhancementDef _enhancementdef;
        public DS_Structure.ShieldEnhancementDef ShieldEnhancementDef
        {
            get { return _enhancementdef; }
        }

        internal EnhancerState EnhState { get; set; }

    }
}

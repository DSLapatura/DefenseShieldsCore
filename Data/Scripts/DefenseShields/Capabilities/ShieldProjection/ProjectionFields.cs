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
    public partial class ShieldProjectionCapability : CapabilityBase
    {
        internal List<Vector3D> LosScaledCloud = new List<Vector3D>(2000);

        private string PlasmaEmissive => _def?.BlockAnim?.EmiissiveMaterialName ?? "PlasmaEmissive";

        private readonly List<int> _vertsSighted = new List<int>();
        private readonly ConcurrentDictionary<int, bool> _blocksLos = new ConcurrentDictionary<int, bool>();

        private DS_Structure.ShieldProjectionDef _projectionDef;
        public DS_Structure.ShieldProjectionDef ShieldProjectionDef
        {
            get { return _projectionDef; }
        }

        private uint _tick;
        private int _age;
        private int _count = -1;
        private int _lCount;
        private int _bCount;
        private int _bTime;
        private int _unitSpherePoints = 2000;
        private float _power = 0.01f;

        private bool _readyToSync;
        private bool _firstSync;
        private bool _updateLosState = true;
        private bool _blockReset;
        private bool _tick60;
        private bool _isServer;
        private bool _isDedicated;
        private bool _wasLosState;
        private bool _disableLos;
        private bool _bInit;

        public enum EmitterType
        {
            Station,
            Ship,
            StaticShip,//ship shield but can use on stations
        }

        internal Definition Definition { get; set; }
        internal EmitterState EmiState { get; set; }

        internal IMyUpgradeModule Emitter { get; set; }
        internal EmitterType EmitterMode { get; set; }
        internal bool StaticGridAllowed { get; set; }
        internal int AnimationLoop { get; set; }
        internal int TranslationTime { get; set; }

        internal float EmissiveIntensity { get; set; }

        internal bool IsStatic { get; set; }
        internal bool TookControl { get; set; }

    }
}

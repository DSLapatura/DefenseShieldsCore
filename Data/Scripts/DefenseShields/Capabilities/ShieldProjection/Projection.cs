using System.Collections.Concurrent;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game;
using VRageMath;

namespace DefenseShields
{
    public partial class ShieldProjectionCapability : CapabilityBase
    {
        internal List<Vector3D> LosScaledCloud = new List<Vector3D>(2000);
        private readonly List<int> _vertsSighted = new List<int>();
        private readonly ConcurrentDictionary<int, bool> _blocksLos = new ConcurrentDictionary<int, bool>();
        private DS_Structure.ShieldProjectionDef _projectionDef;
        public DS_Structure.ShieldProjectionDef ShieldProjectionDef { get { return _projectionDef; } }
        private uint _tick;
        private int _count;
        private int _lCount;
        private const int _unitSpherePoints = 2000;
        private bool _firstSync;
        private bool _updateLosState = true;
        private bool _blockReset;
        private bool _isServer;
        private bool _isDedicated;
        private bool _bInit;
        private bool _addedToScene;
        private bool _eventsRegistered;
        private bool _removed;
        private int _resolvedMode = -1;

        public enum EmitterType { Station, Ship }
        internal EmitterState EmiState { get; set; }
        internal IMyUpgradeModule Emitter { get; set; }
        internal EmitterType EmitterMode { get; set; }
        internal bool TookControl { get; set; }
        internal bool IsStatic { get { return MyGrid != null && MyGrid.IsStatic; } }
        internal MyCubeSize SourceGridSize { get { return MyGrid.GridSizeEnum; } }
    }
}

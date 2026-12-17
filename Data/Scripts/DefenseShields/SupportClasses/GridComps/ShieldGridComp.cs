using System.Collections.Concurrent;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using VRage.Game.Components;
using VRageMath;

namespace DefenseShields
{
    public class ShieldGridComponent : MyEntityComponentBase
    {
        public DefenseShields DefenseShields;

        public ShieldGridComponent(DefenseShields defenseShields)
        {
            DefenseShields = defenseShields;
        }

        public override void OnAddedToContainer()
        {
            base.OnAddedToContainer();
        }

        public override void OnBeforeRemovedFromContainer()
        {
            base.OnBeforeRemovedFromContainer();
        }

        public override void OnAddedToScene()
        {
            base.OnAddedToScene();
        }

        public override void OnRemovedFromScene()
        {
            base.OnRemovedFromScene();
        }
        /*
        public override bool IsSerialized()
        {
            return true;
        }
        */
        public readonly ConcurrentDictionary<MyCubeGrid, byte> SubGrids = new ConcurrentDictionary<MyCubeGrid, byte>();
        public readonly ConcurrentDictionary<MyCubeGrid, byte> LinkedGrids = new ConcurrentDictionary<MyCubeGrid, byte>();

        public Vector3D[] PhysicsOutside { get; set; } = new Vector3D[642];

        public Vector3D[] PhysicsOutsideLow { get; set; } = new Vector3D[162];

        internal readonly List<ShieldEnhancementCapability> EnhancementSources = new List<ShieldEnhancementCapability>();
        internal readonly List<ShieldEnhancementCapability> ActiveEnhancements = new List<ShieldEnhancementCapability>();
        internal readonly List<ShieldDamageModulationCapability> ModulationSources = new List<ShieldDamageModulationCapability>();
        internal readonly List<ShieldEwarProtectionCapability> EwarSources = new List<ShieldEwarProtectionCapability>();
        internal readonly List<ShieldIntegrityProtectionCapability> IntegritySources = new List<ShieldIntegrityProtectionCapability>();
        internal ShieldEwarProtectionCapability EwarSource;
        internal ShieldIntegrityProtectionCapability IntegritySource;
        internal bool ResolvingSupport;
        public ShieldDamageModulationCapability Modulator { get; set; }

        public List<CapabilityBase> AllCapabilities { get; set; }

        internal readonly List<ShieldProjectionCapability> ProjectionSources = new List<ShieldProjectionCapability>();
        internal ShieldProjectionCapability ActiveProjection;
        internal bool ProjectionIsStatic;
        internal int ProjectionGridSize = -1;
        internal uint ProjectionRevision;
        internal uint ProjectionSelectionTick = uint.MaxValue;
        internal bool ProjectionSelectionDirty = true;
        internal bool ResolvingProjection;


        public int EmitterMode { get; set; } = -1;
        public long ActiveEmitterId { get; set; }

        /// <summary>
        /// emitter used in station mode
        /// </summary>
        public ShieldProjectionCapability StationEmitter { get; set; }

        /// <summary>
        /// emitter used in ship mode
        /// </summary>
        public ShieldProjectionCapability ShipEmitter { get; set; }



        public O2Generators ActiveO2Generator { get; set; }

        public string ModulationPassword { get; set; }

        public bool EmitterLos { get; set; }
        public bool SkipLos { get; set; }
        public bool EmittersSuspended { get; set; }

        public bool O2Updated { get; set; }

        public float DefaultO2 { get; set; }

        public bool CheckEmitters { get; set; }

        public bool GridIsMoving { get; set; }

        public bool EmitterEvent { get; set; }

        public double ShieldVolume { get; set; }

        public override string ComponentTypeDebugString
        {
            get { return "Shield"; }
        }
    }
}

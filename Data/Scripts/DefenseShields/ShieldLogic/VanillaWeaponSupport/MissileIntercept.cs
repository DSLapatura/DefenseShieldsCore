using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using Sandbox.Game.Entities;
using VRage.Game;
using VRage.Game.Components;
using VRage.Collections;
using VRage;
using VRage.Game.Entity;
using VRage.ModAPI;
using VRageMath;

using Sandbox.Common.ObjectBuilders;
using VRage.ObjectBuilders;

namespace DefenseShields
{
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_InteriorTurret), false)]
    public class InteriorTurretWeapons : MissileShooter
    {

    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_LargeGatlingTurret), false)]
    public class GatlingTurretWeapons : MissileShooter
    {

    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_LargeMissileTurret), false)]
    public class MissileTurretWeapons : MissileShooter
    {

    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_SmallGatlingGun), false)]
    public class GatlingWeapons : MissileShooter
    {

    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_SmallMissileLauncher), false)]
    public class MissileWeapons : MissileShooter
    {

    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_SmallMissileLauncherReload), false)]
    public class ReloadMissileWeapons : MissileShooter
    {

    }

    public class MissileShooter : MyGameLogicComponent
    {
        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            base.Init(objectBuilder);
            Session.VanillaMissileShooter.TryAdd(Entity.EntityId, byte.MaxValue);
        }

        public override void Close()
        {
            base.Close();
            byte value;
            Session.VanillaMissileShooter.TryRemove(Entity.EntityId, out value);
        }
    }


    public static class MissileDetector
    {
        private static readonly MyConcurrentPool<List<MyLineSegmentOverlapResult<MyEntity>>> SegmentPool = new MyConcurrentPool<List<MyLineSegmentOverlapResult<MyEntity>>>(10);
        public struct ShieldCheckInfo
        {
            public long ShieldEntityId;
            public DefenseShields Shield;

            public ShieldCheckInfo(long id, DefenseShields shield)
            {
                ShieldEntityId = id;
                Shield = shield;
            }
        }

        public class MissileCurrentInfo
        {
            public MyEntity shooter;
            public Vector3D lastPosition;
            public ShieldCheckInfo currentCheckingShield = new ShieldCheckInfo(-1, null);
            public readonly HashSet<long> skippedShields = new HashSet<long>(4);
            public MissileCurrentInfo(IMyMissile missile)
            {
                shooter = MyEntities.GetEntityById(missile.LauncherId);
                lastPosition = missile.GetPosition();
            }
        }

        private static readonly Dictionary<long, MissileCurrentInfo> _missileInfo = new Dictionary<long, MissileCurrentInfo>();

        public static void BeforeStart()
        {
            MyAPIGateway.Missiles.OnMissileAdded += OnMissileAdded;
            MyAPIGateway.Missiles.OnMissileMoved += OnMissileMoved;
            MyAPIGateway.Missiles.OnMissileRemoved += OnMissileRemoved;
        }

        private static void OnMissileAdded(IMyMissile missile)
        {
            if (DefenseShields.EnableVanillaAmmoDetector && missile != null)
            {
                _missileInfo[missile.EntityId] = new MissileCurrentInfo(missile);
            }
        }

        private static void OnMissileMoved(IMyMissile missile, ref Vector3 eventVelocity)
        {
            if (!DefenseShields.EnableVanillaAmmoDetector) return;
            long missileId = missile.EntityId;
            Vector3D current = missile.GetPosition();
            Vector3D previous;
            MissileCurrentInfo currentInfo;
            if (!_missileInfo.TryGetValue(missileId, out currentInfo)) return;
            previous = currentInfo.lastPosition;

            Vector3D offset = current - previous;
            LineD futureIntersect = new LineD(current, current + offset * 2);
            currentInfo.lastPosition = current;
            var segment = SegmentPool.Get();
            MyGamePruningStructure.GetTopmostEntitiesOverlappingRay(ref futureIntersect, segment, MyEntityQueryType.Dynamic);
            if (segment == null) return;
            try
            {
                if (segment.Count == 0 && currentInfo.currentCheckingShield.ShieldEntityId != -1)
                {
                    currentInfo.currentCheckingShield = new ShieldCheckInfo(-1, null);
                    return;
                }
                foreach (var ent in segment)
                {
                    if (ent.Element == null || (ent.Element.Physics != null && !ent.Element.Physics.IsPhantom)) continue;
                    if (ent.Element.GetObjectBuilder().SubtypeId == DefenseShields.DefenseShieldSubtypeId)
                    {
                        if (currentInfo.skippedShields.Contains(ent.Element.EntityId)) continue;
                        if (currentInfo.currentCheckingShield.ShieldEntityId == ent.Element.EntityId) break;

                        ShieldGridComponent c;
                        if (Session.Instance.IdToBus.TryGetValue(ent.Element.EntityId, out c) && c?.DefenseShields != null)
                        {
                            if (currentInfo.shooter != null)
                            {
                                if (currentInfo.shooter is IMyTerminalBlock)
                                {
                                    long ownerIdentityId = (currentInfo.shooter as IMyTerminalBlock).OwnerId;
                                    
                                    MyRelationsBetweenPlayerAndBlock Relation = c.DefenseShields.Shield.GetUserRelationToOwner(ownerIdentityId);
                                    switch (Relation)
                                    {
                                        case MyRelationsBetweenPlayerAndBlock.Owner:
                                        case MyRelationsBetweenPlayerAndBlock.FactionShare:
                                        case MyRelationsBetweenPlayerAndBlock.Friends:
                                            currentInfo.skippedShields.Add(ent.Element.EntityId);
                                            continue;
                                    }
                                }
                            }
                            currentInfo.currentCheckingShield = new ShieldCheckInfo(ent.Element.EntityId, c.DefenseShields);
                        }
                    }
                }
                if (currentInfo.currentCheckingShield.Shield != null)
                {
                    DefenseShields _shield = currentInfo.currentCheckingShield.Shield;
                    Vector3D pos;

                    if (_shield.ExternalBarrierEnabled && _shield.DsState.State.Online && !_shield.DsState.State.Lowered && _shield.HitSuccess(futureIntersect, out pos))
                    {
                        var kinetic = missile.HealthPool * _shield.DsState.State.KineticDamageMult;
                        var energy = missile.ExplosionDamage * _shield.DsState.State.EnergyDamageMult;

                        if (kinetic > 1) _shield.ChargeMgr.DoDamage(kinetic, kinetic, false, pos, false, true);
                        if (energy > 1) _shield.ChargeMgr.DoDamage(energy, energy, true, pos, false, true);

                        eventVelocity = Vector3.Zero;
                        missile.ExplosionDamage = 0;
                        if (missile.HealthPool == 0)
                        {
                            missile.ShouldExplode = true;
                        }
                        else missile.HealthPool = 0;
                        
                    }
                }
            }
            catch (Exception)
            {

            }
        }

        private static void OnMissileRemoved(IMyMissile missile)
        {
            if (missile == null) return;
            if (_missileInfo.Count != 0) _missileInfo.Remove(missile.EntityId);
        }

        public static void Unload()
        {
            if (MyAPIGateway.Missiles != null)
            {
                MyAPIGateway.Missiles.OnMissileAdded -= OnMissileAdded;
                MyAPIGateway.Missiles.OnMissileMoved -= OnMissileMoved;
                MyAPIGateway.Missiles.OnMissileRemoved -= OnMissileRemoved;
            }
            _missileInfo.Clear();
            Session.VanillaMissileShooter.Clear();
        }

    }
}

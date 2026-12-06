using System;
using System.Collections.Generic;
using DefenseShields.Support;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Entity;
using System.Collections.Immutable;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRageMath;

namespace DefenseShields
{
    //allows internal reuse of some api logics
    internal static class ApiLogics
    {
        internal static float DamageShield(DefenseShields logic, Vector3D pos, bool energy, float damage, bool drawParticle)
        {
            if (energy)
                damage *= logic.DsState.State.EnergyDamageMult;
            else
                damage *= logic.DsState.State.KineticDamageMult;

            logic.ChargeMgr.DoDamage(damage, damage, energy, pos, drawParticle, true);
            return damage;
        }

        internal static void UpdateLastAttackers(DefenseShields ds, long attackerId, float damage)
        {
            var index = ds.LastIndex;
            var newAttacker = ds.LastAttackerId != attackerId && !ds.AttackerLookupCache.TryGetValue(attackerId, out index);

            if (!newAttacker) {
                ds.AttackerDamage[index] += damage;
                ds.AttackerTimes[index] = Session.Instance.Tick;
            }
            else {

                ds.LastAttackerId = attackerId;

                if (++ds.LastIndex < 10) {
                    ds.AttackerLookupCache[ds.LastAttackerId] = ds.LastIndex;
                    ds.AttackerDamage[ds.LastIndex] = damage;
                    ds.AttackerTimes[ds.LastIndex] = Session.Instance.Tick;

                }
                else {
                    ds.LastIndex = 0;
                    ds.AttackerLookupCache[ds.LastAttackerId] = ds.LastIndex;
                    ds.AttackerDamage[ds.LastIndex] = damage;
                    ds.AttackerTimes[ds.LastIndex] = Session.Instance.Tick;
                }

                if (ds.AttackerLast.Count >= 10)
                    ds.AttackerLookupCache.Remove(ds.AttackerLast.Dequeue());

                ds.AttackerLast.Enqueue(attackerId);
            }
        }

        internal static MyTuple<bool, Vector3I> GetFacesFast(MyEntity entity)
        {
            ShieldGridComponent c;
            if (entity != null  && Session.Instance.IdToBus.TryGetValue(entity.EntityId, out c) && c?.DefenseShields != null && c.DefenseShields.DsSet.Settings.SideShunting)
            {
                return new MyTuple<bool, Vector3I>(true, c.DefenseShields.ShieldRedirectState);
            }
            return new MyTuple<bool, Vector3I>();
        }

        internal static MyTuple<bool, int, int, float, float> GetFaceInfo(DefenseShields logic, Vector3D pos, bool posMustBeInside = false)
        {
            if (logic == null)
                return new MyTuple<bool, int, int, float, float>();


            if (posMustBeInside && !CustomCollision.PointInShield(pos, logic.DetectMatrixOutsideInv))
                return new MyTuple<bool, int, int, float, float>();

            var result = GetFaceInfoAndPenChance(logic, pos, posMustBeInside);
            return new MyTuple<bool, int, int, float, float>(result.Item1, result.Item2, result.Item3, result.Item4, result.Item5);
        }

        internal static float CalculatePenChance(double input, DefenseShields logic)
        {
            double a = 0.0001;
            double b = -0.02;
            double c = 1.0;

            return (float)((a * Math.Pow(input, 2)) + (b * input) + c);
        }

        internal static MyTuple<bool, int, int, float, float, float> GetFaceInfoAndPenChance(DefenseShields logic, Vector3D pos, bool posMustBeInside = false)
        {
            if (logic == null)
                return new MyTuple<bool, int, int, float, float, float>();

            if (posMustBeInside && !CustomCollision.PointInShield(pos, logic.DetectMatrixOutsideInv))
                return new MyTuple<bool, int, int, float, float, float>();

            var sides = logic.DsState.State.ShieldSides;
            var penChance = 0f;
            var penStart = logic.DsSet.Settings.AutoManage ? 40f : 20f;
            var penStartThreshold = 100f - penStart;

            bool sideOffline = false;
            double minDistance = double.MaxValue;
            int shuntedFaceHit = -1;
            for (int i = 0; i < 6; i++)
            {
                var faceDirection = logic.DetectMatrixOutside.Forward;
                switch (i)
                {
                    case 1:
                        faceDirection = -logic.DetectMatrixOutside.Forward;
                        break;
                    case 2:
                        faceDirection = logic.DetectMatrixOutside.Left;
                        break;
                    case 3:
                        faceDirection = -logic.DetectMatrixOutside.Left;
                        break;
                    case 4:
                        faceDirection = logic.DetectMatrixOutside.Up;
                        break;
                    case 5:
                        faceDirection = -logic.DetectMatrixOutside.Up;
                        break;
                }

                var faceCenter = logic.WorldEllipsoidCenter + faceDirection;
                var facePlane = new PlaneD(faceCenter, Vector3D.Normalize(faceDirection));
                var distanceToFace = Math.Abs(facePlane.DistanceToPoint(pos));
                //DsDebugDraw.DrawLine(faceCenter + faceDirection, faceCenter - faceDirection, Vector4.One, 5f);
                //Log.Line($"{distanceToFace} - {Vector3D.Distance(faceCenter, logic.WorldEllipsoidCenter)}- {logic.RealSideStates[(Session.ShieldSides)i].Side.ToString()}[{(Session.ShieldSides)i}]");
                if (distanceToFace < minDistance)
                {
                    minDistance = distanceToFace;
                    var realFace = logic.RealSideStates[(Session.ShieldSides)i];
                    var faceId = (int) realFace.Side;
                    sideOffline = !sides[faceId].Online;
                    shuntedFaceHit = realFace.Redirected ? faceId : -1;
                }
            }


            //var shuntName = shuntedFaceHit >= 0 ? ((Session.ShieldSides) shuntedFaceHit).ToString() : "None";

            //MyAPIGateway.Utilities.ShowNotification($"dmg: {shuntName} - {realFace.Side.ToString()} - {sides[(int)realFace.Side].Charge}", 1000);

            //if (((IMyCubeGrid)logic.MyGrid).ControlSystem.IsControlled)
            //    Log.Line($"Api:{faceName}");

            if (sideOffline)
                return new MyTuple<bool, int, int, float, float, float>(false, 0, 0, 1f, 0, 1f);

            var hitShuntedSide = shuntedFaceHit != -1;
            var shuntedFaces = Math.Abs(logic.ShieldRedirectState.X) + Math.Abs(logic.ShieldRedirectState.Y) + Math.Abs(logic.ShieldRedirectState.Z);
            var shuntMod = !hitShuntedSide ? 1 - (shuntedFaces * Session.ShieldShuntBonus) : logic.DsSet.Settings.AutoManage ? 1 - Session.ShieldShuntBonus : 1f;
            var preventBypassMod = MathHelper.Clamp(shuntedFaces * Session.ShieldBypassBonus, 0f, 1f);

            var reinforcedPercent = hitShuntedSide ? logic.DsState.State.ShieldPercent + (shuntedFaces * 8) : logic.DsState.State.ShieldPercent;
            var heatedEnforcedPercent = reinforcedPercent / (1 + (logic.DsState.State.Heat * 0.005));

            if (heatedEnforcedPercent < penStartThreshold)
            {
                double x = MathHelperD.Clamp(heatedEnforcedPercent + penStart, 0, 100);
                penChance = CalculatePenChance(x, logic);
            }

            if (logic.DsSet.Settings.SideShunting)
            {
                return new MyTuple<bool, int, int, float, float, float>(hitShuntedSide, shuntedFaceHit, shuntedFaces, shuntMod, preventBypassMod, penChance);
            }

            var penScaler = logic.DsState.State.ShieldPercent / (1 + (logic.DsState.State.Heat * 0.005f));
            if (penScaler < penStartThreshold)
            {
                double x = MathHelperD.Clamp(penScaler + penStart, 0, 100);
                penChance = CalculatePenChance(x, logic);
            }

            return new MyTuple<bool, int, int, float, float, float>(false, 0, 0, logic.DsSet.Settings.AutoManage ? 1 - Session.ShieldShuntBonus : 1f, 0, penChance);
        }

    }
}

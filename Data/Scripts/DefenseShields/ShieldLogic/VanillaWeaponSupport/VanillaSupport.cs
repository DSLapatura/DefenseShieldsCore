using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.ModAPI;
using VRageMath;

using DefenseShields.Support;

namespace DefenseShields
{
    public partial class DefenseShields
    {

        private InterceptDetector _detector;
        public static bool EnableVanillaAmmoDetector = true;
        Random shieldHitRandom = new Random();

        /// <summary>
        /// simple method to test a projectile will hit the shield or not. 
        /// true if hit success, false if the line is not intersecting shield, hit a shunted side, penetration caused by overheat, etc.
        /// </summary>
        public bool HitSuccess(LineD projectileLine, out Vector3D pos, bool usePenChace = true)
        {
            pos = Vector3D.Zero;
            if (!ExternalBarrierEnabled) return false;
            var inShield = CustomCollision.PointInShield(projectileLine.From, DetectMatrixOutsideInv);
            if (inShield) return false;

            var ray = new RayD(projectileLine.From, projectileLine.Direction);
            var intersectDist = CustomCollision.IntersectEllipsoid(ref DetectMatrixOutsideInv, DetectMatrixOutside, ref ray);

            if (!intersectDist.HasValue) return false;
            var ellipsoid = intersectDist ?? 0;
            if (ellipsoid > projectileLine.Length) return false;

            pos = ray.Position + (ray.Direction * ellipsoid);

            var faceInfo = ApiLogics.GetFaceInfoAndPenChance(this, pos, false);
            var bypass = faceInfo.Item1;
            var penChance = faceInfo.Item6;

            var ShieldResistMod = faceInfo.Item4;
            if (bypass)
            {
                return false;
            }
            else if (usePenChace && penChance > 0)
            {
                if ((float)shieldHitRandom.NextDouble() < penChance)
                {
                    return false;
                }
            }
            return true;
        }

        public void UpdateProjectileDetector()
        {
            if (EnableVanillaAmmoDetector)
            {
                if (_detector != null)
                {
                    //stupid keen don't know the difference between a class and a struct
                    //so you need to manually re-register hit detector at every tick to update AABB
                    /*
                        public void AddHitDetector(IMyProjectileDetector detector)
                        {
                            if (this.m_detectorsIds.ContainsKey(detector))
                            {
                                return;
                            }
                            BoundingBoxD detectorAABB = detector.DetectorAABB; <<<<<<<<<<<<<<<<<<<<<<<<< look how keen beautifully and elegantly wrote their code
                            int value = this.m_detectors.AddProxy(ref detectorAABB, detector, 0U, true);
                            this.m_detectorsIds.Add(detector, value);
                        }
                    */
                    MyAPIGateway.Projectiles.RemoveHitDetector(_detector);
                    _detector.UpdatePosition();
                    MyAPIGateway.Projectiles.AddHitDetector(_detector);
                }
                else
                {
                    _detector = new InterceptDetector(this);
                }
            }
            else if (_detector != null)
            {
                MyAPIGateway.Projectiles.RemoveHitDetector(_detector);
                _detector = null;
            }
        }

        public void UnloadProjectileDetector()
        {
            if (_detector != null && MyAPIGateway.Projectiles != null)
            {
                MyAPIGateway.Projectiles.RemoveHitDetector(_detector);
                _detector = null;
            }
        }
    }
}

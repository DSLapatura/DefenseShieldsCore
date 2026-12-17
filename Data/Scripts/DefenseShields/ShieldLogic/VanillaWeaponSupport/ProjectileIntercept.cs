using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.ModAPI;
using VRageMath;

using DefenseShields.Support;

namespace DefenseShields
{
    public sealed class InterceptDetector : IMyProjectileDetector
    {

        private readonly DefenseShields _shield;

        private BoundingBoxD _aabb;
        private IMyEntity _target;

        public InterceptDetector(DefenseShields shield)
        {
            _shield = shield;
        }

        public bool IsDetectorEnabled
        {
            get
            {
                return _shield != null && _shield.ExternalBarrierEnabled && _shield.DsState.State.Online && !_shield.DsState.State.Lowered;
            }
        }

        public IMyEntity HitEntity
        {
            get { return _target; }
        }

        public BoundingBoxD DetectorAABB
        {
            get { return _aabb; }
        }

        public void UpdatePosition()
        {
            var velocity = _shield.MyGrid?.LinearVelocity;
            if (velocity != null)
            {
                _aabb = _shield.MyGrid.GetPhysicalGroupAABB().GetInflated(1000 + velocity.Value.Length());
            } 
        }

        public bool GetDetectorIntersectionWithLine(ref LineD line, out Vector3D? hit)
        {
            hit = null;
            if (_shield == null) return false;

            Vector3D pos;
            if (_shield.HitSuccess(line, out pos))
            {
                hit = pos;
                _target = _shield.Shield;
                Session.VanillaProjectileHit = new KeyValuePair<long, Vector3D>(_shield.Shield.EntityId, pos);
                return true;
            }
            else return false;
        }

    }
}

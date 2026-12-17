using DefenseShields.Support;
using VRageMath;

using System.Collections.Concurrent;
using System.Collections.Generic;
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
    public partial class ShieldProjectionCapability
    {
        public override bool WantsAnimation { get { return ShieldComp?.ActiveProjection == this && EmiState?.State.Los == true && LinkedController?.DsState?.State.Online == true && MyCube.IsWorking; } }

        #region Block Animation
        private void BlockReset(bool clearAnimation)
        {
            if (clearAnimation) _blockReset = true;
            Animation?.BlockReset(clearAnimation);
        }

        private void UpdateAnimation()
        {
            if (Animation == null || _isDedicated) return;
            var active = ShieldComp?.ActiveProjection == this && EmiState.State.Los &&
                LinkedController?.DsState?.State.Online == true && MyCube.IsWorking;
            Animation.BlockAnimationActive = active;
            if (!active)
            {
                return;
            }
            UpdateEmissiveColor();
        }

        private void UpdateEmissiveColor()
        {
            _blockReset = false;
            var percent = LinkedController.DsState.State.ShieldPercent;
            Animation.EmissiveColor = UtilsStatic.GetShieldColorFromFloat(percent);
        }
        #endregion

    }
}

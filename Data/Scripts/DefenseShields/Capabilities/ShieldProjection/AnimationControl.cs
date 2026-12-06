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

        #region Block Animation
        private void BlockReset(bool clearAnimation)
        {
            if (!Block.IsWorking) return;
            if (clearAnimation) _blockReset = true;
            Animation.BlockReset(clearAnimation);
            if (Session.Enforced.Debug == 3) Log.Line($"EmitterAnimationReset: [EmitterType: {Definition.Name} - Compact({string.IsNullOrWhiteSpace(Animation?.AnimationDef?.AnimSubpartName)})] - Tick:{_tick.ToString()} - EmitterId [{Emitter.EntityId}]");
        }

        private void UpdateEmissiveColor()
        {
            _blockReset = false;
            var percent = ShieldComp.DefenseShields.DsState.State.ShieldPercent;
            Animation.EmissiveColor = UtilsStatic.GetShieldColorFromFloat(percent);
        }
        #endregion

    }
}

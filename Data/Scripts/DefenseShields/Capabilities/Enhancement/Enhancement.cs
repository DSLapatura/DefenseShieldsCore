using DefenseShields.Support;
using System;
using System.Text;
using static DefenseShields.DS_Structure;
namespace DefenseShields
{
    public sealed partial class ShieldEnhancementCapability : ShieldLinkedCapability
    {
        internal EnhancerState EnhState;
        internal DS_Structure.ShieldEffectDef[] Definitions { get { return _def.Effects; } }
        protected override bool ValidDefinition { get { return Definitions != null && Definitions.Length > 0; } }
        protected override bool Selected { get { return ShieldComp != null && ShieldComp.ActiveEnhancements.Contains(this); } }
        private bool _sent;

        protected override void AppendDetails(StringBuilder text)
        {
            var effects = LinkedController?.Effects;

            text.AppendLine("Multipliers:");
            foreach (var item in effects.Multipliers)
			{
                if (Enum.IsDefined(typeof(ModifierParameter), item.Key))
                {
                    text.AppendLine($"{(ModifierParameter)item.Key}:{item.Value}");
                }
            }
            
        }

        public override void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            base.Init(definition);
            EnhState = new EnhancerState(Block);
        }

        protected override void RegisterSource(ShieldGridComponent comp) { if (!comp.EnhancementSources.Contains(this)) comp.EnhancementSources.Add(this); }
        protected override void UnregisterSource(ShieldGridComponent comp) { comp.EnhancementSources.Remove(this); comp.ActiveEnhancements.Remove(this); }

        protected override void Synchronize(bool force)
        {
            if (!IsServer) return;
            var online = Available && Selected;
            var backup = Available && !Selected;
            if (force || !_sent || EnhState.State.Online != online || EnhState.State.Backup != backup)
            {
                _sent = true;
                EnhState.State.Online = online;
                EnhState.State.Backup = backup;
                EnhState.SaveState(true);
                EnhState.NetworkUpdate();
                Block.RefreshCustomInfo();
            }
        }

        internal void UpdateState(EnhancerStateValues state) { if (!IsServer && state != null && state.MId > EnhState.State.MId) EnhState.State = state; }
        public override bool IsSerialized() { if (IsServer) EnhState.SaveState(true); return false; }
    }
}

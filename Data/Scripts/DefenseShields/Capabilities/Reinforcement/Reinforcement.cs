using System;
using static DefenseShields.DS_Structure;

namespace DefenseShields
{
    public sealed class ShieldIntegrityProtectionCapability : ShieldLinkedCapability
    {
        internal ShieldIntegrityProtectionDef Definition { get { return _def.IntegrityProtection; } }
        protected override bool ValidDefinition { get { return Definition?.Enabled != null; } }
        protected override string CapabilityName { get { return "Reinforcement"; } }
        internal bool IsSelected { get { return Selected; } }
        public override bool WantsAnimation { get { return base.WantsAnimation && blockComp.SupportSettings.IntegrityEnabled; } }
        protected override bool Selected { get { return ShieldComp?.IntegritySource == this; } }
        protected override void RegisterSource(ShieldGridComponent comp) { if (!comp.IntegritySources.Contains(this)) comp.IntegritySources.Add(this); }
        protected override void UnregisterSource(ShieldGridComponent comp) { comp.IntegritySources.Remove(this); if (comp.IntegritySource == this) comp.IntegritySource = null; }
        protected override void CreateControls() { ProtectionUi.CreateUi(Block); }
        protected override void Synchronize(bool force) { }

        internal static bool ProtectsDeformation(bool deformation, bool voxelAttacker, bool gridAttacker, bool weaponDamage, bool unknownAttacker, bool previousCollision)
        { return deformation && !weaponDamage && (voxelAttacker || gridAttacker || unknownAttacker && previousCollision); }

        internal static float SideCharge(float totalCharge, float chargeBase, int sides)
        { return sides <= 0 ? 0 : Math.Max(0, Math.Min(totalCharge, chargeBase)) / sides; }
    }
}

using static DefenseShields.DS_Structure;

namespace DefenseShields
{
    public sealed class ShieldEwarProtectionCapability : ShieldLinkedCapability
    {
        internal ShieldEwarProtectionDef Definition { get { return _def.EwarProtection; } }
        protected override bool ValidDefinition { get { return Definition?.Enabled != null; } }
        protected override string CapabilityName { get { return "EMP protection"; } }
        internal bool IsSelected { get { return Selected; } }
        public override bool WantsAnimation { get { return base.WantsAnimation && blockComp.SupportSettings.EwarEnabled; } }
        protected override bool Selected { get { return ShieldComp?.EwarSource == this; } }
        protected override void RegisterSource(ShieldGridComponent comp) 
        { 
            if (!comp.EwarSources.Contains(this)) comp.EwarSources.Add(this); 
        }
        protected override void UnregisterSource(ShieldGridComponent comp) 
        { 
            comp.EwarSources.Remove(this); 
            if (comp.EwarSource == this) comp.EwarSource = null; 
        }
        protected override void CreateControls() 
        { 
            ProtectionUi.CreateUi(Block); 
        }
        protected override void Synchronize(bool force) 
        { 

        }
    }
}

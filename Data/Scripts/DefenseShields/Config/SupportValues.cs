using ProtoBuf;

namespace DefenseShields
{
    [ProtoContract]
    public sealed class SupportSettingsValues
    {
        [ProtoMember(1)] public bool EwarEnabled;
        [ProtoMember(2)] public bool IntegrityEnabled;
        [ProtoMember(3)] public uint MId;
    }

    [ProtoContract]
    public sealed class SupportStateValues
    {
        [ProtoMember(1)] public bool EwarAvailable;
        [ProtoMember(2)] public bool EwarSelected;
        [ProtoMember(3)] public bool IntegrityAvailable;
        [ProtoMember(4)] public bool IntegritySelected;
        [ProtoMember(5)] public bool AuthenticationAvailable;
        [ProtoMember(6)] public bool AuthenticationSelected;
        [ProtoMember(7)] public uint MId;
        internal bool Same(SupportStateValues other)
        {
            return other != null && EwarAvailable == other.EwarAvailable && EwarSelected == other.EwarSelected &&
                IntegrityAvailable == other.IntegrityAvailable && IntegritySelected == other.IntegritySelected &&
                AuthenticationAvailable == other.AuthenticationAvailable && AuthenticationSelected == other.AuthenticationSelected;
        }
    }

    internal static class SupportSettingsPolicy
    {
        internal static SupportSettingsValues Normalize(DS_Structure.ShieldSupportBlockDefinition def, SupportSettingsValues settings)
        {
            return new SupportSettingsValues {
                EwarEnabled = def.EwarProtection?.Enabled != null && (def.EwarProtection.Enabled.PlayerCanChange ? settings.EwarEnabled : def.EwarProtection.Enabled.DefaultValue),
                IntegrityEnabled = def.IntegrityProtection?.Enabled != null && (def.IntegrityProtection.Enabled.PlayerCanChange ? settings.IntegrityEnabled : def.IntegrityProtection.Enabled.DefaultValue),
                MId = settings.MId };
        }
    }
}

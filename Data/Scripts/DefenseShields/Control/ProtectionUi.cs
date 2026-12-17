using Sandbox.ModAPI;

namespace DefenseShields
{
    internal static class ProtectionUi
    {
        private static ShieldSupportBlock Host(IMyTerminalBlock block) { return block?.GameLogic?.GetAs<ShieldSupportBlock>(); }
        internal static bool ShowEwar(IMyTerminalBlock block) { return Host(block)?.GetCapability<ShieldEwarProtectionCapability>() != null; }
        internal static bool ShowIntegrity(IMyTerminalBlock block) { return Host(block)?.GetCapability<ShieldIntegrityProtectionCapability>() != null; }
        internal static bool CanChangeEwar(IMyTerminalBlock block) { return Host(block)?.GetCapability<ShieldEwarProtectionCapability>()?.Definition.Enabled.PlayerCanChange == true; }
        internal static bool CanChangeIntegrity(IMyTerminalBlock block) { return Host(block)?.GetCapability<ShieldIntegrityProtectionCapability>()?.Definition.Enabled.PlayerCanChange == true; }
        internal static bool GetEwar(IMyTerminalBlock block) { return Host(block)?.SupportSettings.EwarEnabled ?? false; }
        internal static bool GetIntegrity(IMyTerminalBlock block) { return Host(block)?.SupportSettings.IntegrityEnabled ?? false; }
        internal static void SetEwar(IMyTerminalBlock block, bool value)
        {
            var host = Host(block);
            if (!CanChangeEwar(block)) return;
            host.CommitSupportSettings(new SupportSettingsValues { EwarEnabled = value, IntegrityEnabled = host.SupportSettings.IntegrityEnabled, MId = host.SupportSettings.MId });
        }
        internal static void SetIntegrity(IMyTerminalBlock block, bool value)
        {
            var host = Host(block);
            if (!CanChangeIntegrity(block)) return;
            host.CommitSupportSettings(new SupportSettingsValues { EwarEnabled = host.SupportSettings.EwarEnabled, IntegrityEnabled = value, MId = host.SupportSettings.MId });
        }
        internal static void CreateUi(IMyTerminalBlock block) { Session.Instance.CreateProtectionUi(block); }
    }
}

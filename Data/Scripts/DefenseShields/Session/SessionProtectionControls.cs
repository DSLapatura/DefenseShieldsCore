using Sandbox.ModAPI;
using DefenseShields.Control;
using DefenseShields.Support;

namespace DefenseShields
{
    public partial class Session
    {
        private bool _protectionControlsCreated;
        internal void CreateProtectionUi(IMyTerminalBlock block)
        {
            if (_protectionControlsCreated) return;
            var upgrade = block as IMyUpgradeModule;
            ModEmp = TerminalHelpers.AddCheckbox(upgrade, "DS-M_ModulateEmpProt", Localization.GetText("TerminalModEmpTitle"),
                Localization.GetText("TerminalEwarProtectionTooltip"), ProtectionUi.GetEwar, ProtectionUi.SetEwar, ProtectionUi.CanChangeEwar, ProtectionUi.ShowEwar);
            ModReInforce = TerminalHelpers.AddCheckbox(upgrade, "DS-M_ModulateReInforceProt", Localization.GetText("TerminalModReInforceTitle"),
                Localization.GetText("TerminalIntegrityProtectionTooltip"), ProtectionUi.GetIntegrity, ProtectionUi.SetIntegrity, ProtectionUi.CanChangeIntegrity, ProtectionUi.ShowIntegrity);
            CreateAction<IMyUpgradeModule>(ModEmp);
            CreateAction<IMyUpgradeModule>(ModReInforce);
            _protectionControlsCreated = true;
        }
    }
}

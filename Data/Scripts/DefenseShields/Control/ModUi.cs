using System;
using System.Globalization;
using System.Text;
using Sandbox.ModAPI;

namespace DefenseShields
{
    internal static class ModUi
    {
        internal static ShieldDamageModulationCapability Get(IMyTerminalBlock block)
        {
            var cap = block?.GameLogic?.GetAs<ShieldSupportBlock>()?.GetCapability<ShieldDamageModulationCapability>();
            return cap != null ? cap : null;
        }

        internal static void CreateUi(IMyTerminalBlock block)
        {
            Session.Instance.CreateModulatorUi(block);
            Session.Instance.ModDamage.Enabled = GetDamageVis;
            Session.Instance.ModDamage.Visible = ShowControl;
            Session.Instance.AggregateModulation.Enabled = b => GetAggregateModulationVis(b) && Get(b).Definition.Aggregate.PlayerCanChange;
            Session.Instance.AggregateModulation.Visible = ShowControl;
            Session.Instance.ModVoxels.Enabled = b => Get(b)?.Definition.IgnoreVoxels.PlayerCanChange == true;
            Session.Instance.ModVoxels.Visible = ShowVoxels;
            Session.Instance.ModGrids.Enabled = b => Get(b)?.Definition.AllowGrids.PlayerCanChange == true;
            Session.Instance.ModGrids.Visible = ShowControl;
            Session.Instance.ModAllies.Enabled = b => Get(b)?.Definition.AllowAllies.PlayerCanChange == true;
            Session.Instance.ModAllies.Visible = ShowControl;
            Session.Instance.ModSep1.Visible = ShowControl;
            Session.Instance.ModSep2.Visible = ShowControl;
        }

        internal static bool ShowControl(IMyTerminalBlock block) { return Get(block) != null; }
        internal static float MinimumBias(IMyTerminalBlock block) { return Get(block)?.Definition.Bias.Min ?? -200; }
        internal static float MaximumBias(IMyTerminalBlock block) { return Get(block)?.Definition.Bias.Max ?? 200; }
        internal static float Step(IMyTerminalBlock block) { return Get(block)?.Definition.Bias.Step ?? 20; }
        internal static float GetDamage(IMyTerminalBlock block)
        {
            var cap = Get(block);
            return cap?.LinkedController?.DsSet.Settings.AutoManage == true ? 0 : cap?.ModSet.Settings.ModulateDamage ?? 0;
        }
        internal static bool GetAggregateModulationVis(IMyTerminalBlock block)
        {
            var cap = Get(block);
            return cap != null && cap.LinkedController?.DsSet.Settings.AutoManage != true;
        }
        internal static bool GetDamageVis(IMyTerminalBlock block) { return GetAggregateModulationVis(block) && Get(block).Definition.Bias.PlayerCanChange; }

        private static void Change(IMyTerminalBlock block, Action<ModulatorSettingsValues> change)
        {
            var cap = Get(block);
            if (cap == null) return;
            var settings = ModulationPolicy.Normalize(cap.Definition, cap.ModSet.Settings);
            change(settings);
            cap.CommitSettings(settings);
            block.RefreshCustomInfo();
        }
        internal static void SetDamage(IMyTerminalBlock block, float value)
        {
            if (!GetDamageVis(block) || float.IsNaN(value) || float.IsInfinity(value)) return;
            Change(block, s => s.ModulateDamage = ModulationPolicy.NormalizeBias(Get(block).Definition.Bias, value));
        }
        internal static void ModWriter(IMyTerminalBlock block, StringBuilder text)
        {
            var cap = Get(block);
            if (cap == null) return;
            float kinetic, energy;
            ModulationPolicy.Compute(cap.Definition, cap.ModSet.Settings.ModulateDamage, false,
                cap.LinkedController?.DsSet.Settings.AutoManage == true, 0, out kinetic, out energy);
            text.Append("K ").Append(kinetic.ToString("0.###", CultureInfo.InvariantCulture)).Append("x / E ")
                .Append(energy.ToString("0.###", CultureInfo.InvariantCulture)).Append("x");
        }

        internal static bool ShowVoxels(IMyTerminalBlock block) { return Get(block)?.LinkedController?.GridIsMobile == true; }
        internal static bool GetVoxels(IMyTerminalBlock block) { return Get(block)?.ModSet.Settings.ModulateVoxels ?? true; }
        internal static bool GetGrids(IMyTerminalBlock block) { return Get(block)?.ModSet.Settings.ModulateGrids ?? false; }
        internal static bool GetAllies(IMyTerminalBlock block) { return Get(block)?.ModSet.Settings.AllowAllies ?? false; }
        internal static bool GetAggregateModulation(IMyTerminalBlock block) { return Get(block)?.ModSet.Settings.AggregateModulation ?? false; }
        internal static void SetVoxels(IMyTerminalBlock block, bool value) { if (Get(block)?.Definition.IgnoreVoxels.PlayerCanChange == true) Change(block, s => s.ModulateVoxels = value); }
        internal static void SetGrids(IMyTerminalBlock block, bool value) { if (Get(block)?.Definition.AllowGrids.PlayerCanChange == true) Change(block, s => s.ModulateGrids = value); }
        internal static void SetAllies(IMyTerminalBlock block, bool value) { if (Get(block)?.Definition.AllowAllies.PlayerCanChange == true) Change(block, s => s.AllowAllies = value); }
        internal static void SetAggregateModulation(IMyTerminalBlock block, bool value)
        {
            if (GetAggregateModulationVis(block) && Get(block).Definition.Aggregate.PlayerCanChange) Change(block, s => s.AggregateModulation = value);
        }

        internal static bool ShowEMP(IMyTerminalBlock block) { return ProtectionUi.ShowEwar(block); }
        internal static bool GetEmpProt(IMyTerminalBlock block) { return ProtectionUi.GetEwar(block); }
        internal static void SetEmpProt(IMyTerminalBlock block, bool value) { ProtectionUi.SetEwar(block, value); }
        internal static bool ShowReInforce(IMyTerminalBlock block) { return ProtectionUi.ShowIntegrity(block); }
        internal static bool GetReInforceProt(IMyTerminalBlock block) { return ProtectionUi.GetIntegrity(block); }
        internal static void SetReInforceProt(IMyTerminalBlock block, bool value) { ProtectionUi.SetIntegrity(block, value); }
    }
}

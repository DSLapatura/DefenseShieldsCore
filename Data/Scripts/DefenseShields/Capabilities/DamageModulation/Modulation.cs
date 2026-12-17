using System;
using DefenseShields.Support;
using Sandbox.ModAPI;
using static DefenseShields.DS_Structure;

namespace DefenseShields
{
    public sealed class ShieldDamageModulationCapability : ShieldLinkedCapability
    {
        internal ModulatorSettings ModSet;
        internal ModulatorState ModState;
        internal IMyUpgradeModule Modulator { get { return Block; } }
        internal DS_Structure.ShieldModulationDef Definition { get { return _def.Modulation; } }
        protected override bool ValidDefinition { get { return Definition != null && Definition.Aggregate != null; } }
        protected override bool Selected { get { return ShieldComp?.Modulator == this; } }
        private bool _sent;

        public override void Init(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            base.Init(definition);
            ModSet = new ModulatorSettings(Block);
            ModState = new ModulatorState(Block);
            var loaded = false;
            try
            {
                string value;
                if (Block.Storage != null && Block.Storage.TryGetValue(Session.Instance.ModulatorSettingsGuid, out value) && !string.IsNullOrEmpty(value)) loaded = ModSet.LoadSettings();
            }
            catch (Exception e) { Log.Line("Modulation state load: " + e); }
            if (ValidDefinition) ModSet.Settings = loaded ? Normalize(Definition, ModSet.Settings) : Defaults(Definition);
        }

        protected override void RegisterSource(ShieldGridComponent comp) { if (!comp.ModulationSources.Contains(this)) comp.ModulationSources.Add(this); }
        protected override void UnregisterSource(ShieldGridComponent comp) { comp.ModulationSources.Remove(this); if (comp.Modulator == this) comp.Modulator = null; }
        protected override void CreateControls() { ModUi.CreateUi(Block); }

        protected override void Synchronize(bool force)
        {
            if (!IsServer || !ValidDefinition) return;
            float kinetic, energy;
            Compute(Definition, ModSet.Settings.ModulateDamage, false, false, 0, out kinetic, out energy);
            var sign = ModSet.Settings.ModulateDamage < 0 ? -1 : 1;
            kinetic *= sign;
            energy *= sign;
            var state = ModState.State;
            if (force || !_sent || state.Online != (Available && Selected) || state.Link != Linked || state.Backup != (Available && !Selected) || state.ModulateEnergy != energy || state.ModulateKinetic != kinetic)
            {
                _sent = true;
                state.Online = Available && Selected;
                state.Link = Linked;
                state.Backup = Available && !Selected;
                state.ModulateEnergy = energy;
                state.ModulateKinetic = kinetic;
                ModState.SaveState(true);
                ModState.NetworkUpdate();
                ModSet.SaveSettings(true);
                ModSet.NetworkUpdate();
                Block.RefreshCustomInfo();
            }
        }

        internal void UpdateSettings(ModulatorSettingsValues settings, ulong sender = 0)
        {
            if (settings == null || !ValidDefinition) return;
            if (IsServer && sender != 0)
            {
                var identity = MyAPIGateway.Players.TryGetIdentityId(sender);
                if (identity == 0 || !Block.HasPlayerAccess(identity)) return;
            }
            if (!IsServer && settings.MId < ModSet.Settings.MId) return;
            if (IsServer && LinkedController?.DsSet.Settings.AutoManage == true)
            {
                settings.ModulateDamage = ModSet.Settings.ModulateDamage;
                settings.AggregateModulation = ModSet.Settings.AggregateModulation;
            }
            var version = IsServer ? ModSet.Settings.MId : settings.MId;
            ModSet.Settings = Normalize(Definition, settings);
            ModSet.Settings.MId = version;
            if (IsServer)
            {
                ModSet.SaveSettings(true);
                ModSet.NetworkUpdate();
                _sent = false;
                LinkedController?.RefreshSupportCapabilities();
            }
        }

        internal void CommitSettings(ModulatorSettingsValues settings)
        {
            if (!Block.HasLocalPlayerAccess()) return;
            if (IsServer) UpdateSettings(settings);
            else
            {
                ModSet.Settings = Normalize(Definition, settings);
                ModSet.NetworkUpdate();
            }
        }

        internal void UpdateState(ModulatorStateValues state) { if (!IsServer && state != null && state.MId > ModState.State.MId) ModState.State = state; }
        public override bool IsSerialized() { if (IsServer) { ModState.SaveState(true); ModSet.SaveSettings(true); } return false; }


        internal static int NormalizeBias(ShieldModulationBiasDef def, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || !def.PlayerCanChange) value = def.DefaultValue;
            var bounded = Math.Max(def.Min, Math.Min(def.Max, (double)value));
            return (int)Math.Max(def.Min, Math.Min(def.Max, Math.Round(bounded / def.Step) * def.Step));
        }

        internal static ModulatorSettingsValues Normalize(ShieldModulationDef def, ModulatorSettingsValues settings)
        {
            return new ModulatorSettingsValues
            {
                ModulateDamage = NormalizeBias(def.Bias, settings.ModulateDamage),
                AggregateModulation = def.Aggregate.PlayerCanChange ? settings.AggregateModulation : def.Aggregate.DefaultValue,
                ModulateVoxels = def.IgnoreVoxels.PlayerCanChange ? settings.ModulateVoxels : def.IgnoreVoxels.DefaultValue,
                ModulateGrids = def.AllowGrids.PlayerCanChange ? settings.ModulateGrids : def.AllowGrids.DefaultValue,
                AllowAllies = def.AllowAllies.PlayerCanChange ? settings.AllowAllies : def.AllowAllies.DefaultValue,
                // Kept as dormant legacy data; these fields never enable functionality in this version.
                EmpEnabled = settings.EmpEnabled,
                ReInforceEnabled = settings.ReInforceEnabled,
                MId = settings.MId
            };
        }

        internal static ModulatorSettingsValues Defaults(ShieldModulationDef def)
        {
            return Normalize(def, new ModulatorSettingsValues
            {
                ModulateDamage = def.Bias.DefaultValue,
                AggregateModulation = def.Aggregate.DefaultValue,
                ModulateVoxels = def.IgnoreVoxels.DefaultValue,
                ModulateGrids = def.AllowGrids.DefaultValue,
                AllowAllies = def.AllowAllies.DefaultValue
            });
        }

        internal static void Compute(ShieldModulationDef def, int bias, bool aggregate, bool autoManage, float damageRatio, out float kinetic, out float energy)
        {
            kinetic = energy = 1;
            if (autoManage) return;
            bias = NormalizeBias(def.Bias, bias);
            var penalty = 1 + Math.Abs((double)bias) / def.Bias.Scale;
            var resistance = 1 / penalty;
            kinetic = (float)(bias >= 0 ? resistance : penalty);
            energy = (float)(bias >= 0 ? penalty : resistance);
            if (!aggregate || bias == 0 || float.IsNaN(damageRatio) || float.IsInfinity(damageRatio)) return;
            var maxBias = Math.Max(Math.Abs((double)def.Bias.Min), Math.Abs((double)def.Bias.Max));
            var distance = Math.Abs(-bias / maxBias - damageRatio);
            if (distance > def.Aggregate.MatchDistance) return;
            var weakened = Math.Max(1, penalty - (penalty - 1) * Math.Exp(-def.Aggregate.DecayRate * distance));
            if (bias > 0) energy = (float)weakened;
            else kinetic = (float)weakened;
        }
    }
}

using System;
using System.Collections.Generic;
using DefenseShields.Support;
using static DefenseShields.DS_Structure;
namespace DefenseShields
{
    public partial class DefenseShields
    {
        private long _statsSource;
        private int _statsWindow = 1800;
        private bool _statsAggregate;
        private bool _modulationSyncPending;
        internal bool ExternalBarrierEnabled { get { return !DsState.State.ReInforce || DsState.State.IntegrityExternalBarrier; } }

        private T SelectProtection<T>(IEnumerable<T> sources, Func<T, bool> eligible, Func<T, int> priority) where T : ShieldLinkedCapability
        {
            T selected = null;
            foreach (var source in new List<T>(sources))
            {
                if (!source.RefreshAvailability() || source.LinkedController != this || !eligible(source)) continue;
                if (selected == null || CapabilityBase.TakesPrecedence(priority(source), source.Block.EntityId, priority(selected), selected.Block.EntityId)) selected = source;
            }
            return selected;
        }

        internal void RefreshSupportCapabilities()
        {
            var comp = ShieldComp;
            if (comp == null || DsState == null || DsSet == null || comp.ResolvingSupport) return;
            comp.ResolvingSupport = true;
            try
            {
                var state = DsState.State;
                if (!Session.Instance.IsServer)
                {
                    comp.Modulator = null; comp.EwarSource = null; comp.IntegritySource = null;
                    foreach (var cap in comp.ModulationSources) if (cap.Block.EntityId == state.ModulationSourceId) comp.Modulator = cap;
                    foreach (var cap in comp.EwarSources) if (cap.Block.EntityId == state.EwarSourceId) comp.EwarSource = cap;
                    foreach (var cap in comp.IntegritySources) if (cap.Block.EntityId == state.IntegritySourceId) comp.IntegritySource = cap;
                    comp.ActiveEnhancements.Clear();
                    foreach (var cap in comp.EnhancementSources)
                        if (cap.Block.IsFunctional && cap.Block.IsWorking && cap.EnhState.State.Online) comp.ActiveEnhancements.Add(cap);
                    EwarProtection = state.EwarProtection;
                    RefreshIntegrityProtection(Session.Instance.Tick);
                    return;
                }


                var station = comp.EmitterMode == 0;
                if ((DsSet.Settings.FortifyShield && !Effects.GetModifiedBoolean(DS_Structure.SwitchParameter.AllowFortify, _def.Configurations.AllowFortify)) || (DsSet.Settings.FortifyShield && MyGrid?.Physics != null &&
                    MyGrid.Physics.LinearVelocity.LengthSquared() > _def.Configurations.FortifySpeedLimit * _def.Configurations.FortifySpeedLimit))
                {
                    DsSet.Settings.FortifyShield = false;
                    SettingsUpdated = SettingsChangeRequest = true;
                }

                bool fortify = _def.Configurations.AllowFortify ? DsSet.Settings.FortifyShield : false;

                var result = new ResolvedShieldEffects();
                var effects = new List<ShieldEffectInput>();
                foreach (var cap in comp.EnhancementSources)
                {
                    if (cap.RefreshAvailability() && cap.LinkedController == this)
                    {
                        ShieldEffectResolver.AddEffectsToList(effects, cap.Block.EntityId, 
                            cap.Definitions, station, cap.MyGrid.IsStatic, fortify);
                    }
                }


                var enhanced = comp.EnhancementSources.Count > 0;

                var ewar = SelectProtection(comp.EwarSources, 
                    cap => (!cap.Definition.RequireEnhancement || enhanced)
                    && ShieldEffectResolver.Matches(cap.Definition.ProjectionMode, station), cap => cap.Definition.ApplyPriority);
                var integrity = SelectProtection(comp.IntegritySources, 
                    cap => (!cap.Definition.RequireEnhancement || enhanced) 
                    && ShieldEffectResolver.Matches(cap.Definition.ProjectionMode, station), cap => cap.Definition.ApplyPriority);

                comp.EwarSource = ewar; comp.IntegritySource = integrity;
                var ewarEnabled = ewar != null && ewar.blockComp.SupportSettings.EwarEnabled;
                var integrityEnabled = integrity != null && integrity.blockComp.SupportSettings.IntegrityEnabled;

                if (ewarEnabled) ShieldEffectResolver.AddEffectsToList(effects, ewar.Block.EntityId,
                    ewar.Definition.EffectsWhileEffective, station, ewar.MyGrid.IsStatic, fortify);

                if (integrityEnabled) ShieldEffectResolver.AddEffectsToList(effects, integrity.Block.EntityId,
                    integrity.Definition.EffectsWhileEffective, station, integrity.MyGrid.IsStatic, fortify);


                var next = ShieldEffectResolver.Resolve(effects, result, this);
                var previous = Effects;



                if (!next.SameValues(previous))
                {
                    if (!next.SameGeometry(previous))
                    {
                        FitChanged = true;
                        _shapeEvent = true;
                        _updateMobileShape = true;
                        UpdateDimensions = true;
                    }

                    if (previous.GetModifiedValue(ModifierParameter.HpsEfficiency, 1, true, false, true) != next.GetModifiedValue(ModifierParameter.HpsEfficiency, 1, true, false, true))
                    {
                        _clampProjectionCharge = true;
                    }
                    if (_clampProjectionCharge && previous.GetModifiedValue(ModifierParameter.HpsEfficiency, 0, false, true, true) != next.GetModifiedValue(ModifierParameter.HpsEfficiency, 0, false, true, true))
                    {
                        _clampProjectionCharge = true;
                    }

                    if (previous.GetModifiedValue(ModifierParameter.HpsEfficiencyAtMaxHeat, 1, true, false, true) != next.GetModifiedValue(ModifierParameter.HpsEfficiency, 1, true, false, true))
                    {
                        _clampProjectionCharge = true;
                    }
                    if (_clampProjectionCharge && previous.GetModifiedValue(ModifierParameter.HpsEfficiencyAtMaxHeat, 0, false, true, true) != next.GetModifiedValue(ModifierParameter.HpsEfficiency, 0, false, true, true))
                    {
                        _clampProjectionCharge = true;
                    }

                    RebaseEffectHeatClock(previous, next);
                    state.Effects = next;
                    StateChangeRequest = true;
                }
                comp.ActiveEnhancements.Clear();
                foreach (var cap in comp.EnhancementSources)
                    if (cap.Block.IsFunctional && cap.Block.IsWorking && cap.EnhState.State.Online) comp.ActiveEnhancements.Add(cap);
                state.Enhancer = comp.ActiveEnhancements.Count > 0;

                if (state.EwarSourceId != (ewar?.Block.EntityId ?? 0) || state.EwarProtection != ewarEnabled ||
                    state.IntegritySourceId != (integrity?.Block.EntityId ?? 0) || state.ReInforce != integrityEnabled ||
                    state.IntegrityExternalBarrier != (integrity?.Definition.ExternalBarrierEnabled ?? false) ||
                    state.IntegrityDamageMultiplier != (integrity?.Definition.DamageToShieldMultiplier ?? 1) ||
                    state.IntegrityCutVoxels != (integrity?.Definition.CutVoxelsOnContact ?? false)) StateChangeRequest = true;
                var wasReinforced = state.ReInforce;
                state.EwarSourceId = ewar?.Block.EntityId ?? 0; state.EwarProtection = EwarProtection = ewarEnabled;
                state.IntegritySourceId = integrity?.Block.EntityId ?? 0; state.ReInforce = integrityEnabled;
                state.IntegrityExternalBarrier = integrity?.Definition.ExternalBarrierEnabled ?? false;
                state.IntegrityDamageMultiplier = integrity?.Definition.DamageToShieldMultiplier ?? 1;
                state.IntegrityCutVoxels = integrity?.Definition.CutVoxelsOnContact ?? false;
                state.IntegrityPriority = integrity?.Definition.ApplyPriority ?? 0;
                if (wasReinforced != integrityEnabled)
                {
                    if (wasReinforced) ChargeMgr.SynchronizeSidesFromCharge();
                    if (_allInited) CleanWebEnts(true);
                }
                RefreshIntegrityProtection(Session.Instance.Tick);

                ShieldDamageModulationCapability modulator = null;
                foreach (var cap in comp.ModulationSources.ToArray())
                {
                    if (!cap.RefreshAvailability() || cap.LinkedController != this) continue;
                    if (modulator == null || CapabilityBase.TakesPrecedence(cap.Definition.ApplyPriority, cap.Block.EntityId,
                        modulator.Definition.ApplyPriority, modulator.Block.EntityId)) modulator = cap;
                }
                comp.Modulator = modulator;
                var sourceId = modulator?.Block.EntityId ?? 0;
                var window = modulator?.Definition.Aggregate.WindowSamples ?? 1800;
                var aggregate = modulator?.ModSet.Settings.AggregateModulation ?? false;
                if (_statsSource != sourceId || _statsWindow != window || _statsAggregate != aggregate)
                {
                    _statsSource = sourceId; _statsWindow = window; _statsAggregate = aggregate;
                    ChargeMgr.NormalAverage = new RunningAverageCalculator(window); ChargeMgr.AverageNormDamage = 0;
                }
                AggregateModulation = aggregate;
                float kinetic = 1, energy = 1;
                if (modulator != null)
                {
                    ShieldDamageModulationCapability.Compute(
                        modulator.Definition, 
                        modulator.ModSet.Settings.ModulateDamage, 
                        aggregate, 
                        DsSet.Settings.AutoManage, 
                        ChargeMgr.AverageNormDamage, 
                        out kinetic, 
                        out energy);
                }
                
                kinetic = next.GetModifiedValue(ModifierParameter.KineticDamageModifier, kinetic, true, false, true);
                energy = next.GetModifiedValue(ModifierParameter.EnergyDamageModifier, energy, true, false, true);
                var ignoreVoxels = modulator?.ModSet.Settings.ModulateVoxels ?? true;
                var allowGrids = modulator?.ModSet.Settings.ModulateGrids ?? false;
                var allowAllies = modulator?.ModSet.Settings.AllowAllies ?? false;
                var passageChanged = state.IgnoreVoxels != ignoreVoxels || state.AllowGrids != allowGrids || state.AllowAlliedPlayers != allowAllies;
                _modulationSyncPending |= state.KineticDamageMult != kinetic || state.EnergyDamageMult != energy;
                if (state.ModulationSourceId != sourceId || passageChanged || _modulationSyncPending && _tick - LastModulateChangeTick >= 20)
                {
                    StateChangeRequest = true; LastModulateChangeTick = _tick; _modulationSyncPending = false;
                }
                state.ModulationSourceId = sourceId; 
                state.KineticDamageMult = kinetic; 
                state.EnergyDamageMult = energy;
                state.IgnoreVoxels = ignoreVoxels; 
                state.AllowGrids = allowGrids; 
                state.AllowAlliedPlayers = allowAllies;
                if (passageChanged && _allInited) CleanWebEnts(true);
            }
            finally { comp.ResolvingSupport = false; }
        }
    }
}

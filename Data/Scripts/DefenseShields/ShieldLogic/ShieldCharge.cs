using VRageMath;
using System;
using Sandbox.Game.Entities;
using VRage;
using VRage.Collections;
using VRage.Utils;
using static DefenseShields.DS_Structure;
namespace DefenseShields
{
    public partial class DefenseShields
    {
        private bool PowerOnline()
        {
            UpdateGridPower();

            if (!_shieldPowered) return false;

            CalculatePowerCharge();

            if (!WarmedUp) return true;

            if (_isServer && _shieldConsumptionRate.Equals(0f) && DsState.State.Charge.Equals(0.01f))
                return false;

            _power = ShieldMaxChargeRate > 0 ? _shieldConsumptionRate + _shieldMaintaintPower : 0f;

            if (_power < ShieldCurrentPower && (_power - ShieldMaxChargeRate) >= 0.0001f) 
                _sink.Update();
            else if (_count == 28 && (ShieldCurrentPower <= 0 || Math.Abs(_power - ShieldCurrentPower) >= 0.0001f)) 
                _sink.Update();

            if (ChargeMgr.Absorb > 0) {

                _damageReadOut += ChargeMgr.Absorb;
                ChargeMgr.NormalAverage.UpdateAverage(ChargeMgr.EnergyDamage, ChargeMgr.KineticDamage, !AggregateModulation);
                ChargeMgr.AverageNormDamage = ChargeMgr.NormalAverage.GetDifferenceRatio();
                ChargeMgr.LastDamageTick = _tick;

                EffectsCleanTick = _tick;
                ChargeMgr.SetCharge((ChargeMgr.Absorb * ShieldChargeMgr.ConvToWatts), ShieldChargeMgr.ChargeMode.Discharge);
            }
            else if (ChargeMgr.Absorb < 0) 
                ChargeMgr.SetCharge((ChargeMgr.Absorb * -1) * ShieldChargeMgr.ConvToWatts, ShieldChargeMgr.ChargeMode.Charge);

            if (_isServer && DsState.State.Charge < 0) {

                ChargeMgr.SetCharge(0, ShieldChargeMgr.ChargeMode.Zero);
                _overLoadLoop = 0;
            }

            if (_tick - ChargeMgr.LastDamageTick > 600)
                ChargeMgr.ClearDamageTypeInfo();
            
            ChargeMgr.Absorb = 0f;
            ChargeMgr.KineticDamage = 0;
            ChargeMgr.EnergyDamage = 0;
            return DsState.State.Charge > 0;
        }

        private void CalculatePowerCharge()
        {

            var heat = DsState.State.Heat;
            //var nerfScaler = DsState.State.NerfScaler <= 0 ? 1 : DsState.State.NerfScaler;
            var efficiencyAt0Heat = _hpsEfficiencyFinal;
            var efficiencyAt100Heat = _def?.Heat?.HpsEfficiencyAtMaxHeat ?? efficiencyAt0Heat;
            if (efficiencyAt100Heat < 0) efficiencyAt100Heat = efficiencyAt0Heat;

            var baseScaler = Effects.GetModifiedValue(ModifierParameter.BaseScaler, _baseScalerFinal, allowNegative: false);
            var maintenanceCost = Effects.GetModifiedValue(ModifierParameter.MaintenanceCost, _maintenanceCostFinal, allowNegative: false);
            var minHP = Effects.GetModifiedValue(ModifierParameter.MinHP, _minHPFinal, allowNegative:false);
            var maxHP = Effects.GetModifiedValue(ModifierParameter.MaxHP, _maxHPFinal, allowNegative: false);

            var shieldTypeRatio = _shieldTypeRatio / 100f; // gridsize/station scaler
            var shieldMaintainPercent = maintenanceCost / 100;
            //var modeEfficiency = DsSet.Settings.AutoManage ? _def?.Configurations?.AutoManageModeEfficiency ?? 1f : 1f;
            _shieldCapped = DsState.State.CapModifier < 1;

            efficiencyAt0Heat = Effects.GetModifiedValue(ModifierParameter.HpsEfficiency, efficiencyAt0Heat, allowNegative: false);
            efficiencyAt100Heat = Effects.GetModifiedValue(ModifierParameter.HpsEfficiencyAtMaxHeat, efficiencyAt100Heat, allowNegative: false);

            var hpsEfficiency = MathHelper.Lerp(efficiencyAt0Heat, efficiencyAt100Heat, MathHelper.Clamp(DsState.State.Heat / 100f, 0, 1));

            var bufferMaxScaler = (baseScaler / _sizeScaler);

            var grossHP = ShieldMaxPower * bufferMaxScaler;
            grossHP = MathHelper.Clamp(grossHP, minHP, maxHP);
            var reducedHP = grossHP * (1f - DsState.State.MaxHpReductionScaler);
            ShieldMaxHp = reducedHP * shieldTypeRatio;

            var bonus = 0f;
            if (DsState.State.CapModifier < 1)
            {
                var diff = 1 - DsState.State.CapModifier;
                
                bonus = diff * _def?.Configurations?.DensityCompensationFactor ?? 0;

                bonus *= _powerScalerFinal;
            }

            var maxHpScaler = DsState.State.CapModifier + Effects.GetModifiedValue(ModifierParameter.DensityCompensationFactor, bonus, allowNegative: false);
            shieldMaintainPercent = shieldMaintainPercent  * (DsState.State.ShieldPercent * ConvToDec);
            
            if (DsState.State.Lowered) 
                shieldMaintainPercent *= 0.25f;

            _shieldMaintaintPower = Effects.GetModifiedValue(ModifierParameter.MaintenanceCost, ShieldMaxPower * maxHpScaler * shieldMaintainPercent);

            ShieldChargeBase = grossHP * maxHpScaler;
            ShieldMaxCharge = ShieldMaxHp * maxHpScaler;
            ClampProjectionCharge();
            var powerForShield = PowerNeeded(hpsEfficiency);

            if (!WarmedUp) return;

            var overCharged = DsState.State.Charge > ShieldMaxCharge;
            if (overCharged && ++_overChargeCount >= 120) {
                ChargeMgr.SetCharge(ShieldMaxCharge, ShieldChargeMgr.ChargeMode.OverCharge);
                _overChargeCount = 0;
            }
            else if (!overCharged)
                _overChargeCount = 0;

            if (_isServer) {

                var powerLost = powerForShield <= 0 || _powerNeeded > ShieldMaxPower || MyUtils.IsZero(ShieldMaxPower - _powerNeeded);
                var serverNoPower = DsState.State.NoPower;

                if (powerLost && _pLossTimer++ > 60 || serverNoPower) {

                    if (PowerLoss(powerLost, serverNoPower)) {
                        _powerFail = true;
                        return;
                    }
                }
                else {

                    _pLossTimer = 0;

                    if (_capacitorLoop != 0 && _tick - _capacitorTick > CapacitorStableCount) 
                        _capacitorLoop = 0;

                    _powerFail = false;
                }

                if (Session.Instance.Tick20)
                    ChargeMgr.ChargeSide(ShieldChargeMgr.ChargeMode.Charge);
                //ChargeMgr.ReportSideStatus();
            }

            if (heat != 0) 
                UpdateHeatRate();
            else 
                ExpChargeReduction = 0;
            if (_count == 29 && DsState.State.Charge < ShieldMaxCharge) {
                ChargeMgr.SetCharge(ShieldChargeRate, ShieldChargeMgr.ChargeMode.Charge);
            }
            else if (DsState.State.Charge.Equals(ShieldMaxCharge))
            {
                
                ShieldChargeRate = 0f;
                _shieldConsumptionRate = 0f;
            }


            if (_isServer) {

                if (DsState.State.Charge < ShieldMaxCharge) {
                    DsState.State.ShieldPercent = DsState.State.Charge / ShieldMaxCharge * 100;
                }
                else if (DsState.State.Charge < ShieldMaxCharge * 0.1) {
                    DsState.State.ShieldPercent = 0f;
                }
                else {
                    DsState.State.ShieldPercent = 100f;
                }
            }
        }

        private float PowerNeeded(float hpsEfficiency)
        {
            var minRecharge = _minRechargeFinal;
            var maxRecharge = _maxRechargeFinal;

            var cleanPower = ShieldAvailablePower + ShieldCurrentPower;
            _otherPower = ShieldMaxPower - cleanPower;
            var powerForShield = (cleanPower * 0.9f) - _shieldMaintaintPower;
            var rawMaxChargeRate = powerForShield > 0 ? powerForShield : 0f;
            rawMaxChargeRate = MathHelper.Clamp(rawMaxChargeRate, minRecharge, maxRecharge);
            ShieldMaxChargeRate = rawMaxChargeRate;
            ShieldPeakRate = (ShieldMaxChargeRate * hpsEfficiency);

            if (DsState.State.Charge + ShieldPeakRate < ShieldMaxCharge) {
                ShieldChargeRate = ShieldPeakRate;
                _shieldConsumptionRate = ShieldMaxChargeRate;
            }
            else {

                if (ShieldPeakRate > 0) {

                    var remaining = MathHelper.Clamp(ShieldMaxCharge - DsState.State.Charge, 0, ShieldMaxCharge);
                    var remainingScaled = remaining / ShieldPeakRate;
                    _shieldConsumptionRate = remainingScaled * ShieldMaxChargeRate;
                    ShieldChargeRate = ShieldPeakRate * remainingScaled;
                }
                else {
                    _shieldConsumptionRate = 0;
                    ShieldChargeRate = 0;
                }
            }

            _powerNeeded = _shieldMaintaintPower + _shieldConsumptionRate + _otherPower;

            return powerForShield;
        }

        private bool PowerLoss(bool powerLost, bool serverNoPower)
        {
            if (powerLost) {

                if (!DsState.State.Online) {

                    ChargeMgr.SetCharge(0.01f, ShieldChargeMgr.ChargeMode.Set);
                    ShieldChargeRate = 0f;
                    _shieldConsumptionRate = 0f;
                    return true;
                }

                _capacitorTick = _tick;
                _capacitorLoop++;

                if (_capacitorLoop > CapacitorDrainCount) {

                    if (_isServer && !DsState.State.NoPower) {

                        DsState.State.NoPower = true;
                        _sendMessage = true;
                        StateChangeRequest = true;
                    }

                    var shieldLoss = ShieldMaxCharge * 0.0016667f;
                    ChargeMgr.SetCharge(shieldLoss, ShieldChargeMgr.ChargeMode.Discharge);
                    if (DsState.State.Charge < 0.01f)
                        ChargeMgr.SetCharge(0.01f, ShieldChargeMgr.ChargeMode.Set);

                    if (_isServer) {
                        if (DsState.State.Charge < ShieldMaxCharge) 
                            DsState.State.ShieldPercent = DsState.State.Charge / ShieldMaxCharge * 100;
                        else if (DsState.State.Charge < ShieldMaxCharge * 0.1) 
                            DsState.State.ShieldPercent = 0f;
                        else 
                            DsState.State.ShieldPercent = 100f;
                    }

                    ShieldChargeRate = 0f;
                    _shieldConsumptionRate = 0f;
                    return true;
                }
            }

            if (serverNoPower) {

                _powerNoticeLoop++;
                if (_powerNoticeLoop >= PowerNoticeCount) {

                    DsState.State.NoPower = false;
                    _powerNoticeLoop = 0;
                    StateChangeRequest = true;
                }
            }
            return false;
        }


        private void UpdateGridPower()
        {
            GridAvailablePower = 0;
            GridMaxPower = 0;
            GridCurrentPower = 0;
            _batteryCurrentInput = 0;

            if (MyResourceDist == null || MyResourceDist.SourcesEnabled == MyMultipleEnabledEnum.NoObjects || _checkResourceDist) {
                ResetDistributor();
                if (MyResourceDist == null) 
                    return;
            }


            GridMaxPower = MyResourceDist.MaxAvailableResourceByType(GId, MyGrid);
            GridCurrentPower = MyResourceDist.TotalRequiredInputByType(GId, MyGrid);
            if (!DsSet.Settings.UseBatteries) CalculateBatteryInput();

            GridAvailablePower = GridMaxPower - GridCurrentPower;

            if (!DsSet.Settings.UseBatteries)
            {
                GridCurrentPower += _batteryCurrentInput;
                GridAvailablePower -= _batteryCurrentInput;
            }

            var powerScale = Session.Instance.GameLoaded ? DsSet.Settings.PowerScale : 0;
            var reserveScaler = ReserveScaler[powerScale];
            var userPowerCap = DsSet.Settings.PowerWatts * reserveScaler;
            var shieldMax = GridMaxPower > userPowerCap && reserveScaler > 0 ? userPowerCap : GridMaxPower;
            
            if (shieldMax >= ShieldMaxPower  || shieldMax <= 0 || _maxPowerTick++ > 100)
            {
                _maxPowerTick = 0;
                ShieldMaxPower = shieldMax;
            }

            ShieldAvailablePower = shieldMax - GridCurrentPower;

            _shieldPowered = ShieldMaxPower > 0;
        }

        private void CalculateBatteryInput()
        {
            foreach (var sub in ShieldComp.LinkedGrids.Keys)
            {
                ConcurrentCachingList<MyBatteryBlock> batteries;
                if (Session.Instance.GridBatteryMap.TryGetValue(sub, out batteries))
                {
                    for (int i = 0; i < batteries.Count; i++)
                    {

                        var battery = batteries[i];

                        if (!battery.IsWorking) 
                            continue;

                        var currentInput = battery.CurrentInput;

                        if (currentInput > 0)
                            _batteryCurrentInput += currentInput;

                    }
                }
            }
        }
    }
}

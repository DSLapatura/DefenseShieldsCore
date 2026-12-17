using System;
using VRage.Utils;
using VRageMath;
using static DefenseShields.DS_Structure;

namespace DefenseShields
{
    using Support;

    public partial class DefenseShields
    {
        //Cumulative cost for heat steps 0..10: 0, 1, 1+2, 1+2+3, ... 1+...+10.
        //Actual cost = heatUnit * (cost[to] - cost[from]).
        private static readonly int[] HeatCumulativeCost =
        {
            0, 1, 3, 6, 10, 15, 21, 28, 36, 45, 55,
        };

        private float _lastObservedAbsorbHeat;
        private readonly object _singleHeatDeltaLock = new object();
        private float _largestSinglePositiveHeatDelta;
        private uint _heatSinkInterruptUntilTick;




        private void UpdateHeatRate()
        {
            var heatStep = Math.Max(0, Math.Min(10, DsState.State.Heat / 10));

            if (heatStep >= 10)
                ShieldChargeRate = 0;
            else
            {
                ExpChargeReduction = ExpChargeReductions[heatStep];
                ShieldChargeRate /= ExpChargeReduction;
            }
        }

        private void StepDamageState()
        {
            if (_isServer)
            {
                Heating();

                if (DsSet.Settings.AutoManage && _tick >= _heatSinkInterruptUntilTick &&
                    DsState.State.MaxHpReductionScaler < 0.94 &&
                    HeatSinkCount >= DsSet.Settings.SinkHeatCount &&
                    (DsState.State.Heat >= 90 || DsState.State.Heat >= 30 && GetPenChance() > 0))
                {
                    SettingsUpdated = true;
                    SettingsChangeRequest = true;
                    DsSet.Settings.SinkHeatCount++;
                }
            }

            if (_tick30)
            {
                _runningDamage = _dpsAvg.Add((int)_damageReadOut);
                _runningHeal = _hpsAvg.Add((int)(ShieldChargeRate * ConvToHp));
                _damageReadOut = 0;
            }
        }

        private void Heating()
        {
            if (ChargeMgr.AbsorbHeat > _lastObservedAbsorbHeat)
                _lastHeatTick = _tick;

            _lastObservedAbsorbHeat = ChargeMgr.AbsorbHeat;

            var oldMaxHpScaler = DsState.State.MaxHpReductionScaler;
            var heatSinkActive = DsSet.Settings.SinkHeatCount > HeatSinkCount;

            HeatTick();

            var hp = ShieldMaxCharge * ConvToHp;
            var oldHeat = DsState.State.Heat;
            var heatScale = Effects.GetModifiedValue(ModifierParameter.HeatScaler, _heatScalerFinal);//DsSet.Settings.AutoManage ? _heatScalerFinal * _def?.Configurations?.AutoManageHeatScalerMultiplier ?? 1 : _heatScalerFinal;

            var thresholdAmount = heatScale;
            var heatUnit = hp * thresholdAmount;

            var scaledHeatingSteps = (int)Math.Max(1, Effects.GetModifiedValue(ModifierParameter.HeatingInterval, HeatingStep));

            var largestSingleHeatDelta = ConsumeLargestSinglePositiveHeatDelta();
            var forceImmediateEvaluation = ShouldForceImmediateHeatEvaluation(
                largestSingleHeatDelta,
                heatUnit);

            if (forceImmediateEvaluation && InterruptActiveHeatSinkOnImmediateCycle)
            {
                if (InterruptActiveHeatSink())
                {
                    heatSinkActive = false;
                    _heatSinkInterruptUntilTick = _tick + (uint)scaledHeatingSteps;
                }
            }

            //Immediate evaluation must run before active cooling can clear AbsorbHeat.
            if (!forceImmediateEvaluation)
            {
                if ((heatSinkActive || _sinkCount != 0) && oldMaxHpScaler <= 0.95)
                    DecreaseHeatLevel();
                else if (!heatSinkActive && oldMaxHpScaler > 0 && _tick - _lastHeatTick >= scaledHeatingSteps)
                    IncreaseMaxHealth();
            }

            var lastStep = _currentHeatStep >= 10;
            var nextCycle = _heatCycle == (_currentHeatStep * scaledHeatingSteps) + scaledHeatingSteps;
            var fastCoolDown =
                (heatSinkActive || DsState.State.Overload) &&
                _heatCycle > -1 &&
                _heatCycle % (DsState.State.Overload ? OverloadCooldownInterval : FastCooldownInterval) == 0;

            var criticalThreshold = heatUnit * 11f;
            var venting = lastStep && ChargeMgr.AbsorbHeat > criticalThreshold;
            var leftCritical = lastStep && _tick >= _heatVentingTick;
            var signedCoolingAtCritical = lastStep && ChargeMgr.AbsorbHeat < 0;

            var backTwoCycles =
                ((_currentHeatStep - 2) * scaledHeatingSteps) + scaledHeatingSteps + 1;

            if (forceImmediateEvaluation)
                EvaluateHeatLevel(hp, thresholdAmount, scaledHeatingSteps, true);
            else if (fastCoolDown)
                FastCoolDown(hp, thresholdAmount, scaledHeatingSteps, backTwoCycles);
            else if (nextCycle && (!lastStep || signedCoolingAtCritical))
                EvaluateHeatLevel(hp, thresholdAmount, scaledHeatingSteps);
            else if (venting)
                Venting(criticalThreshold);
            else if (leftCritical)
                NoLongerCritical(backTwoCycles, thresholdAmount, criticalThreshold, hp);

            var fallbackTime =
                _heatCycle > (scaledHeatingSteps * 11) &&
                _tick >= _heatVentingTick;

            if (fallbackTime)
                FallBack();

            if (oldHeat != DsState.State.Heat ||
                !MyUtils.IsEqual(oldMaxHpScaler, DsState.State.MaxHpReductionScaler))
            {
                StateChangeRequest = true;
            }
        }

        internal void RegisterSingleHeatDelta(float heatDelta)
        {
            if (!EnableImmediateHeatCycle || heatDelta <= 0)
                return;

            lock (_singleHeatDeltaLock)
            {
                if (heatDelta > _largestSinglePositiveHeatDelta)
                    _largestSinglePositiveHeatDelta = heatDelta;
            }
        }

        private float ConsumeLargestSinglePositiveHeatDelta()
        {
            lock (_singleHeatDeltaLock)
            {
                var result = _largestSinglePositiveHeatDelta;
                _largestSinglePositiveHeatDelta = 0;
                return result;
            }
        }

        private bool ShouldForceImmediateHeatEvaluation(float singleHeatDelta, float heatUnit)
        {
            if (!EnableImmediateHeatCycle ||
                singleHeatDelta <= 0 || heatUnit <= 0 || _currentHeatStep >= 10)
                return false;

            var targetStep = Math.Min(10, _currentHeatStep + ImmediateHeatJumpLevels);
            var immediateThreshold = HeatRequired(_currentHeatStep, targetStep, heatUnit);

            return singleHeatDelta > immediateThreshold;
        }

        private bool InterruptActiveHeatSink()
        {
            var heatSinkActive = DsSet.Settings.SinkHeatCount > HeatSinkCount || _sinkCount != 0;

            if (!heatSinkActive) return false;

            HeatSinkCount = DsSet.Settings.SinkHeatCount;
            _sinkCount = 0;
            StateChangeRequest = true;
            return true;
        }

        private void HeatTick()
        {
            var hasSignedHeat = !MyUtils.IsZero(ChargeMgr.AbsorbHeat);

            if (_tick30 && (_currentHeatStep > 0 || hasSignedHeat) && _heatCycle == -1)
                _heatCycle = 0;
            else if (_heatCycle > -1)
                _heatCycle++;

        }

        int interval(float interval) { return (int)Math.Max(1, interval); }

        private void RebaseEffectHeatClock(ResolvedShieldEffects previous, ResolvedShieldEffects next)
        {
            _heatCycle = RebaseClock(_heatCycle, _currentHeatStep,
                interval(previous.GetModifiedValue(ModifierParameter.HeatingInterval, HeatingStep)),
                interval(next.GetModifiedValue(ModifierParameter.HeatingInterval, HeatingStep)));
        }

        private int RebaseClock(int cycle, int heatStep, int oldStep, int newStep)
        {
            if (cycle < 0 || oldStep == newStep) return cycle;
            var oldNext = heatStep * oldStep + oldStep;
            var newNext = heatStep * newStep + newStep;
            var remaining = Math.Max(0, oldNext - cycle) / (double)Math.Max(1, oldStep);
            return Math.Max(0, Math.Min(newNext - 1, (int)Math.Round(newNext - remaining * newStep)));
        }

        private float GetResidualHeat(float input, float residual)
        {
            switch (HeatAccumulatorType)
            {
                case ShieldHeatAccumulatorType.ClearPositive: return input > 0 ? 0 : residual;
                case ShieldHeatAccumulatorType.Clear: return 0;
                case ShieldHeatAccumulatorType.KeepResidual: return residual;
                default: return 0;
            }
        }

        private void EvaluateHeatLevel(float hp, float thresholdAmount, int scaledHeatingSteps, bool isImmediate = false)
        {
            var heatDelta = ChargeMgr.AbsorbHeat;
            var heatUnit = hp * thresholdAmount;
            var previousStep = Math.Max(0, Math.Min(10, _currentHeatStep));
            var targetStep = previousStep;
            var residualHeat = 0f;

            bool jump = (isImmediate && HeatLevelJumpOnImmediateCycle) || EnableHeatLevelJump;

            if (heatUnit <= 0 || MyUtils.IsZero(heatDelta))
            {
                //Passive cooling behavior when an active cycle has no heat input.
                if (CooldownOnCycleEnd && previousStep > 0)
                    targetStep = previousStep - 1;
            }
            else if (heatDelta > 0)
            {
                float consumedHeat;

                if (jump)
                    targetStep = ResolveHeatingStep(previousStep, heatDelta, heatUnit, out consumedHeat);
                else
                {
                    var nextStep = Math.Min(10, previousStep + 1);
                    var nextCost = HeatRequired(previousStep, nextStep, heatUnit);
                    targetStep = previousStep < 10 && heatDelta > nextCost
                        ? nextStep
                        : previousStep;
                    consumedHeat = targetStep > previousStep ? nextCost : 0f;
                }

                if (targetStep > previousStep)
                {
                    residualHeat = Math.Max(0f, heatDelta - consumedHeat);
                }
                else
                {
                    var holdThreshold = heatUnit * previousStep;

                    if (previousStep > 0 && heatDelta <= holdThreshold)
                    {
                        targetStep = previousStep - 1;
                        residualHeat = 0f;
                    }
                    else
                    {
                        // When residuals are enabled, the hold cost is consumed and only excess is retained.
                        residualHeat = Math.Max(0f, heatDelta - holdThreshold);
                    }
                }
            }
            else
            {
                var coolingAmount = -heatDelta;
                float consumedCooling;

                if (jump)
                    targetStep = ResolveCoolingStep(previousStep, coolingAmount, heatUnit, out consumedCooling);
                else
                {
                    targetStep = previousStep > 0 ? previousStep - 1 : 0;
                    consumedCooling = previousStep > 0
                        ? Math.Min(coolingAmount, heatUnit * previousStep)
                        : 0f;
                }

                // Negative heat always produces at least the normal one-step cooldown.
                if (targetStep == previousStep && previousStep > 0)
                {
                    targetStep = previousStep - 1;
                    consumedCooling = coolingAmount;
                }

                residualHeat = targetStep > 0
                    ? -Math.Max(0f, coolingAmount - consumedCooling)
                    : 0f;
            }

            var cyclesBeforeCooling = Effects.GetModifiedValue(ModifierParameter.CyclesBeforeCooling, CyclesBeforeCooling);

            if (!isImmediate && cyclesBeforeCooling > 0)
            {
                _fallbackCycle = heatDelta > 0 ? 1 : _fallbackCycle + 1;
                if (_fallbackCycle >= cyclesBeforeCooling)
                {
                    if (targetStep >= previousStep) targetStep = Math.Max(0, previousStep - 1);
                    _fallbackCycle = 0;
                }
            }
            else if (cyclesBeforeCooling <= 0) _fallbackCycle = 0;
            _currentHeatStep = Math.Max(0, Math.Min(10, targetStep));
            DsState.State.Heat = _currentHeatStep * 10;
            ChargeMgr.AbsorbHeat = GetResidualHeat(heatDelta, residualHeat);

            _lastObservedAbsorbHeat = ChargeMgr.AbsorbHeat;

            if (_currentHeatStep >= 10 && previousStep < 10)
                _heatVentingTick = _tick + (uint)Effects.GetModifiedValue(ModifierParameter.CoolingInterval, CoolingStep);
            else if (_currentHeatStep < 10)
                _heatVentingTick = uint.MaxValue;

            if (_currentHeatStep == 0 && MyUtils.IsZero(ChargeMgr.AbsorbHeat))
                _heatCycle = -1;
            else
            {
                _heatCycle =
                    ((_currentHeatStep - 1) * scaledHeatingSteps) +
                    scaledHeatingSteps + 1;
            }

            if (Session.Enforced.Debug >= 4 && previousStep != _currentHeatStep)
            {
                Log.Line(
                    $"Heat evaluation: {previousStep} -> {_currentHeatStep}, " +
                    $"delta:{heatDelta}, residual:{ChargeMgr.AbsorbHeat}, " +
                    $"jump:{EnableHeatLevelJump}, accumulatorType:{HeatAccumulatorType}, " +
                    $"ShieldId [{Shield.EntityId}]");
            }
        }

        private static int ResolveHeatingStep(
            int currentStep,
            float heatingAmount,
            float heatUnit,
            out float consumedHeat)
        {
            var targetStep = currentStep;

            for (var candidate = currentStep + 1; candidate <= 10; candidate++)
            {
                var required = HeatRequired(currentStep, candidate, heatUnit);
                if (heatingAmount > required)
                    targetStep = candidate;
                else
                    break;
            }

            consumedHeat = HeatRequired(currentStep, targetStep, heatUnit);
            return targetStep;
        }

        private static int ResolveCoolingStep(
            int currentStep,
            float coolingAmount,
            float heatUnit,
            out float consumedCooling)
        {
            var targetStep = currentStep;

            for (var candidate = currentStep - 1; candidate >= 0; candidate--)
            {
                var required = HeatRequired(candidate, currentStep, heatUnit);
                if (coolingAmount >= required)
                    targetStep = candidate;
                else
                    break;
            }

            consumedCooling = HeatRequired(targetStep, currentStep, heatUnit);
            return targetStep;
        }

        private static float HeatRequired(int fromStep, int toStep, float heatUnit)
        {
            var lowStep = Math.Min(fromStep, toStep);
            var highStep = Math.Max(fromStep, toStep);

            return heatUnit *
                   (HeatCumulativeCost[highStep] - HeatCumulativeCost[lowStep]);
        }

        public void FastCoolDown(
            float hp,
            float thresholdAmount,
            int scaledHeatingSteps,
            int backTwoCycles)
        {
            var currentThreshold = hp * thresholdAmount * _currentHeatStep;
            var backOneCycles =
                ((_currentHeatStep - 1) * scaledHeatingSteps) + scaledHeatingSteps + 1;

            _heatCycle = backOneCycles;
            DropHeat(backTwoCycles, currentThreshold);
        }

        public void DecreaseHeatLevel()
        {
            ChargeMgr.AbsorbHeat = 0;
            _lastObservedAbsorbHeat = 0;

            var end = _sinkCount++ >= SinkCountTime;
            if (!end)
                return;

            _sinkCount = 0;
            HeatSinkCount = DsSet.Settings.SinkHeatCount;

            var hpLoss = Effects.GetModifiedValue(ModifierParameter.HpCapDecrementAfterHeatSink, _def.Heat.HpCapDecrementAfterHeatSink);
            DsState.State.MaxHpReductionScaler =
                (float)MathHelper.Clamp(
                    Math.Round(DsState.State.MaxHpReductionScaler + hpLoss, 3),
                    0.05,
                    0.95);
        }

        public void IncreaseMaxHealth()
        {
            if (DsState.State.ShieldPercent >= 100)
            {
                DsState.State.MaxHpReductionScaler =
                    (float)MathHelper.Clamp(
                        Math.Round(DsState.State.MaxHpReductionScaler - 0.05, 3),
                        0,
                        0.90);
            }
        }

        private void Venting(float criticalThreshold)
        {
            if (Session.Enforced.Debug == 4)
            {
                Log.Line(
                    $"Heat venting - stage:{_currentHeatStep} - cycle:{_heatCycle} - " +
                    $"heat:{ChargeMgr.AbsorbHeat} - threshold:{criticalThreshold} - " +
                    $"ShieldId [{Shield.EntityId}]");
            }

            _heatVentingTick = _tick + (uint)Effects.GetModifiedValue(ModifierParameter.CoolingInterval, CoolingStep);

            if (HeatAccumulatorType == ShieldHeatAccumulatorType.Clear || HeatAccumulatorType == ShieldHeatAccumulatorType.ClearPositive)
                ChargeMgr.AbsorbHeat = 0;
            else
                ChargeMgr.AbsorbHeat = Math.Max(0f, ChargeMgr.AbsorbHeat - criticalThreshold);

            _lastObservedAbsorbHeat = ChargeMgr.AbsorbHeat;
        }

        private void NoLongerCritical(
            int backTwoCycles,
            float thresholdAmount,
            float nextThreshold,
            float hp)
        {
            if (_currentHeatStep >= 10)
                _currentHeatStep--;

            if (Session.Enforced.Debug == 4)
            {
                Log.Line(
                    $"Left critical heat - stage:{_currentHeatStep} - cycle:{_heatCycle} - " +
                    $"resetCycle:{backTwoCycles} - heat:{ChargeMgr.AbsorbHeat} - " +
                    $"threshold:{nextThreshold} - ShieldId [{Shield.EntityId}]");
            }

            DsState.State.Heat = _currentHeatStep * 10;
            _heatCycle = backTwoCycles;
            _heatVentingTick = uint.MaxValue;
            ChargeMgr.AbsorbHeat = 0;
            _lastObservedAbsorbHeat = 0;
        }

        private void DropHeat(int backTwoCycles, float currentThreshold)
        {
            if (_currentHeatStep == 0)
            {
                DsState.State.Heat = 0;
                _currentHeatStep = 0;
                _heatCycle = -1;
                ChargeMgr.AbsorbHeat = 0;
                _lastObservedAbsorbHeat = 0;
                _fallbackCycle = 0;
                return;
            }

            if (Session.Enforced.Debug == 4)
            {
                Log.Line(
                    $"Drop heat - stage:{_currentHeatStep - 1} - cycle:{_heatCycle} - " +
                    $"resetCycle:{backTwoCycles} - heat:{ChargeMgr.AbsorbHeat} - " +
                    $"threshold:{currentThreshold} - ShieldId [{Shield.EntityId}]");
            }

            _currentHeatStep--;
            DsState.State.Heat = _currentHeatStep * 10;
            _heatCycle = backTwoCycles;
            ChargeMgr.AbsorbHeat = 0;
            _lastObservedAbsorbHeat = 0;
            _fallbackCycle = 0;
        }

        private void FallBack()
        {
            if (Session.Enforced.Debug == 4)
            {
                Log.Line(
                    $"HeatCycle over limit, resetting: heatCycle:{_heatCycle} - " +
                    $"fallCycle:{_fallbackCycle}");
            }

            _heatCycle = -1;
            _fallbackCycle = 0;
        }
    }
}

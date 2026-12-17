using System;
using System.Collections.Generic;
using ProtoBuf;
using static DefenseShields.DS_Structure;

namespace DefenseShields
{

    [ProtoContract]
    public sealed class ResolvedShieldEffects
    {
        [ProtoMember(1)] public Dictionary<byte, float> Multipliers = new Dictionary<byte, float>();
        [ProtoMember(2)] public Dictionary<byte, float> Additions = new Dictionary<byte, float>();
        [ProtoMember(3)] public Dictionary<byte, float> OverrideValues = new Dictionary<byte, float>();
        [ProtoMember(4)] public Dictionary<byte, bool> OverrideBooleans = new Dictionary<byte, bool>();

        internal float GetModifiedValue(ModifierParameter param, float initialValue, bool useMultiplier = true, bool useAddition = true, bool useOverride = true, bool allowNegative = true)
        {
            return GetModifiedValue((byte)param, initialValue, useMultiplier, useAddition, useOverride, allowNegative);
        }
        internal float GetModifiedValue(byte key, float initialValue, bool useMultiplier = true, bool useAddition = true, bool useOverride = true, bool allowNegative = true)
        {
            float newValue;
            if (useOverride && OverrideValues.TryGetValue(key, out newValue))
            {
                return newValue;
            }
            else 
            {
                float multiplier;
                if (useMultiplier && Multipliers.TryGetValue(key, out multiplier))
                {
                    initialValue *= multiplier;
                }
                float addition;
                if (useAddition && Additions.TryGetValue(key, out addition))
                {
                    initialValue += addition;
                }
                if (allowNegative) return initialValue;
                else return initialValue > 0 ? initialValue : 0;
            }
        }

        internal bool GetModifiedBoolean(SwitchParameter param, bool initialValue)
        {
            bool newValue;
            if (OverrideBooleans.TryGetValue((byte)param, out newValue))
            {
                return newValue;
            }
            else return initialValue;
        }

        internal bool SameGeometry(ResolvedShieldEffects other)
        {
            bool same = true;
            if (other == null) return false;
            if (GetModifiedValue(ModifierParameter.RadiusModifier, 1, true, false, true) != other.GetModifiedValue(ModifierParameter.RadiusModifier, 1, true, false, true))
            {
                same = false;
            }
            if (same && GetModifiedValue(ModifierParameter.RadiusModifier, 0, false, true, true) != other.GetModifiedValue(ModifierParameter.RadiusModifier, 0, false, true, true))
            {
                same = false;
            }
            return same;//RadiusMultiplier == other.RadiusMultiplier && ReferenceEllipsoidAreaMod == other.ReferenceEllipsoidAreaMod; 
        }

        static bool AreEqual(Dictionary<byte, float> a, Dictionary<byte, float> b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a.Count != b.Count)
                return false;

            foreach (var pair in a)
            {
                float value;
                if (!b.TryGetValue(pair.Key, out value) ||  pair.Value != value)
                    return false;
            }

            return true;
        }

        static bool AreEqual(Dictionary<byte, bool> a, Dictionary<byte, bool> b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a.Count != b.Count)
                return false;

            foreach (var pair in a)
            {
                bool value;
                if (!b.TryGetValue(pair.Key, out value) || pair.Value != value)
                    return false;
            }

            return true;
        }

        internal bool SameValues(ResolvedShieldEffects other, 
            bool checkMultipliers = true, 
            bool checkAdditions = true, 
            bool checkOverrideValues = true, 
            bool checkOverrideBooleans = true
            )
        {
            if (other == null) return false;
            if (checkMultipliers)
            {
                return AreEqual(Multipliers, other.Multipliers);
            }
            if (checkAdditions)
            {
                return AreEqual(Additions, other.Additions);
            }
            if (checkOverrideValues)
            {
                return AreEqual(OverrideValues, other.OverrideValues);
            }
            if (checkOverrideBooleans)
            {
                return AreEqual(OverrideBooleans, other.OverrideBooleans);
            }

            return true;
        }
    }

    internal struct ShieldEffectInput
    {
        internal ShieldEffectDef Effect;
        internal long SourceId;
        internal int EffectIndex;
        internal ShieldEffectInput(long source, int index, ShieldEffectDef effect)
        { SourceId = source; EffectIndex = index; Effect = effect; }
    }

    internal static class ShieldEffectResolver
    {
        internal static bool Matches(EffectProjectionMode mode, bool station)
        { return mode == EffectProjectionMode.Any || mode == (station ? EffectProjectionMode.Station : EffectProjectionMode.Ship); }

        internal static bool Valid(ShieldEffectDef effect)
        {
            if (effect == null || string.IsNullOrWhiteSpace(effect.EffectId)) return false;
            return effect.EffectModifiers?.Length > 0 || effect.EffectSwitch?.Length > 0;
        }

        internal static bool Valid(ShieldEffectDef[] definitions)
        {
            if (definitions == null || definitions.Length <= 0) return false;
            foreach (var effect in definitions ?? new ShieldEffectDef[0]) if (Valid(effect)) return true;
            return false;
        }

        internal static void AddEffectsToList(List<ShieldEffectInput> listIn, long source, ShieldEffectDef[] definitions, bool station, bool isStatic, bool fortify)
        {
            if (definitions == null) return;
            for (var index = 0; index < definitions.Length; index++)
            {
                var effect = definitions[index];
                if (!Valid(effect) 
                    || !Matches(effect.ProjectionMode, station) 
                    || (effect.RequireFortify && !fortify) 
                    || effect.PhysicalState == EffectPhysicalState.Static && !isStatic 
                    || effect.PhysicalState == EffectPhysicalState.Dynamic && isStatic) 
                    continue;
                listIn.Add(new ShieldEffectInput(source, index, effect));
            }
        }

        /// <summary>
        /// use A if output is negative, B if output is positive
        /// </summary>
        internal static int ComparePriority(ShieldEffectInput a, ShieldEffectInput b)
        {
            var order = b.Effect.EffectPriority.CompareTo(a.Effect.EffectPriority);
            if (order == 0) order = a.SourceId.CompareTo(b.SourceId);
            if (order == 0) order = a.EffectIndex.CompareTo(b.EffectIndex);
            return order;
        }

        internal static List<ShieldEffectInput> ApplyStackLimit(IEnumerable<ShieldEffectInput> inputs)
        {
            var selected = new List<ShieldEffectInput>();
            var effects = new Dictionary<string, int>();
            foreach (var input in inputs)
            {
                if (!Valid(input.Effect)) continue;
                if (input.Effect.MaxStack == 0) continue;
                if (string.IsNullOrEmpty(input.Effect.EffectId)) continue;

                if (input.Effect.MaxStack > 0)
                {
                    if (effects.ContainsKey(input.Effect.EffectId)) effects[input.Effect.EffectId]++;
                    else effects[input.Effect.EffectId] = 1;

                    int count;
                    if (effects.TryGetValue(input.Effect.EffectId, out count))
                    {
                        if (count > input.Effect.MaxStack) continue;
                    }
                }
                selected.Add(input);
            }
            return selected;
        }

        internal static ResolvedShieldEffects Resolve(IEnumerable<ShieldEffectInput> inputs, ResolvedShieldEffects result = null, DefenseShields shield = null)
        {
            var fit = shield?.DsSet.Settings.Fit ?? 0;
            var heat = shield?.DsState.State.Heat ?? 0;
            var progress = Math.Max(0, Math.Min(100, heat)) / 100f;

            result = result ?? new ResolvedShieldEffects();
            var selected = ApplyStackLimit(inputs);
            var parameterCount = DS_Structure.ModifierParameterMaxIndex + 1;
            var boolCount = DS_Structure.SwitchParameterMaxIndex + 1;

            var additions = new float[parameterCount];
            var hasAddition = new bool[parameterCount];

            var products = new float[parameterCount];
            var hasProduct = new bool[parameterCount];

            var overrides = new float[parameterCount]; 
            var hasOverride = new bool[parameterCount];

            var switchOverride = new bool[boolCount];
            var hasSwitch = new bool[boolCount];

            for (var i = 0; i < products.Length; i++) products[i] = 1;
            selected.Sort((a, b) => { var order = ComparePriority(a, b); return order != 0 ? order : string.CompareOrdinal(a.Effect.EffectId, b.Effect.EffectId); });

            foreach (var input in selected)
            {
                foreach (var modifier in input.Effect.EffectModifiers ?? new ShieldEffectModifier[0])
                {
                    if (modifier == null || float.IsNaN(modifier.Value) || float.IsInfinity(modifier.Value)) continue;
                    var parameter = (byte)modifier.Parameter;
                    if (parameter < 0 || parameter >= products.Length) continue;
                    switch (modifier.Operation)
                    {
                        case ShieldEffectOperation.Add: 
                            additions[parameter] += modifier.Value; 
                            break;
                        case ShieldEffectOperation.Multiply: 
                            products[parameter] *= modifier.Value; 
                            break;
                        case ShieldEffectOperation.Override:
                            if (!hasOverride[parameter]) 
                            { 
                                hasOverride[parameter] = true; 
                                overrides[parameter] = modifier.Value; 
                            }
                            break;
                    }
                }

                foreach (var sw in input.Effect.EffectSwitch ?? new ShieldEffectSwitch[0])
                {
                    if (sw == null) continue;
                    var parameter = (byte)sw.Parameter;
                    if (parameter < 0 || parameter >= products.Length) continue;
                    if (!hasSwitch[parameter]) 
                    {
                        hasSwitch[parameter] = true; 
                        switchOverride[parameter] = sw.Value; 
                    }
                }
            }

            for (byte i = 0; i < parameterCount; i++)
            {
                if (hasOverride[i]) result.OverrideValues.Add(i,overrides[i]);
                if (hasAddition[i] && additions[i] != 0) result.Additions.Add(i, additions[i]);
                if (hasProduct[i] && products[i] != 1) result.Multipliers.Add(i, products[i]);
            }
			for (byte i = 0; i < boolCount; i++)
			{
                if (hasSwitch[i]) result.OverrideBooleans.Add(i, switchOverride[i]);
            }

            //var recharge = values[(int)ShieldEffectParameter.RechargeMultiplierAtZeroHeat] * (1 - progress) + values[(int)ShieldEffectParameter.RechargeMultiplierAtMaxHeat] * progress;
           
            return result;
        }
    }
}

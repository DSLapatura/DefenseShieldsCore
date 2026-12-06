using System;
using VRage.Utils;
using VRageMath;

namespace DSEnhancedVisuals
{
    // Reference distances and speeds use the existing (20,12,30) semi-axis baseline.
    public sealed class ShieldVisualConfig
    {
        public bool Enabled = true;

        public ShieldShape Shape = ShieldShape.Ellipsoid;
        public bool UseProtectionGroups = true;

        public Vector3 ReferenceRadii = new Vector3(20, 12, 30);

        public MyStringId? Material = null;

        public float HexSide = 2.25f;
        public float MinHexScale = 0.65f;
        public float Gap = 0.5f;
        public float SectorSeamScale = 0.001f;

        public Color BaseColor = new Color(65, 170, 255, 110);
        public Color LowIntegrityColor = new Color(255, 50, 40, 110);
        public Color HighIntegrityColor = new Color(65, 170, 255, 110);
        public Color SideLowIntegrityColor = new Color(255, 50, 40, 110);
        public Color EnergyImpactColor = new Color(255, 128, 26);
        public Color KineticImpactColor = new Color(26, 85, 255);
        public float Brightness = 3f;

        public float BreathPeriod = 3.8f;
        public float BreathDepth = 0.22f;
        public float BreathLift = 0.1f;
        public float HitLift = -0.65f;
        public float MaxOffset = 3.0f;

        public bool DrawFarSide = true;
        public bool FresnelEnabled = true;
        public float FresnelMinOpacity = 0f;
        public float FresnelPower = 2.5f;

        public float RebuildFadeSeconds = 0.1f;
        public float MaxDrawDistance = 3000; // World metres: camera culling is independent of visual scale.

        public bool RespectVisibilitySettings = true;

        public float ScanSeconds = 1.2f;

        public float DebrisSeconds = 0f;
        public float DebrisSpeed = 45;//max speed
        public float DebrisAngularSpeed = 3.5f;
        public bool DebrisOnControllerRemoval = false;

        public float DamageThreshold = 0.1f;
        public float DamageForFullImpact = 5f;
        public bool RelativeDamage = true;//DamageThreshold and DamageForFullImpact use % of Shield MaxHP if set to true(1 = 1% MaxHP)
        public float RangeExponent = 1f;
        public float MinImpactRange = 3;
        public float MaxImpactRange = 48;

        public float WaveTravelSeconds = 0.65f;

        public float MinImpactStrength = 0.4f;
        public float MaxImpactStrength = 2.2f;

        public float ImpactResponseSpeed = 22f;
        public float ImpactFadeSpeed = 10;//ImpactFadeSpeed must < ImpactResponseSpeed


        public int ShieldAnimInterval = 2;
        public int MaxCells = 12000;
        public int MaxPendingArrivals = 400000;
        public int MaxLiveHits = 512;

        public int DrawBudget = 20000;
        public int MaxConcurrentBuilds = 2;
        public int MaxConcurrentAnimations = 2;
        public int MaxConcurrentBackgroundTasks = 2;
        public int AnimationBatchSize = 4;

        public int MaxQueuedHits = 4096;
        public double SchedulingMilliseconds = 6;
        public int MaxDebrisParticles = 48000;
        public int MaxDebrisBursts = 32;
        public float MaxOffsetAxisFraction = 0.25f;

        public static ShieldVisualConfig Create(DefenseShields.DS_Structure.ShieldEnhancedVisualsDef def)
        {
            return new ShieldVisualConfig
            {
                Material = MyStringId.GetOrCompute(def.Material),
                Shape = ShieldShape.Ellipsoid,
                HexSide = def.HexSide,
                MinHexScale = def.MinHexScale,
                Gap = def.Gap,
                SectorSeamScale = def.SectorSeamScale,
                BaseColor = def.BaseColor,
                LowIntegrityColor = def.LowIntegrityColor,
                HighIntegrityColor = def.HighIntegrityColor,
                SideLowIntegrityColor = def.SideLowIntegrityColor,
                Brightness = def.Brightness,
                BreathPeriod = def.BreathPeriod,
                BreathDepth = def.BreathDepth,
                BreathLift = def.BreathLift,
                HitLift = def.HitLift,
                MaxOffset = def.MaxOffset,
                RebuildFadeSeconds = def.RebuildFadeSeconds,
                MaxDrawDistance = def.MaxDrawDistance,
                DrawFarSide = def.DrawFarSide,
                FresnelEnabled = def.FresnelEnabled,
                FresnelMinOpacity = def.FresnelMinOpacity,
                FresnelPower = def.FresnelPower,
                ReferenceRadii = def.ReferenceRadii,
                Enabled = def.Enabled,
                RespectVisibilitySettings = def.RespectVisibilitySettings,
                DebrisOnControllerRemoval = def.DebrisOnControllerRemoval,
                ScanSeconds = def.ShieldOnOffEffectSeconds,
                DebrisSeconds = def.DebrisSeconds,
                DebrisSpeed = def.DebrisSpeed,
                DamageThreshold = def.DamageThreshold,
                DamageForFullImpact = def.DamageForFullImpact,
                RelativeDamage = def.RelativeDamage,
                RangeExponent = def.RangeExponent,
                MinImpactRange = def.MinImpactRange,
                MaxImpactRange = def.MaxImpactRange,
                WaveTravelSeconds = def.WaveTravelSeconds,
                EnergyImpactColor = def.EnergyImpactColor,
                KineticImpactColor = def.KineticImpactColor,
                MinImpactStrength = def.MinImpactStrength,
                MaxImpactStrength = def.MaxImpactStrength,
                ImpactResponseSpeed = def.ImpactResponseSpeed,
                ImpactFadeSpeed = def.ImpactFadeSpeed,
                DebrisAngularSpeed = def.DebrisAngularSpeed,
                ShieldAnimInterval = def.ShieldAnimInterval
            };
        }

        public ShieldVisualConfig Copy()
        {
            return new ShieldVisualConfig {
                Material = Material,
                Shape = Shape,
                UseProtectionGroups = UseProtectionGroups,
                HexSide = HexSide,
                MinHexScale = MinHexScale,
                Gap = Gap,
                SectorSeamScale = SectorSeamScale,
                BaseColor = BaseColor,
                LowIntegrityColor = LowIntegrityColor,
                HighIntegrityColor = HighIntegrityColor,
                SideLowIntegrityColor = SideLowIntegrityColor,
                Brightness = Brightness,
                MaxCells = MaxCells,
                MaxPendingArrivals = MaxPendingArrivals,
                MaxLiveHits = MaxLiveHits,
                BreathPeriod = BreathPeriod,
                BreathDepth = BreathDepth,
                BreathLift = BreathLift,
                HitLift = HitLift,
                MaxOffset = MaxOffset,
                RebuildFadeSeconds = RebuildFadeSeconds,
                MaxDrawDistance = MaxDrawDistance,
                DrawFarSide = DrawFarSide,
                FresnelEnabled = FresnelEnabled,
                FresnelMinOpacity = FresnelMinOpacity,
                FresnelPower = FresnelPower,
                ReferenceRadii = ReferenceRadii,
                Enabled = Enabled,
                RespectVisibilitySettings = RespectVisibilitySettings,
                DebrisOnControllerRemoval = DebrisOnControllerRemoval,
                ScanSeconds = ScanSeconds,
                DebrisSeconds = DebrisSeconds,
                DebrisSpeed = DebrisSpeed,
                DamageThreshold = DamageThreshold,
                DamageForFullImpact = DamageForFullImpact,
                RelativeDamage = RelativeDamage,
                RangeExponent = RangeExponent,
                MinImpactRange = MinImpactRange,
                MaxImpactRange = MaxImpactRange,
                WaveTravelSeconds = WaveTravelSeconds,
                EnergyImpactColor = EnergyImpactColor,
                KineticImpactColor = KineticImpactColor,
                MinImpactStrength = MinImpactStrength,
                MaxImpactStrength = MaxImpactStrength,
                ImpactResponseSpeed = ImpactResponseSpeed,
                ImpactFadeSpeed = ImpactFadeSpeed,
                DrawBudget = DrawBudget,
                MaxConcurrentBuilds = MaxConcurrentBuilds,
                MaxConcurrentAnimations = MaxConcurrentAnimations,
                MaxConcurrentBackgroundTasks = MaxConcurrentBackgroundTasks,
                AnimationBatchSize = AnimationBatchSize,
                MaxQueuedHits = MaxQueuedHits,
                SchedulingMilliseconds = SchedulingMilliseconds,
                MaxDebrisParticles = MaxDebrisParticles,
                MaxDebrisBursts = MaxDebrisBursts,
                DebrisAngularSpeed = DebrisAngularSpeed,
                MaxOffsetAxisFraction = MaxOffsetAxisFraction,
                ShieldAnimInterval = ShieldAnimInterval
            };
        }

        public ShieldVisualConfig Sanitize()
        {
            ShieldVisualConfig s = Copy(), d = new ShieldVisualConfig();
            if (!MathEx.Finite(s.ReferenceRadii) || s.ReferenceRadii.X <= 0 || s.ReferenceRadii.Y <= 0 || s.ReferenceRadii.Z <= 0) s.ReferenceRadii = d.ReferenceRadii;
            s.ReferenceRadii = new Vector3(MathEx.Clamp(s.ReferenceRadii.X, 0.0001f, 1000000), MathEx.Clamp(s.ReferenceRadii.Y, 0.0001f, 1000000), MathEx.Clamp(s.ReferenceRadii.Z, 0.0001f, 1000000));
            if (s.Shape != ShieldShape.Ellipsoid && s.Shape != ShieldShape.Octahedron) s.Shape = d.Shape;
            s.HexSide = MathEx.Finite(s.HexSide) ? MathEx.Clamp(s.HexSide, 0.0001f, 10000) : d.HexSide;
            s.Gap = MathEx.Finite(s.Gap) ? MathEx.Clamp(s.Gap, 0, 10000) : d.Gap;
            s.MinHexScale = MathEx.Finite(s.MinHexScale) ? MathEx.Clamp(s.MinHexScale, 0.5f, 1) : d.MinHexScale;
            s.SectorSeamScale = MathEx.Finite(s.SectorSeamScale) ? MathEx.Clamp(s.SectorSeamScale, 0, 1) : d.SectorSeamScale;
            s.BreathPeriod = MathEx.Finite(s.BreathPeriod) ? MathEx.Clamp(s.BreathPeriod, 0.001f, 3600) : d.BreathPeriod;
            s.BreathDepth = MathEx.Finite(s.BreathDepth) ? MathEx.Clamp(s.BreathDepth, 0, 1) : d.BreathDepth;
            s.BreathLift = MathEx.Finite(s.HitLift) ? MathEx.Clamp(s.HitLift, -10000, 10000) : d.BreathLift;
            s.HitLift = MathEx.Finite(s.HitLift) ? MathEx.Clamp(s.HitLift, -10000, 10000) : d.HitLift;
            s.MaxOffset = MathEx.Finite(s.MaxOffset) ? MathEx.Clamp(s.MaxOffset, 0, 10000) : d.MaxOffset;
            s.RebuildFadeSeconds = MathEx.Finite(s.RebuildFadeSeconds) ? MathEx.Clamp(s.RebuildFadeSeconds, 0, 30) : d.RebuildFadeSeconds;
            s.MaxDrawDistance = MathEx.Finite(s.MaxDrawDistance) ? MathEx.Clamp(s.MaxDrawDistance, 0.001f, 1000000) : d.MaxDrawDistance;
            s.FresnelMinOpacity = MathEx.Finite(s.FresnelMinOpacity) ? MathEx.Clamp(s.FresnelMinOpacity, 0, 1) : d.FresnelMinOpacity;
            s.FresnelPower = MathEx.Finite(s.FresnelPower) ? MathEx.Clamp(s.FresnelPower, 0.001f, 16) : d.FresnelPower;
            s.ScanSeconds = MathEx.Finite(s.ScanSeconds) ? MathEx.Clamp(s.ScanSeconds, 0, 30) : d.ScanSeconds;
            s.DebrisSeconds = MathEx.Finite(s.DebrisSeconds) ? MathEx.Clamp(s.DebrisSeconds, 0f, 30) : d.DebrisSeconds;
            s.DebrisSpeed = MathEx.Finite(s.DebrisSpeed) ? MathEx.Clamp(s.DebrisSpeed, 0, 10000) : d.DebrisSpeed;
            s.DamageThreshold = MathEx.Finite(s.DamageThreshold) ? MathEx.Clamp(s.DamageThreshold, 0, float.MaxValue) : d.DamageThreshold;
            s.DamageForFullImpact = MathEx.Finite(s.DamageForFullImpact) ? MathEx.Clamp(s.DamageForFullImpact, 0.0001f, float.MaxValue) : d.DamageForFullImpact;

            s.RangeExponent = MathEx.Finite(s.RangeExponent) ? MathEx.Clamp(s.RangeExponent, 0.01f, 8) : d.RangeExponent;
            s.MinImpactRange = MathEx.Finite(s.MinImpactRange) ? MathEx.Clamp(s.MinImpactRange, 0.0001f, 10000) : d.MinImpactRange;
            s.MaxImpactRange = MathEx.Finite(s.MaxImpactRange) ? MathEx.Clamp(s.MaxImpactRange, 0.0001f, 10000) : d.MaxImpactRange;

            if (s.ImpactResponseSpeed <= s.ImpactFadeSpeed)
            {
                s.ImpactResponseSpeed = d.ImpactResponseSpeed;
                s.ImpactFadeSpeed = d.ImpactFadeSpeed;
            }

            s.WaveTravelSeconds = MathEx.Finite(s.WaveTravelSeconds) ? MathEx.Clamp(s.WaveTravelSeconds, 0.001f, 30) : d.WaveTravelSeconds;
            s.MinImpactStrength = MathEx.Finite(s.MinImpactStrength) ? MathEx.Clamp(s.MinImpactStrength, 0, 8) : d.MinImpactStrength;
            s.MaxImpactStrength = MathEx.Finite(s.MaxImpactStrength) ? MathEx.Clamp(s.MaxImpactStrength, 0, 8) : d.MaxImpactStrength;
            s.DebrisAngularSpeed = MathEx.Finite(s.DebrisAngularSpeed) ? MathEx.Clamp(s.DebrisAngularSpeed, 0, 1000) : d.DebrisAngularSpeed;
            s.MaxOffsetAxisFraction = MathEx.Finite(s.MaxOffsetAxisFraction) ? MathEx.Clamp(s.MaxOffsetAxisFraction, 0, 1) : d.MaxOffsetAxisFraction;
            s.MaxCells = Math.Max(12, Math.Min(24000, s.MaxCells));
            s.MaxPendingArrivals = Math.Max(1, Math.Min(4000000, s.MaxPendingArrivals));
            s.MaxLiveHits = Math.Max(1, Math.Min(4096, s.MaxLiveHits));
            s.DrawBudget = Math.Max(1, Math.Min(100000, s.DrawBudget));
            s.MaxConcurrentBuilds = Math.Max(1, Math.Min(8, s.MaxConcurrentBuilds));
            s.MaxQueuedHits = Math.Max(1, Math.Min(65536, s.MaxQueuedHits));
            s.MaxDebrisParticles = Math.Max(1, Math.Min(1000000, s.MaxDebrisParticles));
            s.MaxDebrisBursts = Math.Max(1, Math.Min(1024, s.MaxDebrisBursts));
            if (double.IsNaN(s.SchedulingMilliseconds) || double.IsInfinity(s.SchedulingMilliseconds)) s.SchedulingMilliseconds = d.SchedulingMilliseconds;
            s.SchedulingMilliseconds = Math.Max(0, Math.Min(1000, s.SchedulingMilliseconds));
            s.MaxImpactRange = Math.Max(s.MinImpactRange, s.MaxImpactRange);
            s.MaxImpactStrength = Math.Max(s.MinImpactStrength, s.MaxImpactStrength);
            s.ShieldAnimInterval = Math.Max(1, s.ShieldAnimInterval);
            return s;
        }
    }

}

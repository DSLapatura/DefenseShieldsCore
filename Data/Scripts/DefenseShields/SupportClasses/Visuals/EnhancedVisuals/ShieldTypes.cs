using System;
using VRageMath;

namespace DSEnhancedVisuals
{
    public enum ShieldShape { Ellipsoid = 0, Octahedron = 1 }

    // Position and Offset are in metres in the shield's rigid local frame.
    public struct HexCell
    {
        public Vector3 Position;
        public Color CurrentColor;
        public float Offset;
        // Forward (-Z), Back (+Z), Left (-X), Right (+X), Up (+Y), Down (-Y).
        public int Direction;
    }

    // Resolved metre-space state. Config holds reference values; this object owns derived lengths.
    public sealed class ShieldParameters
    {
        public ShieldVisualConfig Config = new ShieldVisualConfig();
        public Vector3 Radii;
        public float Scale = 1;
        public bool IsResolved;
        public ShieldShape Shape { get { return Config.Shape; } set { Config.Shape = value; } }
        public bool UseProtectionGroups { get { return Config.UseProtectionGroups; } set { Config.UseProtectionGroups = value; } }
        public float HexSide;
        public float MinHexScale { get { return Config.MinHexScale; } set { Config.MinHexScale = value; } }
        public float Gap;
        public float SectorSeamScale { get { return Config.SectorSeamScale; } set { Config.SectorSeamScale = value; } }
        public Color BaseColor { get { return Config.BaseColor; } set { Config.BaseColor = value; } }
        public Color LowIntegrityColor { get { return Config.LowIntegrityColor; } set { Config.LowIntegrityColor = value; } }
        public Color HighIntegrityColor { get { return Config.HighIntegrityColor; } set { Config.HighIntegrityColor = value; } }
        public Color SideLowIntegrityColor { get { return Config.SideLowIntegrityColor; } set { Config.SideLowIntegrityColor = value; } }
        public int MaxCells { get { return Config.MaxCells; } set { Config.MaxCells = value; } }
        public int MaxPendingArrivals { get { return Config.MaxPendingArrivals; } set { Config.MaxPendingArrivals = value; } }
        public int MaxLiveHits { get { return Config.MaxLiveHits; } set { Config.MaxLiveHits = value; } }
        public float BreathPeriod { get { return Config.BreathPeriod; } set { Config.BreathPeriod = value; } }
        public float BreathDepth { get { return Config.BreathDepth; } set { Config.BreathDepth = value; } }
        public float BreathLift;
        public float HitLift;
        public float MaxOffset;
        public float RebuildFadeSeconds { get { return Config.RebuildFadeSeconds; } set { Config.RebuildFadeSeconds = value; } }
        public float MaxDrawDistance { get { return Config.MaxDrawDistance; } set { Config.MaxDrawDistance = value; } }
        public bool DrawFarSide { get { return Config.DrawFarSide; } set { Config.DrawFarSide = value; } }
        public bool FresnelEnabled { get { return Config.FresnelEnabled; } set { Config.FresnelEnabled = value; } }
        public float FresnelMinOpacity { get { return Config.FresnelMinOpacity; } set { Config.FresnelMinOpacity = value; } }
        public float FresnelPower { get { return Config.FresnelPower; } set { Config.FresnelPower = value; } }

        public int ShieldAnimInterval { get { return Config.ShieldAnimInterval; } set { Config.ShieldAnimInterval = value; } }

        public ShieldParameters()
        { Radii = Config.ReferenceRadii; HexSide = Config.HexSide; Gap = Config.Gap; HitLift = Config.HitLift; BreathLift = Config.BreathLift; MaxOffset = Config.MaxOffset; }

        public ShieldParameters Copy()
        {
            return new ShieldParameters { Config = Config.Copy(), Radii = Radii, Scale = Scale, IsResolved = IsResolved, HexSide = HexSide, Gap = Gap, HitLift = HitLift, BreathLift = BreathLift, MaxOffset = MaxOffset };
        }
        public static double Area(Vector3 r, ShieldShape shape)
        {
            double a = r.X, b = r.Y, c = r.Z;
            return shape == ShieldShape.Octahedron ? 4 * Math.Sqrt(a * a * b * b + b * b * c * c + c * c * a * a) :
                4 * Math.PI * Math.Pow((Math.Pow(a * b, 1.6075) + Math.Pow(b * c, 1.6075) + Math.Pow(c * a, 1.6075)) / 3, 1 / 1.6075);
        }
        public static ShieldParameters Resolve(ShieldVisualConfig config, Vector3 radii)
        {
            float scale = (float)Math.Sqrt(Area(radii, config.Shape) / Area(config.ReferenceRadii, config.Shape));
            float minAxis = Math.Min(radii.X, Math.Min(radii.Y, radii.Z));
            return new ShieldParameters { Config = config.Copy(), Radii = radii, Scale = scale, IsResolved = true,
                HexSide = Math.Min(config.HexSide * scale, minAxis * 0.5f), Gap = config.Gap * scale,
                HitLift = config.HitLift * scale, MaxOffset = Math.Min(config.MaxOffset * scale, minAxis * config.MaxOffsetAxisFraction) };
        }
        public ShieldParameters ForMesh(Vector3 radii, ShieldShape shape)
        {
            ShieldVisualConfig c = Config.Copy(); c.Shape = shape;
            if (IsResolved) return Resolve(c, radii);
            ShieldParameters result = Copy(); result.Radii = radii; result.Shape = shape; return result;
        }
        public void Validate()
        {
            Config = Config.Sanitize();
            if (!MathEx.Finite(HexSide) || HexSide <= 0) HexSide = Config.HexSide;
            if (!MathEx.Finite(Gap) || Gap < 0) Gap = 0;
            if (!MathEx.Finite(HitLift) || HitLift < 0) HitLift = 0;
            if (!MathEx.Finite(MaxOffset) || MaxOffset < 0) MaxOffset = 0;
        }
    }

    // One shared state per surface, also used by its pending generation. Colour is
    // evaluated at most seven times per change
    public sealed class ShieldColorState
    {
        public long Revision { get; private set; }
        public ShieldColorState Copy() { var result = new ShieldColorState(); result.CopyFrom(this); return result; }
        public void CopyFrom(ShieldColorState source)
        {
            BaseColor = source.BaseColor; Revision = source.Revision;
            Array.Copy(source.GroupColors, GroupColors, 6); Array.Copy(source.GroupTints, GroupTints, 6);
            Array.Copy(source._sides, _sides, 6); _integrity = source._integrity; _active = source._active; _dirty = source._dirty;
            _lastBase = source._lastBase; _lastLow = source._lastLow; _lastHigh = source._lastHigh; _lastSideLow = source._lastSideLow;
        }
        public Color BaseColor { get; private set; }
        public readonly Color[] GroupColors = new Color[6];
        public readonly Vector4[] GroupTints = new Vector4[6];
        private readonly float[] _sides = { 1, 1, 1, 1, 1, 1 };
        private float _integrity = 1;
        private bool _active, _dirty = true;
        private Color _lastBase, _lastLow, _lastHigh, _lastSideLow;

        public void SetIntegrity(float integrity, float[] sides)
        {
            if (!MathEx.Finite(integrity) || (sides != null && sides.Length != 6))
                return;
            if (sides != null) for (int i = 0; i < 6; i++) if (!MathEx.Finite(sides[i]))
                return;
            integrity = MathEx.Clamp(integrity, 0, 1);
            _dirty |= !_active || integrity != _integrity; _active = true; _integrity = integrity;
            for (int i = 0; i < 6; i++)
            {
                float value = sides == null ? 1 : MathEx.Clamp(sides[i], 0, 1);
                _dirty |= value != _sides[i]; _sides[i] = value;
            }
        }

        public void Refresh(ShieldParameters settings)
        {
            if (!_dirty && _lastBase == settings.BaseColor && _lastLow == settings.LowIntegrityColor &&
                _lastHigh == settings.HighIntegrityColor && _lastSideLow == settings.SideLowIntegrityColor) return;
            BaseColor = _active ? Color.Lerp(settings.LowIntegrityColor, settings.HighIntegrityColor, _integrity) : settings.BaseColor;
            for (int i = 0; i < 6; i++)
            {
                GroupColors[i] = _active ? Color.Lerp(settings.SideLowIntegrityColor, BaseColor, _sides[i]) : BaseColor;
                GroupTints[i] = GroupColors[i].ToVector4();
            }
            _lastBase = settings.BaseColor; _lastLow = settings.LowIntegrityColor; _lastHigh = settings.HighIntegrityColor;
            _lastSideLow = settings.SideLowIntegrityColor; _dirty = false; Revision++;
        }
    }

    public struct TileGeometry
    {
        public Vector3 Position, Normal, U, V;
        public Vector3 Q, NQ, UQ, VQ;
        public int Direction;
        public int Face;
        public float Side;
        public float PhaseSin, PhaseCos;
    }

    public struct HitEvent
    {
        public Vector3 SourceUnit;
        public Color Color;
        public float Strength, Range, Speed;
        public double Time;
    }

    public struct TileVisual
    {
        // Premultiplied layers: Idle includes switch scans; only hit emission bypasses Fresnel.
        public Vector4 Idle, Effect;
        public Vector4 Compose(float fresnel) { return Idle * fresnel + Effect; }
        public static Vector4 Premultiply(Vector3 rgb, float alpha)
        {
            return new Vector4(MathEx.Clamp(rgb.X, 0, 1) * alpha,
                MathEx.Clamp(rgb.Y, 0, 1) * alpha, MathEx.Clamp(rgb.Z, 0, 1) * alpha, alpha);
        }
        public static Color LogicalColor(Vector4 tint)
        {
            float a = tint.W;
            return a <= 0.000001f ? Color.Transparent : new Color(
                MathEx.Clamp(tint.X / a, 0, 1), MathEx.Clamp(tint.Y / a, 0, 1),
                MathEx.Clamp(tint.Z / a, 0, 1), MathEx.Clamp(a, 0, 1));
        }
    }

    public static class MathEx
    {
        public const float Root3 = 1.7320508075688772f;

        /// <summary>
        /// NaN check because Keen will fk up things
        /// </summary>
        public static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
        public static bool Finite(Vector3 v) { return Finite(v.X) && Finite(v.Y) && Finite(v.Z); }
        public static float Clamp(float f, float lo, float hi) { return Math.Max(lo, Math.Min(hi, f)); }
        public static float Smooth(float x) { x = Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        public static float Fresnel(Vector3 normal, Vector3 toCamera, float minimumOpacity, float power)
        {
            float lengthSquared = toCamera.LengthSquared();
            if (lengthSquared < 1e-12f) return 1;
            float cosine = Clamp(Math.Abs(Vector3.Dot(normal, toCamera)) / (float)Math.Sqrt(lengthSquared), 0, 1);
            return minimumOpacity + (1 - minimumOpacity) * (float)Math.Pow(1 - cosine, power);
        }
        public static Vector3 Unit(Vector3 p, Vector3 r)
        {
            Vector3 q = new Vector3(p.X / r.X, p.Y / r.Y, p.Z / r.Z);
            if (q.LengthSquared() < 1e-12f) return Vector3.Forward;
            return Vector3.Normalize(q);
        }
        public static Vector3 Surface(Vector3 q, Vector3 r, ShieldShape shape = ShieldShape.Ellipsoid)
        {
            if (shape == ShieldShape.Octahedron)
            {
                float sum = Math.Abs(q.X) + Math.Abs(q.Y) + Math.Abs(q.Z);
                if (sum < 1e-12f) q = Vector3.Forward; else q /= sum;
            }
            return new Vector3(q.X * r.X, q.Y * r.Y, q.Z * r.Z);
        }
        public static Vector3 Normal(Vector3 p, Vector3 r, ShieldShape shape = ShieldShape.Ellipsoid)
        {
            if (shape == ShieldShape.Octahedron)
            {
                Vector3 n = new Vector3(Math.Sign(p.X) / r.X, Math.Sign(p.Y) / r.Y, Math.Sign(p.Z) / r.Z);
                return n.LengthSquared() < 1e-12f ? Vector3.Forward : Vector3.Normalize(n);
            }
            return Vector3.Normalize(new Vector3(p.X / (r.X * r.X), p.Y / (r.Y * r.Y), p.Z / (r.Z * r.Z)));
        }
        public static float SupportRadius(Vector3 r, Vector3 direction, ShieldShape shape)
        {
            Vector3 v = new Vector3(direction.X * r.X, direction.Y * r.Y, direction.Z * r.Z);
            return shape == ShieldShape.Octahedron ? Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z))) : v.Length();
        }
        public static bool Contains(Vector3 p, Vector3 r, ShieldShape shape)
        {
            Vector3 q = new Vector3(p.X / r.X, p.Y / r.Y, p.Z / r.Z);
            return shape == ShieldShape.Octahedron ? Math.Abs(q.X) + Math.Abs(q.Y) + Math.Abs(q.Z) <= 1 : q.LengthSquared() <= 1;
        }
        public static bool RaySurface(Vector3D origin, Vector3D direction, Vector3 radii, ShieldShape shape, out Vector3 point)
        {
            point = Vector3.Zero;
            Vector3D p = new Vector3D(origin.X / radii.X, origin.Y / radii.Y, origin.Z / radii.Z);
            Vector3D d = new Vector3D(direction.X / radii.X, direction.Y / radii.Y, direction.Z / radii.Z);
            if (d.LengthSquared() < 1e-24) return false;
            double distance;
            if (shape == ShieldShape.Octahedron)
            {
                double enter = double.NegativeInfinity, exit = double.PositiveInfinity;
                for (int face = 0; face < 8; face++)
                {
                    double sx = (face & 1) == 0 ? -1 : 1, sy = (face & 2) == 0 ? -1 : 1, sz = (face & 4) == 0 ? -1 : 1;
                    double value = sx * p.X + sy * p.Y + sz * p.Z, rate = sx * d.X + sy * d.Y + sz * d.Z;
                    if (Math.Abs(rate) < 1e-14) { if (value > 1 + 1e-12) return false; continue; }
                    double t = (1 - value) / rate;
                    if (rate < 0) enter = Math.Max(enter, t); else exit = Math.Min(exit, t);
                    if (enter > exit + 1e-10) return false;
                }
                distance = enter >= 0 ? enter : exit;
            }
            else
            {
                double a = d.LengthSquared(), b = 2 * Vector3D.Dot(p, d), c = p.LengthSquared() - 1;
                double discriminant = b * b - 4 * a * c;
                if (discriminant < 0) return false;
                distance = (-b - Math.Sqrt(discriminant)) / (2 * a);
                if (distance < 0) distance = (-b + Math.Sqrt(discriminant)) / (2 * a);
            }
            if (distance < 0 || double.IsInfinity(distance) || double.IsNaN(distance)) return false;
            point = (Vector3)(origin + direction * distance); return Finite(point);
        }
        public static int Direction(Vector3 q)
        {
            float x = Math.Abs(q.X), y = Math.Abs(q.Y), z = Math.Abs(q.Z);
            if (z >= x && z >= y) return q.Z < 0 ? 0 : 1;
            if (x >= y) return q.X < 0 ? 2 : 3;
            return q.Y >= 0 ? 4 : 5;
        }

        /// <summary>
        /// quick hash for simple random calculations
        /// </summary>
        public static uint Hash(uint x)
        {
            unchecked { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; return x ^ (x >> 16); }
        }
        public static float Random(uint seed) { return (Hash(seed) & 0x00ffffffU) / 16777216f; }
        public static Vector3 RandomDirection(uint seed)
        {
            float z = Random(seed) * 2 - 1, a = Random(seed + 901U) * MathHelper.TwoPi;
            float s = (float)Math.Sqrt(Math.Max(0, 1 - z * z));
            return new Vector3(s * (float)Math.Cos(a), s * (float)Math.Sin(a), z);
        }
        public static bool ValidateFrame(MatrixD m)
        {
            if (!m.IsValid() || Math.Abs(m.Right.LengthSquared() - 1) > 0.001 ||
                Math.Abs(m.Up.LengthSquared() - 1) > 0.001 || Math.Abs(m.Backward.LengthSquared() - 1) > 0.001 ||
                Math.Abs(Vector3D.Dot(m.Right, m.Up)) > 0.001 || Math.Abs(Vector3D.Dot(m.Right, m.Backward)) > 0.001 ||
                Math.Abs(Vector3D.Dot(m.Up, m.Backward)) > 0.001 || Vector3D.Dot(Vector3D.Cross(m.Right, m.Up), m.Backward) < 0.999)
                return false;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using VRage.Utils;
using VRageMath;

namespace DSEnhancedVisuals
{
    public sealed class FaceSwitch
    {
        private float _from = 1, _to = 1, _duration;
        private double _start;
        private Vector3 _axis = Vector3.Forward;
        private float _min, _span = 1;
        public float Value(Vector3 p, double now)
        {
            if (_duration <= 0) return _to;
            float rank = MathEx.Clamp((Vector3.Dot(p, _axis) - _min) / _span, 0, 1);
            float progress = (float)((now - _start) / _duration);
            float blend = MathEx.Smooth((progress - rank * 0.82f) / 0.18f);
            return _from + (_to - _from) * blend;
        }
        public void Set(bool enabled, Vector3 start, Vector3 radii, float duration, double now, ShieldShape shape = ShieldShape.Ellipsoid)
        {
            // Reversing the same scan is handled by the per-cell continuity correction below.
            _from = enabled ? 0 : 1; _to = enabled ? 1 : 0;
            _start = now; _duration = duration;
            _axis = -MathEx.Normal(MathEx.Surface(MathEx.Unit(start, radii), radii, shape), radii, shape);
            float h = MathEx.SupportRadius(radii, _axis, shape);
            _min = -h; _span = Math.Max(1e-12f, h * 2);
        }
    }

    public struct Response
    {
        public Vector4 Slow, Fast;
    }
    public struct Arrival
    {
        public int Cell;
        public long Tick;
        public Vector4 Slow, Fast;
    }

    public sealed class ShieldGeneration
    {
        public float SlowRate = 5, FastRate = 22;
        public const float ResponseTail = 2.6f;
        // Normalises exp(-5t)-exp(-22t) to approximately unit peak.
        private const float KernelScale = 2.001f;
        private const int WheelSize = 256;
        public readonly ShieldMesh Mesh;
        public readonly HexCell[] Cells;
        public readonly Response[] Responses;
        public readonly TileVisual[] Visuals;
        public readonly FaceSwitch[] Faces = new FaceSwitch[6];
        private readonly List<Arrival>[] _wheel = new List<Arrival>[WheelSize];
        private readonly Dictionary<long, int>[] _arrivalIndex = new Dictionary<long, int>[WheelSize];
        private readonly SurfaceSearch _search;
        private readonly float[] _faceCorrection;
        private readonly double[] _correctionStart;
        private ShieldParameters _settings;
        public ShieldParameters Parameters { get { return _settings; } }
        public void ApplySettings(ShieldParameters settings)
        {
            _settings = settings;
            _settings.HexSide = Mesh.Side; _settings.Gap = Mesh.Pitch - MathEx.Root3 * Mesh.Side;
            SlowRate = settings.Config.ImpactFadeSpeed; FastRate = settings.Config.ImpactResponseSpeed;
        }
        private readonly ShieldColorState _colors;
        private long _lastTick;
        private double _lastTime;
        public int Pending { get; private set; }
        public int DroppedHits { get; private set; }

        public ShieldGeneration(ShieldMesh mesh, ShieldParameters settings, double now, ShieldColorState colors = null)
        {
            Mesh = mesh; _settings = settings; _colors = colors ?? new ShieldColorState(); _colors.Refresh(settings);
            SlowRate = settings.Config.ImpactFadeSpeed; FastRate = settings.Config.ImpactResponseSpeed;

            Cells = new HexCell[mesh.Tiles.Length]; Responses = new Response[Cells.Length]; Visuals = new TileVisual[Cells.Length];
            _faceCorrection = new float[Cells.Length]; _correctionStart = new double[6];
            for (int i = 0; i < Cells.Length; i++) Cells[i] = new HexCell { Position = mesh.Tiles[i].Position, Direction = mesh.Tiles[i].Direction, CurrentColor = _colors.GroupColors[mesh.SwitchGroups[i]] };
            for (int i = 0; i < 6; i++) Faces[i] = new FaceSwitch();
            _search = new SurfaceSearch(mesh); _lastTick = (long)Math.Floor(now * 60); _lastTime = now;
        }

        public void Switch(int direction, bool enabled, Vector3 start, float duration, double now)
        {
            for (int d = 0; d < 6; d++)
            {
                if (direction >= 0 && d != direction) continue;
                // Preserve each tile's current value, including an earlier correction.
                for (int i = 0; i < Cells.Length; i++) if (Mesh.SwitchGroups[i] == d)
                    _faceCorrection[i] = FaceLevel(i, now);
                Faces[d].Set(enabled, start, Mesh.Radii, duration, now, Mesh.Shape);
                _correctionStart[d] = now;
                for (int i = 0; i < Cells.Length; i++) if (Mesh.SwitchGroups[i] == d)
                    _faceCorrection[i] = duration <= 0 ? 0 : _faceCorrection[i] - Faces[d].Value(Cells[i].Position, now);
            }
        }

        private float FaceLevel(int i, double now)
        {
            int d = Mesh.SwitchGroups[i];
            float c = 1 - MathEx.Smooth((float)((now - _correctionStart[d]) / 0.12));
            return MathEx.Clamp(Faces[d].Value(Cells[i].Position, now) + _faceCorrection[i] * c, 0, 1);
        }

        public Vector4 RenderTint(int i, Vector3 cameraLocal)
        {
            TileGeometry tile = Mesh.Tiles[i];
            float factor = _settings.FresnelEnabled ? MathEx.Fresnel(tile.Normal,
                cameraLocal - Cells[i].Position - tile.Normal * Cells[i].Offset,
                _settings.FresnelMinOpacity, _settings.FresnelPower) : 1;
            return Visuals[i].Compose(factor);
        }

        public void ResetEffects(double now)
        {
            Array.Clear(Responses, 0, Responses.Length);
            for (int i = 0; i < WheelSize; i++) { _wheel[i] = null; _arrivalIndex[i] = null; }
            Pending = 0; _lastTime = now; _lastTick = (long)Math.Floor(now * 60 + 0.000001);
        }

        public bool AddHit(HitEvent hit, double now)
        {
            _search.Run(hit.SourceUnit, hit.Range);
            int future = 0;
            for (int j = 0; j < _search.Reached.Count; j++)
            {
                int cell = _search.Reached[j]; double due = hit.Time + _search.Distance[cell] / hit.Speed;
                if (due <= now) continue;
                long tick = (long)Math.Ceiling(due * 60);
                Dictionary<long, int> map = _arrivalIndex[(int)(tick & (WheelSize - 1))];
                if (map == null || !map.ContainsKey((tick << 15) + cell)) future++;
            }
            if (Pending + future > _settings.MaxPendingArrivals) { DroppedHits++; return false; }
            Vector4 tint = hit.Color.ToVector4();
            for (int j = 0; j < _search.Reached.Count; j++)
            {
                int i = _search.Reached[j]; float d = _search.Distance[i];
                float edge = 1 - MathEx.Smooth((d / hit.Range - 0.82f) / 0.18f);
                float gain = hit.Strength * tint.W * edge * (1 - 0.45f * d / hit.Range) * KernelScale;
                Vector4 energy = new Vector4(tint.X * gain, tint.Y * gain, tint.Z * gain, gain);
                double due = hit.Time + d / hit.Speed;
                if (due <= now) Inject(i, energy, now - due);
                else
                {
                    // ceil avoids dispatching an event earlier than its continuous arrival time.
                    long tick = (long)Math.Ceiling(due * 60);
                    int slot = (int)(tick & (WheelSize - 1));
                    if (_wheel[slot] == null) { _wheel[slot] = new List<Arrival>(); _arrivalIndex[slot] = new Dictionary<long, int>(); }
                    // Merge cell/tick arrivals. Align both exponentials to the bucket time,
                    // preserving the exact sub-tick age instead of quantising pulse phase.
                    double age = tick / 60.0 - due;
                    Vector4 slow = energy * (float)Math.Exp(-SlowRate * age), fast = energy * (float)Math.Exp(-FastRate * age);
                    long key = (tick << 15) + i; int at;
                    if (_arrivalIndex[slot].TryGetValue(key, out at))
                    {
                        Arrival old = _wheel[slot][at]; old.Slow += slow; old.Fast += fast; _wheel[slot][at] = old;
                    }
                    else
                    {
                        _arrivalIndex[slot].Add(key, _wheel[slot].Count);
                        _wheel[slot].Add(new Arrival { Cell = i, Tick = tick, Slow = slow, Fast = fast }); Pending++;
                    }
                }
            }
            return true;
        }

        private void Inject(int i, Vector4 e, double age)
        {
            if (age > ResponseTail) return;
            Response r = Responses[i];
            r.Slow += e * (float)Math.Exp(-SlowRate * age);
            r.Fast += e * (float)Math.Exp(-FastRate * age);
            Responses[i] = r;
        }

        public void Update(double now)
        {
            double dt = Math.Max(0, now - _lastTime);
            float slow = (float)Math.Exp(-SlowRate * dt), fast = (float)Math.Exp(-FastRate * dt);
            for (int i = 0; i < Responses.Length; i++)
            {
                Response r = Responses[i]; r.Slow *= slow; r.Fast *= fast;
                if (r.Slow.W < 0.00001f) { r.Slow = Vector4.Zero; r.Fast = Vector4.Zero; }
                Responses[i] = r;
            }
            long tick = (long)Math.Floor(now * 60 + 0.000001);
            long first = Math.Max(_lastTick + 1, tick - WheelSize + 1);
            for (long t = first; t <= tick; t++)
            {
                int slot = (int)(t & (WheelSize - 1));
                List<Arrival> list = _wheel[slot]; if (list == null) continue;
                for (int j = list.Count - 1; j >= 0; j--)
                {
                    Arrival a = list[j]; if (a.Tick > tick) continue;
                    double age = now - a.Tick / 60.0;
                    if (age <= ResponseTail)
                    {
                        Response r = Responses[a.Cell];
                        r.Slow += a.Slow * (float)Math.Exp(-SlowRate * age); r.Fast += a.Fast * (float)Math.Exp(-FastRate * age);
                        Responses[a.Cell] = r;
                    }
                    _arrivalIndex[slot].Remove((a.Tick << 15) + a.Cell);
                    int last = list.Count - 1;
                    if (j != last) { list[j] = list[last]; Arrival moved = list[j]; _arrivalIndex[slot][(moved.Tick << 15) + moved.Cell] = j; }
                    list.RemoveAt(last); Pending--;
                }
                // Do not retain arbitrarily large bucket capacities after a burst has ended.
                if (list.Count == 0 && list.Capacity > 2048) { _wheel[slot] = null; _arrivalIndex[slot] = null; }
            }
            _lastTick = tick; _lastTime = now;
            float angle = (float)(now * MathHelper.TwoPi / _settings.BreathPeriod);
            float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle);
            _colors.Refresh(_settings);
            if (DefenseShields.Session.Instance.Tick % _settings.ShieldAnimInterval == 0)
            {
                for (int i = 0; i < Cells.Length; i++)
                {
                    TileGeometry g = Mesh.Tiles[i];
                    Vector4 basis = _colors.GroupTints[Mesh.SwitchGroups[i]];
                    float current = (sin * g.PhaseCos + cos * g.PhaseSin);

                    float breathe = 1 + _settings.BreathDepth * current;
                    float offset = _settings.BreathLift * current;

                    float on = FaceLevel(i, now);
                    Vector4 e = Vector4.Max(Vector4.Zero, Responses[i].Slow - Responses[i].Fast);
                    float energy = MathEx.Clamp(e.W, 0, 8);
                    float mix = energy / (1 + energy);
                    Vector3 hitColor = e.W > 0.00001f ? new Vector3(e.X, e.Y, e.Z) / e.W : Vector3.Zero;
                    Vector4 idle = TileVisual.Premultiply(new Vector3(basis.X, basis.Y, basis.Z) * breathe, MathEx.Clamp(basis.W * breathe * on, 0, 1));
                    Vector4 hit = TileVisual.Premultiply(hitColor * breathe, MathEx.Clamp(mix * 0.65f * on, 0, 1));
                    // Opening/closing multiplies the ambient layer, so it uses the same Fresnel.
                    // Only the independent impact emission bypasses the camera-angle factor.
                    Visuals[i] = new TileVisual { Idle = idle, Effect = hit };
                    Cells[i].CurrentColor = TileVisual.LogicalColor(Visuals[i].Compose(1));

                    if (_settings.HitLift > 0) Cells[i].Offset = (offset + MathEx.Clamp(energy * _settings.HitLift, 0, _settings.MaxOffset)) * on;
                    else Cells[i].Offset = (offset + MathEx.Clamp(energy * _settings.HitLift, -_settings.MaxOffset, 0)) * on;
                }
            }
        }
    }

    public struct FlyingTile
    {
        public double ReleasedAt;
        public Vector3D Origin;
        public Vector3 Velocity, U, V, Axis;
        public float AngularSpeed, Side, Brightness;
        public Color Color;
        public MyStringId? Material;
        public Vector3D PositionAt(double now) { return Origin + (Vector3D)Velocity * Math.Max(0, now - ReleasedAt); }
    }
}

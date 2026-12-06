using System;
using System.Collections.Generic;
using System.Diagnostics;
using Sandbox.ModAPI;
using VRage.ModAPI;
using VRageMath;

namespace DSEnhancedVisuals
{
    public sealed class BuildJob
    {
        public int Version;
        public ShieldParameters Settings;
        public ShieldMesh Mesh;
        public string Error;
        public volatile bool Done;
        public void Run()
        {
            try { Mesh = ShieldMesh.Build(Settings); if (Mesh == null) Error = "Mesh construction failed."; }
            catch (Exception e) { Error = e.Message; }
            finally { Done = true; }
        }
    }

    public sealed class ShieldRegistry
    {
        private readonly Dictionary<long, ShieldSurface> _byId = new Dictionary<long, ShieldSurface>();
        public readonly List<ShieldSurface> Ordered = new List<ShieldSurface>();
        public int Count { get { return _byId.Count; } }
        public void Add(long id, ShieldSurface shield) { _byId.Add(id, shield); Ordered.Add(shield); }
        public bool TryGetValue(long id, out ShieldSurface shield) { return _byId.TryGetValue(id, out shield); }
        public bool Exists(long id) { ShieldSurface s; return _byId.TryGetValue(id, out s) && !s.Removed; }
        public bool Remove(long id)
        {
            ShieldSurface shield;
            if (!_byId.TryGetValue(id, out shield)) return false;
            _byId.Remove(id); Ordered.Remove(shield); shield.Dispose(); return true;
        }
        public void Clear()
        {
            for (int i = 0; i < Ordered.Count; i++) Ordered[i].Dispose();
            Ordered.Clear(); _byId.Clear();
        }
    }

    public sealed class ShieldSurface
    {
        public readonly long Id;
        public ShieldParameters Settings { get; private set; }
        public float MaxShieldHp { get; private set; }
        public readonly ShieldColorState Colors = new ShieldColorState();
        private DetectionFrame _frame;
        public DetectionFrame Frame { get { return _frame; } }
        public float IdleOpacity = 1, ImpactOpacity = 1;
        public string Error;
        public bool Removed { get; private set; }
        public bool Destroyed { get; private set; }
        public int Drawn, DroppedHits;
        public double LastImpactTime { get; private set; } = double.NegativeInfinity;
        public ShieldAnimationFrame Current { get { return Removed || _front.Mesh == null ? null : _front; } }
        public bool AnimationPending { get { return _animationJob != null; } }
        public bool FrameReady { get { return Current != null && _publishedEpoch == _epoch; } }
        private ShieldAnimationFrame _front = new ShieldAnimationFrame(), _back = new ShieldAnimationFrame();
        private ShieldAnimationState _animation;
        private AnimationJob _animationJob;
        private List<AnimationCommand> _commands = new List<AnimationCommand>(), _spareCommands;
        private readonly List<double> _hitExpirations = new List<double>();
        private readonly bool[] _faceOn = { true, true, true, true, true, true };
        private BuildJob _job;
        private int _version = 1, _admissionDrops;
        private long _epoch = 1, _publishedEpoch;
        private bool _hasMesh;
        private double _now, _requestedTime = double.NegativeInfinity;
        private readonly Action<BuildJob> _schedule;
        private readonly Action<AnimationJob> _scheduleAnimation;

        public ShieldSurface(long id, ShieldParameters settings, MatrixD matrix, MatrixD inverse, double now,
            Action<BuildJob> schedule = null, Action<AnimationJob> animationScheduler = null)
        {
            _frame = new DetectionFrame(matrix, inverse);
            settings = settings.Copy(); settings.Radii = _frame.Radii;
            Id = id; Settings = settings; _now = now; _schedule = schedule; _scheduleAnimation = animationScheduler;
            Colors.Refresh(Settings); _animation = new ShieldAnimationState(Settings, Colors, now);
            StartBuild();
        }

        private void Append(AnimationCommand command)
        {
            int last = _commands.Count - 1;
            if (last >= 0 && _commands[last].Kind == command.Kind &&
                (command.Kind == AnimationCommandKind.Colors || command.Kind == AnimationCommandKind.Configure))
                _commands[last] = command;
            else _commands.Add(command);
        }

        private void StartBuild()
        {
            if (_job != null || Removed) return;
            BuildJob job = new BuildJob { Version = _version, Settings = Settings.Copy() };
            _job = job;
            if (_schedule != null) _schedule(job); else MyAPIGateway.Parallel.Start(job.Run);
        }

        public void SetDetection(MatrixD matrix, MatrixD inverse)
        {
            DetectionFrame next = new DetectionFrame(matrix, inverse);
            if (!next.IsValid || Removed) return;
            _frame = next;
            if (!DetectionFrame.Near(next.Radii, Settings.Radii)) Resize(next.Radii);
        }

        public void Configure(ShieldParameters settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            bool sameGeometry = DetectionFrame.Near(Settings.Radii, settings.Radii) && Settings.Shape == settings.Shape &&
                Math.Abs(Settings.HexSide - settings.HexSide) < 0.00001f && Math.Abs(Settings.Gap - settings.Gap) < 0.00001f &&
                Settings.MinHexScale == settings.MinHexScale && Settings.SectorSeamScale == settings.SectorSeamScale &&
                Settings.UseProtectionGroups == settings.UseProtectionGroups && Settings.MaxCells == settings.MaxCells;
            Settings = settings.Copy(); Colors.Refresh(Settings);
            if (!sameGeometry) { _version++; Error = null; }
            Append(new AnimationCommand { Kind = AnimationCommandKind.Configure, Version = _version, Settings = Settings.Copy(), Colors = Colors.Copy() });
            if (!sameGeometry) StartBuild();
        }

        public void ApplyFrame(DetectionFrame frame) { _frame = frame; }

        public void SetIntegrity(float integrity, float[] sides = null)
        {
            long revision = Colors.Revision; Colors.SetIntegrity(integrity, sides); Colors.Refresh(Settings);
            if (Colors.Revision != revision) Append(new AnimationCommand { Kind = AnimationCommandKind.Colors, Colors = Colors.Copy() });
        }

        public void SetMaxShieldHp(float hp)
        { if (MathEx.Finite(hp) && hp > 0) MaxShieldHp = hp; }

        public bool CalculateImpact(float damage, out float range, out float strength, out float speed)
        {
            range = strength = speed = 0; ShieldParameters p = Current == null ? Settings : Current.Parameters; ShieldVisualConfig c = p.Config;
            if (!MathEx.Finite(damage) || damage <= 0 || damage < c.DamageThreshold || MaxShieldHp <= 0) return false;

            float finalDamage;
            float threshold;
            float fullImpact;

            if (c.RelativeDamage)
            {
                finalDamage = damage / MaxShieldHp;
                threshold = c.DamageThreshold / 100;
                fullImpact = c.DamageForFullImpact / 100;
            }
            else
            {
                finalDamage = damage;
                threshold = c.DamageThreshold;
                fullImpact = c.DamageForFullImpact;
            }

            if (finalDamage < threshold) return false;
            float weight = (float)Math.Pow(MathEx.Clamp(finalDamage / fullImpact, 0, 1), c.RangeExponent);

            float max = c.MaxImpactRange * p.Scale;
            float min = Math.Min(max, Math.Max(c.MinImpactRange * p.Scale, 2 * p.HexSide));
            range = min + (max - min) * weight;
            strength = c.MinImpactStrength + (c.MaxImpactStrength - c.MinImpactStrength) * weight;
            speed = range / c.WaveTravelSeconds;
            return MathEx.Finite(range) && range > 0 && MathEx.Finite(speed) && speed > 0;
        }

        public bool HitWorld(Vector3D point, float strength, Color color, float range, float speed, double now)
        {
            if (!point.IsValid()) return false;
            Vector3 q = _frame.UnitPoint(point);
            Vector3 r = Current == null ? Settings.Radii : Current.Mesh.Radii;
            return Hit(new Vector3(q.X * r.X, q.Y * r.Y, q.Z * r.Z), strength, color, range, speed, now);
        }

        public void SwitchWorld(int direction, bool on, Vector3D point, float duration, double now)
        {
            Vector3 q = _frame.UnitPoint(point); Vector3 r = Current == null ? Settings.Radii : Current.Mesh.Radii;
            Switch(direction, on, new Vector3(q.X * r.X, q.Y * r.Y, q.Z * r.Z), duration, now);
        }

        public void Resize(Vector3 radii)
        {
            if (!MathEx.Finite(radii) || radii.X <= 0 || radii.Y <= 0 || radii.Z <= 0 || Removed) return;
            if (DetectionFrame.Near(radii, Settings.Radii) && Error == null) return;
            Configure(Settings.ForMesh(radii, Settings.Shape));
        }

        public void SetMinHexSide(float minimumSide)
        {
            if (!MathEx.Finite(minimumSide)) return;
            float ratio = MathEx.Clamp(minimumSide / Settings.HexSide, 0.5f, 1);
            if (ratio == Settings.MinHexScale && Error == null) return;
            ShieldParameters trial = Settings.Copy(); trial.MinHexScale = ratio; Configure(trial);
        }

        public void SetShape(ShieldShape shape)
        {
            if (shape != ShieldShape.Ellipsoid && shape != ShieldShape.Octahedron) return;
            if (shape == Settings.Shape && Error == null) return;
            Configure(Settings.ForMesh(Settings.Radii, shape));
        }

        public void SetFresnel(bool enabled, float minimumOpacity, float power)
        {
            if (!MathEx.Finite(minimumOpacity) || !MathEx.Finite(power)) return;
            ShieldParameters trial = Settings.Copy(); trial.FresnelEnabled = enabled;
            trial.FresnelMinOpacity = MathEx.Clamp(minimumOpacity, 0, 1); trial.FresnelPower = MathEx.Clamp(power, 0.001f, 16);
            Configure(trial);
        }

        public void SetSeamGap(float metres)
        {
            if (!MathEx.Finite(metres)) return;
            float scale = MathEx.Clamp(metres / Settings.HexSide, 0, 1);
            if (scale == Settings.SectorSeamScale && Error == null) return;
            ShieldParameters trial = Settings.Copy(); trial.SectorSeamScale = scale; Configure(trial);
        }

        public void Switch(int direction, bool on, Vector3 start, float duration, double now)
        {
            if (Removed || direction < -1 || direction > 5 || !MathEx.Finite(start) || !MathEx.Finite(duration) || duration < 0) return;
            if (on) Destroyed = false;
            Vector3 unit = MathEx.Unit(start, Current == null ? Settings.Radii : Current.Mesh.Radii);
            for (int d = 0; d < 6; d++) if (direction < 0 || direction == d)
                {
                    if (_faceOn[d] == on && duration > 0) continue;
                    _faceOn[d] = on;
                    Append(new AnimationCommand { Kind = AnimationCommandKind.Switch, Direction = d, Enabled = on, SourceUnit = unit, Duration = duration, Time = now });
                }
        }

        private void ExpireAdmissions(double now)
        { for (int i = _hitExpirations.Count - 1; i >= 0; i--) if (now > _hitExpirations[i]) _hitExpirations.RemoveAt(i); }

        public bool Hit(Vector3 localPoint, float strength, Color color, float range, float speed, double now)
        {
            if (Destroyed || Removed || !MathEx.Finite(localPoint) || !MathEx.Finite(strength) || strength <= 0 ||
                !MathEx.Finite(range) || range <= 0 || !MathEx.Finite(speed) || speed <= 0 || color.A == 0 || range / speed > 30) return false;
            ExpireAdmissions(Math.Max(_now, now));
            if (_hitExpirations.Count >= Settings.MaxLiveHits) { _admissionDrops++; DroppedHits++; return false; }
            Vector3 radii = Current == null ? Settings.Radii : Current.Mesh.Radii;
            HitEvent hit = new HitEvent
            {
                SourceUnit = MathEx.Unit(localPoint, radii),
                Time = now,
                Strength = Math.Min(strength, 8),
                Color = color,
                Range = range,
                Speed = speed
            };
            _hitExpirations.Add(now + range / speed + ShieldGeneration.ResponseTail);
            Append(new AnimationCommand { Kind = AnimationCommandKind.Hit, Hit = hit }); LastImpactTime = now; return true;
        }

        // Freeze the last published, visible state. Never wait for or mutate a worker.
        public DebrisSnapshot CaptureDebris(double now)
        {
            ShieldAnimationFrame current = Current;
            if (Removed || Destroyed || !FrameReady) return new DebrisSnapshot(new DebrisTile[0], Settings.MaxDrawDistance);
            DetectionFrame frame = _frame.ForMesh(current.Mesh.Radii);
            int count = 0;
            for (int i = 0; i < current.Cells.Length; i++) if (current.Cells[i].CurrentColor.A > 0) count++;
            DebrisTile[] tiles = new DebrisTile[count]; int at = 0;
            for (int i = 0; i < current.Cells.Length; i++)
            {
                if (current.Cells[i].CurrentColor.A == 0) continue;
                TileGeometry tile = current.Mesh.Tiles[i]; Vector3D position; Vector3 u, v, normal;
                frame.Tile(tile, current.Cells[i].Offset, out position, out u, out v, out normal);
                tiles[at++] = new DebrisTile { Side = tile.Side, Color = current.Cells[i].CurrentColor, Position = position, U = u, V = v };
            }
            return new DebrisSnapshot(tiles, Settings.MaxDrawDistance, current.Parameters.Scale, Settings.Config.DebrisAngularSpeed);
        }

        public void Destroy(double now)
        {
            if (Removed || Destroyed) return;
            Destroyed = true; _epoch++; _hitExpirations.Clear();
            for (int i = _commands.Count - 1; i >= 0; i--)
                if (_commands[i].Kind == AnimationCommandKind.Hit || _commands[i].Kind == AnimationCommandKind.Switch) _commands.RemoveAt(i);
            for (int d = 0; d < 6; d++) _faceOn[d] = false;
            Append(new AnimationCommand { Kind = AnimationCommandKind.Destroy, Time = now });
            // Inline test schedulers may finish here; production schedules without blocking.
            Kick(now, Settings.Config.SchedulingMilliseconds); Collect();
        }

        public void Dispose()
        {
            if (Removed) return;
            Removed = true; _epoch++; _version++;
            if (_animationJob != null) _animationJob.Cancelled = true;
            _animationJob = null; _animation = null; _spareCommands = null;
            _job = null; _commands.Clear(); _hitExpirations.Clear();
            _front = new ShieldAnimationFrame(); _back = null; Drawn = 0;
        }

        private void Collect()
        {
            AnimationJob completed = _animationJob; if (completed == null || !completed.Done) return;
            _animationJob = null;
            if (completed.Error != null)
            {
                Error = completed.Error;
                if (!completed.Started && !Removed) _commands.InsertRange(0, completed.Commands);
            }
            ShieldAnimationFrame result = completed.Output;
            bool validMesh = result.Mesh == _front.Mesh || result.Version == _version;
            if (!Removed && completed.Error == null && !completed.Cancelled && completed.Epoch == _epoch &&
                result.Time >= _front.Time && validMesh)
            { ShieldAnimationFrame old = _front; _front = result; _back = old; _publishedEpoch = _epoch; }
            else _back = result;
            _spareCommands = completed.Commands; _spareCommands.Clear();
            DroppedHits = _admissionDrops + _front.DroppedHits;
        }

        private void Kick(double now, double milliseconds)
        {
            if (Removed || !_hasMesh || _animationJob != null) return;
            if (Destroyed && _front.Destroyed && !_front.Rebuilding && _commands.Count == 0) return;
            if (now <= _requestedTime && _commands.Count == 0 && _front.WaitingHits == 0) return;
            List<AnimationCommand> input = _commands; _commands = _spareCommands ?? new List<AnimationCommand>(); _spareCommands = null;
            var job = new AnimationJob(_animation, input, _back ?? new ShieldAnimationFrame(), _epoch, now, Math.Max(0, milliseconds));
            _back = null; _animationJob = job; _requestedTime = now;
            try { if (_scheduleAnimation != null) _scheduleAnimation(job); else MyAPIGateway.Parallel.Start(job.Run); }
            catch (Exception e) { job.Error = e.Message; job.Done = true; }
        }

        public void Update(double now, double schedulingMilliseconds = 6)
        {
            if (Removed || double.IsNaN(now) || double.IsInfinity(now) || now < _now) return;
            _now = now; ExpireAdmissions(now); Collect();
            if (_job != null && _job.Done)
            {
                BuildJob completed = _job; _job = null;
                if (completed.Version != _version) StartBuild();
                else if (completed.Error != null) Error = completed.Error;
                else
                {
                    _hasMesh = true;
                    Append(new AnimationCommand { Kind = AnimationCommandKind.Mesh, Version = completed.Version, Mesh = completed.Mesh, Time = now });
                }
            }
            Kick(now, schedulingMilliseconds); Collect();
        }

        public void Draw(IMyCamera camera, double now, ref int budget)
        {
            Drawn = 0; if (!FrameReady || Removed || Destroyed || budget <= 0) return;
            float radius = Math.Max(Current.Mesh.Radii.X, Math.Max(Current.Mesh.Radii.Y, Current.Mesh.Radii.Z)) + Current.Parameters.MaxOffset + Current.Mesh.Side;
            DetectionFrame frame = _frame.ForMesh(Current.Mesh.Radii);
            if (Vector3D.DistanceSquared(camera.Position, frame.Center) > Math.Pow(Settings.MaxDrawDistance + radius, 2)) return;
            BoundingSphereD sphere = new BoundingSphereD(frame.Center, radius);
            if (!camera.IsInFrustum(ref sphere)) return;
            Vector3 cameraUnit = frame.UnitPoint(camera.Position);
            bool inside = MathEx.Contains(cameraUnit, Vector3.One, Current.Mesh.Shape);
            float fade = MathEx.Smooth((float)((now - Current.FadeInStart) / Math.Max(0.001, Settings.RebuildFadeSeconds)));
            if (Current.FadeOutStart >= 0) fade *= 1 - MathEx.Smooth((float)((now - Current.FadeOutStart) / Math.Max(0.001, Settings.RebuildFadeSeconds)));
            for (int i = 0; i < Current.Cells.Length && budget > 0; i++)
            {
                HexCell cell = Current.Cells[i]; if (cell.CurrentColor.A < 1 || fade < 0.001f) continue;
                TileGeometry tile = Current.Mesh.Tiles[i];
                Vector3D p; Vector3 u, v, normal;
                frame.Tile(tile, cell.Offset, out p, out u, out v, out normal);
                Vector3 toCamera = (Vector3)(camera.Position - p);
                if (!Settings.DrawFarSide && !inside && Vector3.Dot(toCamera, normal) <= 0) continue;
                BoundingSphereD tileSphere = new BoundingSphereD(p, tile.Side * 1.05f);
                if (!camera.IsInFrustum(ref tileSphere)) continue;
                float fresnel = Settings.FresnelEnabled ? MathEx.Fresnel(normal, toCamera, Settings.FresnelMinOpacity, Settings.FresnelPower) : 1;
                Vector4 tint = Current.Visuals[i].Idle * (fresnel * IdleOpacity) + Current.Visuals[i].Effect * ImpactOpacity;
                if (tint.W * fade < 0.001f) continue;
                ShieldDraw.Submit(tint, fade, p, u, v, tile.Side, Settings.Config.Brightness, Settings.Config.Material); budget--; Drawn++;
            }
        }

        public string Status()
        {
            ShieldAnimationFrame current = Current;
            return "id=" + Id + " cells=" + (current == null ? 0 : current.Cells.Length) + " pending=" + (current == null ? 0 : current.Pending) +
                " rejected=" + DroppedHits + " drawn=" + Drawn + " building=" + (_job != null) + " animationPending=" + AnimationPending +
                " sampleTime=" + (current == null ? -1 : current.Time) + " destroyed=" + Destroyed + (Error == null ? "" : " error=" + Error);
        }
    }
}

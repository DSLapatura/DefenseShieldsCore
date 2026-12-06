using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Sandbox.ModAPI;
using VRage;
using VRage.ModAPI;
using VRageMath;

namespace DSEnhancedVisuals
{
    public sealed class EffectSnapshot
    {
        public readonly DebrisSnapshot Data;
        public EffectSnapshot(DebrisSnapshot data) { Data = data; }
        public int Count { get { return Data.Count; } }
    }

    // All operations run on the game thread, except QueueHit which only copies values.
    // No session component, API registration, network traffic, entity or camera ownership.
    public sealed class VisualSystem : IDisposable
    {
        private struct QueuedHit
        {
            public long Id, Epoch; public Vector3D Position; public float Strength, Range, Speed; public Color Color; public double Time;
        }
        private readonly ShieldVisualConfig _options;
        private readonly ShieldRegistry _registry = new ShieldRegistry();
        private readonly DebrisManager _debris;
        private readonly ConcurrentQueue<QueuedHit> _incoming = new ConcurrentQueue<QueuedHit>();
        private readonly ConcurrentDictionary<long, long> _epochs = new ConcurrentDictionary<long, long>();
        private readonly Queue<BuildJob> _buildQueue = new Queue<BuildJob>();
        private readonly List<BuildJob> _building = new List<BuildJob>();
        private readonly Queue<AnimationJob> _animationQueue = new Queue<AnimationJob>();
        private readonly List<AnimationBatch> _animating = new List<AnimationBatch>();
        private readonly Action<AnimationJob> _testAnimationScheduler;
        private readonly Action<Action> _dispatch;
        private bool _preferAnimation = true;
        private readonly Action<BuildJob> _testScheduler;
        private readonly DistanceComparer _sort = new DistanceComparer();
        private volatile bool _disposed;
        private long _nextEpoch;
        private int _queued, _cursor, _dropped;
        public double Time { get; private set; }
        public string LastError { get; private set; }
        public int Count { get { return _registry.Count; } }
        public int DroppedHits { get { return _dropped; } }
        public int Drawn { get; private set; }
        public int DebrisCount { get { return _debris.Count; } }
        public ShieldSurface GetSurface(long id) { return Get(id); }
        private sealed class DistanceComparer : IComparer<ShieldSurface>
        {
            public Vector3D Camera;
            public int Compare(ShieldSurface a, ShieldSurface b)
            { return Vector3D.DistanceSquared(Camera, a.Frame.Center).CompareTo(Vector3D.DistanceSquared(Camera, b.Frame.Center)); }
        }

        public VisualSystem(ShieldVisualConfig options = null) : this(options, null) { }
        public VisualSystem(ShieldVisualConfig options, Action<BuildJob> scheduler, Action<AnimationJob> animationScheduler = null, Action<Action> backgroundScheduler = null)
        {
            _options = (options ?? new ShieldVisualConfig()).Sanitize(); _testScheduler = scheduler;
            _testAnimationScheduler = animationScheduler; _debris = new DebrisManager(_options);
            _dispatch = backgroundScheduler ?? (action => { MyAPIGateway.Parallel.Start(action); });
        }

        public void Create(long id, MatrixD detectionMatrix, MatrixD detectionInverse, ShieldVisualConfig style = null, bool initiallyOn = true)
        {
            if (_disposed) return;
            if (_registry.Exists(id)) return;
            DetectionFrame frame = new DetectionFrame(detectionMatrix, detectionInverse);
            if (!frame.IsValid) return;
            ShieldVisualConfig original = (style ?? _options).Sanitize();
            ShieldParameters settings = SettingsFor(original, frame.Radii);
            var surface = new ShieldSurface(id, settings, detectionMatrix, detectionInverse, Time, Schedule, ScheduleAnimation);
            if (!initiallyOn) surface.Switch(-1, false, Vector3.Forward, 0, Time);
            _registry.Add(id, surface); _epochs[id] = ++_nextEpoch;
        }

        private ShieldParameters SettingsFor(ShieldVisualConfig source, Vector3 radii)
        { return ShieldParameters.Resolve(source, radii); }

        public void SetDetection(long id, MatrixD matrix, MatrixD inverse)
        {
            ShieldSurface surface = Get(id); if (surface == null) return;
            DetectionFrame frame = new DetectionFrame(matrix, inverse); if (!frame.IsValid) return;
            if (DetectionFrame.Near(surface.Settings.Radii, frame.Radii)) { surface.ApplyFrame(frame); return; }
            ShieldParameters settings = SettingsFor(surface.Settings.Config, frame.Radii);
            surface.ApplyFrame(frame); surface.Configure(settings);
        }
        public void SetShape(long id, ShieldShape shape)
        {
            ShieldSurface surface = Get(id); if (surface == null || (shape != ShieldShape.Ellipsoid && shape != ShieldShape.Octahedron)) return;
            ShieldVisualConfig trial = surface.Settings.Config.Copy(); trial.Shape = shape;
            ShieldParameters settings = SettingsFor(trial, surface.Frame.Radii); surface.Configure(settings);
        }
        public ShieldShape GetShape(long id) { ShieldSurface s = Get(id); return s == null ? _options.Shape : s.Current == null ? s.Settings.Shape : s.Current.Mesh.Shape; }
        public void SetStyle(long id, ShieldVisualConfig style)
        {
            if (style == null) throw new ArgumentNullException("style");
            ShieldSurface surface = Get(id); if (surface == null) return;
            ShieldVisualConfig snapshot = style.Sanitize();
            surface.Configure(SettingsFor(snapshot, surface.Frame.Radii));
        }
        public void SetOpacity(long id, float idle, float impact)
        {
            if (!MathEx.Finite(idle) || !MathEx.Finite(impact)) return;
            idle = MathEx.Clamp(idle, 0, 1); impact = MathEx.Clamp(impact, 0, 1);
            ShieldSurface s = Get(id); if (s == null) return; s.IdleOpacity = idle; s.ImpactOpacity = impact;
        }
        // Overall and side integrity are fractions. Null sides means all six are full.
        // Updating this state never changes geometry, hit colours or side on/off state.
        public void SetIntegrity(long id, float integrity, float[] sideIntegrities = null)
        { ShieldSurface s = Get(id); if (s != null) s.SetIntegrity(integrity, sideIntegrities); }
        public bool Exists(long id) { return !_disposed && _registry.Exists(id); }
        public void Switch(long id, int group, bool on, Vector3D startWorld, float seconds = -1)
        {
            if (!startWorld.IsValid()) return;
            if (seconds < 0) seconds = _options.ScanSeconds;
            ShieldSurface s = Get(id); if (s != null) s.SwitchWorld(group, on, startWorld, seconds, Time);
        }
        public bool Hit(long id, Vector3D position, float strength, Color color, float range, float speed = -1)
        { if (speed < 0) speed = range / _options.WaveTravelSeconds; ShieldSurface s = Get(id); return s != null && s.HitWorld(position, strength, color, range, speed, Time); }

        public bool QueueHit(long id, Vector3D position, float strength, Color color, float range, float speed = -1, double observedAt = -1)
        {
            if (speed < 0) speed = range / _options.WaveTravelSeconds;
            long epoch; if (!_epochs.TryGetValue(id, out epoch)) return false;
            if (_disposed || !position.IsValid() || !MathEx.Finite(strength) || strength <= 0 || !MathEx.Finite(range) || range <= 0 ||
                !MathEx.Finite(speed) || speed <= 0 || range / speed > 30 || double.IsNaN(observedAt) || double.IsInfinity(observedAt) || color.A == 0) return false;
            if (Interlocked.Increment(ref _queued) > _options.MaxQueuedHits) { Interlocked.Decrement(ref _queued); Interlocked.Increment(ref _dropped); return false; }
            _incoming.Enqueue(new QueuedHit { Id = id, Epoch = epoch, Position = position, Strength = strength, Color = color, Range = range, Speed = speed, Time = observedAt }); return true;
        }
        public EffectSnapshot CaptureDebris(long id) { ShieldSurface s = Get(id); return s == null ? null : new EffectSnapshot(s.CaptureDebris(Time)); }
        public EffectSnapshot CreateDebrisSnapshot(MyTuple<Vector3D, Vector3, Vector3, Color, float>[] tiles, float maxDrawDistance = -1)
        { return new EffectSnapshot(DebrisSnapshot.FromTuples(tiles, maxDrawDistance < 0 ? _options.MaxDrawDistance : maxDrawDistance)); }
        public long SpawnDebris(EffectSnapshot snapshot, float seconds = -1, float speed = -1)
        {
            if (_disposed) return 0;
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            if (seconds < 0) seconds = _options.DebrisSeconds;
            if (speed < 0) speed = _options.DebrisSpeed;
            return _debris.Spawn(snapshot.Data, seconds, speed * snapshot.Data.Scale, Time);
        }
        public void Destroy(long id, float seconds = -1, float speed = -1)
        {
            ShieldSurface s = Get(id); if (s == null || s.Destroyed) return;
            seconds = MathEx.Finite(seconds) && seconds > 0 ? Math.Min(seconds, 30) : _options.DebrisSeconds;
            speed = (MathEx.Finite(speed) && speed >= 0 ? speed : _options.DebrisSpeed);
            DebrisSnapshot snapshot = s.CaptureDebris(Time); s.Destroy(Time); _epochs[id] = ++_nextEpoch;
            _debris.Spawn(snapshot, seconds, speed * snapshot.Scale, Time);
        }
        public void Remove(long id, bool debris = false, float seconds = -1, float speed = -1)
        {
            if (!Exists(id)) return;
            if (debris) { speed = MathEx.Finite(speed) && speed >= 0 ? speed : _options.DebrisSpeed;
                seconds = MathEx.Finite(seconds) && seconds > 0 ? Math.Min(seconds, 30) : _options.DebrisSeconds; }
            DebrisSnapshot snapshot = null;
            try { if (debris) snapshot = Get(id).CaptureDebris(Time); }
            finally { _registry.Remove(id); long epoch; _epochs.TryRemove(id, out epoch); }
            if (snapshot != null) _debris.Spawn(snapshot, seconds, speed * snapshot.Scale, Time);
        }
        public void ClearShields() { _registry.Clear(); _epochs.Clear(); }
        public void ClearDebris() { _debris.Clear(); }
        public HexCell[] GetCells(long id)
        {
            ShieldSurface surface = Get(id); ShieldAnimationFrame g = surface == null ? null : surface.Current; if (g == null) return new HexCell[0];
            HexCell[] result = new HexCell[g.Cells.Length]; Array.Copy(g.Cells, result, result.Length);
            if (surface.Destroyed || !surface.FrameReady) for (int i = 0; i < result.Length; i++) { result[i].CurrentColor = Color.Transparent; result[i].Offset = 0; }
            return result;
        }
        public Vector3[] GetNormalizedCenters(long id)
        {
            ShieldSurface surface = Get(id); ShieldAnimationFrame g = surface == null ? null : surface.Current; if (g == null) return new Vector3[0];
            Vector3[] result = new Vector3[g.Cells.Length]; for (int i = 0; i < result.Length; i++) result[i] = g.Mesh.Tiles[i].Q; return result;
        }
        public float[] GetCellSizes(long id)
        {
            ShieldSurface surface = Get(id); ShieldAnimationFrame g = surface == null ? null : surface.Current; if (g == null) return new float[0];
            float[] result = new float[g.Cells.Length]; for (int i = 0; i < result.Length; i++) result[i] = g.Mesh.Tiles[i].Side; return result;
        }
        public int[] GetFaceIds(long id)
        {
            ShieldSurface surface = Get(id); ShieldAnimationFrame g = surface == null ? null : surface.Current; if (g == null) return new int[0];
            int[] result = new int[g.Cells.Length]; for (int i = 0; i < result.Length; i++) result[i] = g.Mesh.Tiles[i].Face; return result;
        }
        public string Status(long id) { ShieldSurface s = Get(id); return s == null ? "missing" : s.Status(); }

        private ShieldSurface Get(long id)
        {
            ShieldSurface surface; return !_disposed && _registry.TryGetValue(id, out surface) ? surface : null;
        }
        private void Schedule(BuildJob job) { if (_testScheduler != null) _testScheduler(job); else _buildQueue.Enqueue(job); }
        private void ScheduleAnimation(AnimationJob job)
        { if (_testAnimationScheduler != null) _testAnimationScheduler(job); else _animationQueue.Enqueue(job); }
        private void PumpBackground()
        {
            for (int i = _building.Count - 1; i >= 0; i--) if (_building[i].Done) _building.RemoveAt(i);
            for (int i = _animating.Count - 1; i >= 0; i--) if (_animating[i].Done) _animating.RemoveAt(i);
            while (_building.Count + _animating.Count < _options.MaxConcurrentBackgroundTasks)
            {
                while (_animationQueue.Count > 0 && _animationQueue.Peek().Cancelled)
                { AnimationJob cancelled = _animationQueue.Dequeue(); cancelled.Done = true; }
                bool animation = _animationQueue.Count > 0 && _animating.Count < _options.MaxConcurrentAnimations;
                int buildLimit = _options.MaxConcurrentBuilds;
                if (_options.MaxConcurrentBackgroundTasks > 1 && (_animationQueue.Count > 0 || _animating.Count > 0))
                    buildLimit = Math.Min(buildLimit, _options.MaxConcurrentBackgroundTasks - 1);
                bool build = _buildQueue.Count > 0 && _building.Count < buildLimit;
                if (!animation && !build) break;
                if (animation && (!build || _preferAnimation))
                {
                    int count = Math.Min(_options.AnimationBatchSize, _animationQueue.Count); var jobs = new AnimationJob[count];
                    for (int i = 0; i < count; i++) jobs[i] = _animationQueue.Dequeue();
                    var batch = new AnimationBatch(jobs); _animating.Add(batch);
                    try { _dispatch(batch.Run); }
                    catch (Exception e)
                    { for (int i = 0; i < jobs.Length; i++) { jobs[i].Error = e.Message; jobs[i].Done = true; } batch.Done = true; LastError = e.Message; }
                    _preferAnimation = false;
                }
                else
                {
                    BuildJob job = _buildQueue.Dequeue(); _building.Add(job);
                    try { _dispatch(job.Run); }
                    catch (Exception e) { job.Error = e.Message; job.Done = true; LastError = e.Message; }
                    _preferAnimation = true;
                }
            }
        }
        public void SetClock(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < Time) return;
            Time = now;
        }
        public void Update(double simulationSeconds)
        {
            if (_disposed) return;
            SetClock(simulationSeconds);
            QueuedHit hit; int drained = 0;
            while (drained++ < _options.MaxQueuedHits && _incoming.TryDequeue(out hit))
            {
                Interlocked.Decrement(ref _queued); ShieldSurface surface; long epoch;
                if (_epochs.TryGetValue(hit.Id, out epoch) && epoch == hit.Epoch && _registry.TryGetValue(hit.Id, out surface))
                    surface.HitWorld(hit.Position, hit.Strength, hit.Color, hit.Range, hit.Speed, hit.Time < 0 ? Time : Math.Min(Time, hit.Time));
            }
            List<ShieldSurface> ordered = _registry.Ordered; int count = ordered.Count;
            for (int i = 0; i < count; i++)
            {
                int at = (i + _cursor) % count;
                try { ordered[at].Update(Time, _options.SchedulingMilliseconds / Math.Max(1, count)); }
                catch (Exception e) { LastError = e.Message; }
            }
            if (count > 0) _cursor = (_cursor + 1) % count;
            PumpBackground(); _debris.Update(Time);
        }
        public void Draw(IMyCamera camera)
        {
            Drawn = 0; if (_disposed || camera == null || !VRage.Game.MyTransparentGeometry.HasCamera) return;
            int budget = _options.DrawBudget; _sort.Camera = camera.Position; _registry.Ordered.Sort(_sort);
            for (int i = 0; i < _registry.Ordered.Count && budget > 0; i++)
            {
                try { _registry.Ordered[i].Draw(camera, Time, ref budget); }
                catch (Exception e) { LastError = e.Message; }
            }
            _debris.Draw(camera, Time, ref budget); Drawn = _options.DrawBudget - budget;
        }
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; ClearShields(); _debris.Clear(); _buildQueue.Clear(); _building.Clear(); _animationQueue.Clear(); _animating.Clear();
            QueuedHit hit; while (_incoming.TryDequeue(out hit)) Interlocked.Decrement(ref _queued);
        }
    }
}

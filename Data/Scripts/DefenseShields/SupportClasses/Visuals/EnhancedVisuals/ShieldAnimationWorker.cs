using System;
using System.Collections.Generic;
using System.Diagnostics;
using VRageMath;

namespace DSEnhancedVisuals
{
    public enum AnimationCommandKind { Configure, Colors, Switch, Hit, Mesh, Destroy }

    // Commands are detached from the game-thread mailbox before a job is submitted.
    public struct AnimationCommand
    {
        public AnimationCommandKind Kind;
        public ShieldParameters Settings;
        public ShieldColorState Colors;
        public ShieldMesh Mesh;
        public int Version, Direction;
        public bool Enabled;
        public Vector3 SourceUnit;
        public float Duration;
        public double Time;
        public HitEvent Hit;
    }

    // Game-thread view, valid until the next ShieldSurface.Update. Copy() for retention.
    // Geometry is shared read-only; only the free back buffer is written by a worker.
    public sealed class ShieldAnimationFrame
    {
        public ShieldMesh Mesh { get; private set; }
        public ShieldParameters Parameters { get; private set; }
        public HexCell[] Cells { get; private set; } = new HexCell[0];
        public TileVisual[] Visuals { get; private set; } = new TileVisual[0];
        public int Version, Pending, DroppedHits, LiveHits, WaitingHits;
        public double Time, FadeInStart, FadeOutStart;
        public bool Destroyed, Rebuilding;
        private ShieldParameters _sourceSettings;

        public void Store(ShieldGeneration generation, int version, double now)
        {
            Mesh = generation == null ? null : generation.Mesh; Version = version; Time = now;
            if (generation == null) return;
            if (Cells.Length != generation.Cells.Length)
            { Cells = new HexCell[generation.Cells.Length]; Visuals = new TileVisual[generation.Cells.Length]; }
            if (!object.ReferenceEquals(_sourceSettings, generation.Parameters))
            { _sourceSettings = generation.Parameters; Parameters = generation.Parameters.Copy(); }
            Array.Copy(generation.Cells, Cells, Cells.Length);
            Array.Copy(generation.Visuals, Visuals, Visuals.Length);
            Pending = generation.Pending;
        }
        public ShieldAnimationFrame Copy()
        {
            var result = new ShieldAnimationFrame { Mesh = Mesh, Parameters = Parameters == null ? null : Parameters.Copy(),
                Cells = new HexCell[Cells.Length], Visuals = new TileVisual[Visuals.Length], Version = Version, Time = Time,
                Pending = Pending, DroppedHits = DroppedHits, LiveHits = LiveHits, WaitingHits = WaitingHits,
                FadeInStart = FadeInStart, FadeOutStart = FadeOutStart, Destroyed = Destroyed, Rebuilding = Rebuilding };
            Array.Copy(Cells, result.Cells, Cells.Length); Array.Copy(Visuals, result.Visuals, Visuals.Length); return result;
        }
    }

    public sealed class AnimationJob
    {
        public readonly ShieldAnimationState State;
        public readonly List<AnimationCommand> Commands;
        public readonly ShieldAnimationFrame Output;
        public readonly long Epoch;
        public readonly double Time, BudgetMilliseconds;
        public volatile bool Done, Cancelled;
        public bool Started;
        public string Error;
        public AnimationJob(ShieldAnimationState state, List<AnimationCommand> commands, ShieldAnimationFrame output,
            long epoch, double time, double budgetMilliseconds)
        { State = state; Commands = commands; Output = output; Epoch = epoch; Time = time; BudgetMilliseconds = budgetMilliseconds; }
        public void Run()
        {
            Started = true;
            try
            {
                if (Cancelled) return;
                for (int i = 0; i < Commands.Count; i++)
                { if (Cancelled) return; State.Apply(Commands[i]); }
                if (Cancelled) return;
                State.Advance(Time, BudgetMilliseconds);
                if (!Cancelled) State.Publish(Output, Time);
            }
            catch (Exception e) { Error = e.Message; }
            finally { Done = true; } // Release publication; the game thread reads Done before Output.
        }
    }

    public sealed class ShieldAnimationState
    {
        private struct FaceCommand { public Vector3 SourceUnit; public float Duration; public double Time; }
        private ShieldParameters _settings;
        private readonly ShieldColorState _colors = new ShieldColorState();
        private ShieldGeneration _current, _prepared;
        private readonly List<HitEvent> _hits = new List<HitEvent>();
        private readonly Queue<HitEvent> _waiting = new Queue<HitEvent>();
        private readonly bool[] _faceOn = { true, true, true, true, true, true };
        private readonly FaceCommand[] _faces = new FaceCommand[6];
        private readonly Stopwatch _budget = new Stopwatch();
        private int _version = 1, _currentVersion, _preparedVersion, _replayIndex, _dropped;
        private bool _destroyed;
        private double _fadeOut = -1, _fadeIn;

        public ShieldAnimationState(ShieldParameters settings, ShieldColorState colors, double now)
        {
            _settings = settings.Copy(); _colors.CopyFrom(colors); _fadeIn = now;
            for (int i = 0; i < 6; i++) _faces[i] = new FaceCommand { SourceUnit = Vector3.Forward, Time = now };
        }
        public void Apply(AnimationCommand command)
        {
            switch (command.Kind)
            {
                case AnimationCommandKind.Configure:
                    _settings = command.Settings; _colors.CopyFrom(command.Colors);
                    if (_current != null) _current.ApplySettings(_settings.ForMesh(_current.Mesh.Radii, _current.Mesh.Shape));
                    if (command.Version != _version) { _version = command.Version; _prepared = null; _fadeOut = -1; }
                    else if (_prepared != null) _prepared.ApplySettings(_settings.ForMesh(_prepared.Mesh.Radii, _prepared.Mesh.Shape));
                    break;
                case AnimationCommandKind.Colors: _colors.CopyFrom(command.Colors); break;
                case AnimationCommandKind.Switch:
                    if (command.Enabled) _destroyed = false;
                    for (int d = 0; d < 6; d++) if (command.Direction < 0 || command.Direction == d)
                    {
                        _faceOn[d] = command.Enabled;
                        _faces[d] = new FaceCommand { SourceUnit = command.SourceUnit, Duration = command.Duration, Time = command.Time };
                        if (_current != null) _current.Switch(d, command.Enabled, MathEx.Surface(command.SourceUnit, _current.Mesh.Radii, _current.Mesh.Shape), command.Duration, command.Time);
                        if (_prepared != null) _prepared.Switch(d, command.Enabled, MathEx.Surface(command.SourceUnit, _prepared.Mesh.Radii, _prepared.Mesh.Shape), command.Duration, command.Time);
                    }
                    break;
                case AnimationCommandKind.Hit:
                    if (!_destroyed) { _hits.Add(command.Hit); _waiting.Enqueue(command.Hit); }
                    break;
                case AnimationCommandKind.Mesh:
                    if (command.Version != _version) break;
                    _prepared = new ShieldGeneration(command.Mesh, _settings.ForMesh(command.Mesh.Radii, command.Mesh.Shape), command.Time, _colors);
                    _preparedVersion = command.Version; _replayIndex = 0;
                    for (int d = 0; d < 6; d++)
                    {
                        FaceCommand face = _faces[d];
                        _prepared.Faces[d].Set(_faceOn[d], MathEx.Surface(face.SourceUnit, command.Mesh.Radii, command.Mesh.Shape), command.Mesh.Radii, face.Duration, face.Time, command.Mesh.Shape);
                    }
                    break;
                case AnimationCommandKind.Destroy:
                    _destroyed = true; _hits.Clear(); _waiting.Clear(); _replayIndex = 0;
                    for (int d = 0; d < 6; d++)
                    { _faceOn[d] = false; _faces[d] = new FaceCommand { SourceUnit = Vector3.Forward, Time = command.Time }; }
                    Disable(_current, command.Time); Disable(_prepared, command.Time);
                    break;
            }
        }
        private static void Disable(ShieldGeneration generation, double now)
        {
            if (generation == null) return;
            generation.ResetEffects(now); generation.Switch(-1, false, Vector3.Forward, 0, now);
        }
        public void Advance(double now, double milliseconds)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (now > _hits[i].Time + _hits[i].Range / _hits[i].Speed + ShieldGeneration.ResponseTail)
                { _hits.RemoveAt(i); if (i < _replayIndex) _replayIndex--; }
            _budget.Restart();
            while (_current != null && _waiting.Count > 0 && _budget.Elapsed.TotalMilliseconds < milliseconds * 0.5)
            {
                HitEvent hit = _waiting.Dequeue();
                if (now <= hit.Time + hit.Range / hit.Speed + ShieldGeneration.ResponseTail && !_current.AddHit(hit, now)) _dropped++;
            }
            while (_prepared != null && _replayIndex < _hits.Count && _budget.Elapsed.TotalMilliseconds < milliseconds)
                if (!_prepared.AddHit(_hits[_replayIndex++], now)) _dropped++;
            _budget.Stop();
            if (_current != null) _current.Update(now);
            if (_prepared != null)
            {
                _prepared.Update(now);
                if (_replayIndex == _hits.Count && _fadeOut < 0) _fadeOut = now;
                if (_replayIndex == _hits.Count && _fadeOut >= 0 && (_current == null || now - _fadeOut >= _settings.RebuildFadeSeconds))
                {
                    _current = _prepared; _currentVersion = _preparedVersion; _prepared = null; _waiting.Clear();
                    _fadeIn = now; _fadeOut = -1;
                }
            }
        }
        public void Publish(ShieldAnimationFrame frame, double now)
        {
            frame.Store(_current, _currentVersion, now); frame.FadeInStart = _fadeIn; frame.FadeOutStart = _fadeOut;
            frame.DroppedHits = _dropped; frame.LiveHits = _hits.Count; frame.WaitingHits = _waiting.Count;
            frame.Destroyed = _destroyed; frame.Rebuilding = _prepared != null;
        }
    }

    // Small shields share one engine task, while retaining serial ownership per shield.
    public sealed class AnimationBatch
    {
        public readonly AnimationJob[] Jobs;
        public volatile bool Done;
        public AnimationBatch(AnimationJob[] jobs) { Jobs = jobs; }
        public void Run() { try { for (int i = 0; i < Jobs.Length; i++) Jobs[i].Run(); } finally { Done = true; } }
    }
}

using System;
using System.Collections.Generic;
using VRage;
using VRage.Game;
using VRage.ModAPI;
using VRage.Utils;
using VRageMath;

namespace DSEnhancedVisuals
{
    public struct DebrisTile
    {
        public Vector3D Position;
        public Vector3 U, V;
        public Color Color;
        public float Side;
        public float Brightness;
        public MyStringId? material;
    }

    // World-space values only. No shield, grid, generation, or mutable settings references.
    public sealed class DebrisSnapshot
    {
        private readonly DebrisTile[] _tiles;
        public int Count { get { return _tiles.Length; } }
        public readonly float MaxDrawDistance;
        public readonly float Scale, AngularSpeed, Brightness;
        public readonly BoundingSphereD Bounds;
        public MyStringId? Material;
        // Takes ownership of a freshly allocated array; callers must not retain or mutate it.
        public DebrisSnapshot(DebrisTile[] tiles, float maxDrawDistance, float scale = 1, float angularSpeed = -1, float brightness = 1, MyStringId? material = null)
        {
            if (tiles == null) throw new ArgumentNullException("tiles");
            _tiles = new DebrisTile[0]; Bounds = new BoundingSphereD(Vector3D.Zero, 0);
            if (angularSpeed < 0) angularSpeed = new ShieldVisualConfig().DebrisAngularSpeed;
            MaxDrawDistance = maxDrawDistance; Scale = scale; AngularSpeed = angularSpeed;
            Brightness = brightness; Material = material;
            if (tiles.Length > 24000 || !MathEx.Finite(maxDrawDistance) || maxDrawDistance <= 0 || !MathEx.Finite(scale) || scale <= 0 || !MathEx.Finite(angularSpeed)) return;
            Vector3D min = new Vector3D(double.MaxValue), max = new Vector3D(double.MinValue);
            for (int i = 0; i < tiles.Length; i++)
            {
                DebrisTile t = tiles[i];
                if (!t.Position.IsValid() || !MathEx.Finite(t.Side) || t.Side <= 0 || !MathEx.Finite(t.U) || !MathEx.Finite(t.V) ||
                    Math.Abs(t.U.LengthSquared() - 1) > 0.001f || Math.Abs(t.V.LengthSquared() - 1) > 0.001f || Math.Abs(Vector3.Dot(t.U, t.V)) > 0.001f)
                    return;
                min = Vector3D.Min(min, t.Position); max = Vector3D.Max(max, t.Position);
            }
            Vector3D center = tiles.Length == 0 ? Vector3D.Zero : min * 0.5 + max * 0.5;
            double radius = 0;
            for (int i = 0; i < tiles.Length; i++) radius = Math.Max(radius, Vector3D.Distance(center, tiles[i].Position) + tiles[i].Side);
            _tiles = tiles; MaxDrawDistance = maxDrawDistance; Bounds = new BoundingSphereD(center, radius);
        }
        public DebrisTile Get(int index) { return _tiles[index]; }
        public static DebrisSnapshot FromTuples(MyTuple<Vector3D, Vector3, Vector3, Color, float>[] input, float maxDrawDistance)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (input.Length > 24000) return new DebrisSnapshot(new DebrisTile[0], maxDrawDistance);
            DebrisTile[] tiles = new DebrisTile[input.Length];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = new DebrisTile { Position = input[i].Item1, U = input[i].Item2, V = input[i].Item3, Color = input[i].Item4, Side = input[i].Item5 };
            return new DebrisSnapshot(tiles, maxDrawDistance);
        }
    }

    public static class ShieldDraw
    {
        private static readonly MyStringId Material = MyStringId.GetOrCompute("DSEnhancedVisuals_HexTile");

        public static void Submit(Vector4 tint, float fade, Vector3D p, Vector3 u, Vector3 v, float side, float brightness, MyStringId? material)
        {
            float w = tint.W;
            tint.X *= brightness * fade;
            tint.Y *= brightness * fade;
            tint.Z *= brightness * fade;
            tint.W *= fade; 
            tint.W = MathEx.Clamp(tint.W, 0, 1);
            if (tint.X > 0.001 || tint.Y > 0.001 || tint.Z > 0.001) MyTransparentGeometry.AddBillboardOriented(material ?? Material, tint, p, u, v, side * MathEx.Root3 * 0.5f, side);
        }
    }

    public sealed class DebrisBurst
    {
        public readonly long Id;
        public readonly double StartedAt;
        public readonly float Duration, Speed, MaxDrawDistance;
        public readonly FlyingTile[] Tiles;
        private readonly BoundingSphereD _bounds;
        public DebrisBurst(long id, DebrisSnapshot snapshot, float duration, float speed, float brightness, MyStringId? material, double now)
        {
            Id = id; StartedAt = now; Duration = duration; Speed = speed;
            MaxDrawDistance = snapshot.MaxDrawDistance; _bounds = snapshot.Bounds;
            Tiles = new FlyingTile[snapshot.Count];
            uint burstSeed = MathEx.Hash((uint)id ^ (uint)(now * 60));
            for (int i = 0; i < Tiles.Length; i++)
            {
                DebrisTile t = snapshot.Get(i); uint seed = MathEx.Hash(burstSeed + (uint)i);
                Vector3 normal = Vector3.Normalize(Vector3.Cross(t.U, t.V));
                Vector3 velocity = MathEx.RandomDirection(seed + 113);
                if (Vector3.Dot(velocity, normal) < 0) velocity = -velocity;
                velocity *= speed * (0.1f + MathEx.Random(seed + 23));
                Tiles[i] = new FlyingTile { ReleasedAt = now, Origin = t.Position, U = t.U, V = t.V,
                    Color = t.Color, Side = t.Side, Velocity = velocity, Axis = MathEx.RandomDirection(seed + 397),
                    AngularSpeed = (MathEx.Random(seed + 79) * 2 - 1) * snapshot.AngularSpeed, Brightness = brightness,
                    Material = material };
            }
        }
        public bool Expired(double now) { return now - StartedAt >= Duration; }
        public int Draw(IMyCamera camera, double now, ref int budget)
        {
            float age = (float)Math.Max(0, now - StartedAt), fade = 1 - MathEx.Clamp(age / Duration, 0, 1);
            if (fade < 0.001f || budget <= 0) return 0;
            BoundingSphereD expanded = new BoundingSphereD(_bounds.Center, _bounds.Radius + Speed * 1.5 * age);
            if (!camera.IsInFrustum(ref expanded)) return 0;
            int drawn = 0;
            for (int i = 0; i < Tiles.Length && budget > 0; i++)
            {
                FlyingTile f = Tiles[i]; Vector3D p = f.PositionAt(now);
                if (f.Color.A < 1 || Vector3D.DistanceSquared(camera.Position, p) > MaxDrawDistance * MaxDrawDistance) continue;
                BoundingSphereD bound = new BoundingSphereD(p, f.Side * 1.05);
                if (!camera.IsInFrustum(ref bound)) continue;
                Quaternion rotation = Quaternion.CreateFromAxisAngle(f.Axis, f.AngularSpeed * age);
                Vector3 u = Vector3.Transform(f.U, rotation), v = Vector3.Transform(f.V, rotation);
                Vector4 tint = f.Color.ToVector4(); tint.X *= tint.W; tint.Y *= tint.W; tint.Z *= tint.W;
                ShieldDraw.Submit(tint, fade, p, u, v, f.Side, f.Brightness, f.Material); budget--; drawn++;
            }
            return drawn;
        }
    }

    public sealed class DebrisManager
    {
        public readonly int MaxParticles, MaxBursts;
        public DebrisManager(ShieldVisualConfig config = null)
        { ShieldVisualConfig c = (config ?? new ShieldVisualConfig()).Sanitize(); MaxParticles = c.MaxDebrisParticles; MaxBursts = c.MaxDebrisBursts; }
        private readonly List<DebrisBurst> _bursts = new List<DebrisBurst>();
        private long _nextId;
        public int Count { get { return _bursts.Count; } }
        public int ParticleCount { get; private set; }
        public int Drawn { get; private set; }
        public int Evicted { get; private set; }
        public DebrisBurst Get(int index) { return _bursts[index]; }
        public static bool Validate(float duration, float speed)
        {
            if (!MathEx.Finite(duration) || duration <= 0 || duration > 30 || !MathEx.Finite(speed) || speed < 0)
                return false;
            return true;
        }
        public long Spawn(DebrisSnapshot snapshot, float duration, float speed, double now)
        {
            if (!Validate(duration, speed)) return 0;
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            if (snapshot.Count == 0 || snapshot.Count > MaxParticles) return 0;
            Update(now);
            while (_bursts.Count >= MaxBursts || ParticleCount + snapshot.Count > MaxParticles)
            { ParticleCount -= _bursts[0].Tiles.Length; _bursts.RemoveAt(0); Evicted++; }
            DebrisBurst burst = new DebrisBurst(++_nextId, snapshot, duration, speed, snapshot.Brightness, snapshot.Material, now);
            _bursts.Add(burst); ParticleCount += burst.Tiles.Length; return burst.Id;
        }
        public void Update(double now)
        {
            for (int i = _bursts.Count - 1; i >= 0; i--) if (_bursts[i].Expired(now))
            { ParticleCount -= _bursts[i].Tiles.Length; _bursts.RemoveAt(i); }
        }
        public void Draw(IMyCamera camera, double now, ref int budget)
        {
            Drawn = 0;
            for (int i = 0; i < _bursts.Count && budget > 0; i++) Drawn += _bursts[i].Draw(camera, now, ref budget);
        }
        public void Clear() { _bursts.Clear(); ParticleCount = 0; Drawn = 0; }
        public string Status() { return "debris=" + Count + " particles=" + ParticleCount + " drawn=" + Drawn + " evicted=" + Evicted; }
    }
}

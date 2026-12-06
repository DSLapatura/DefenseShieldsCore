using System;
using System.Collections.Generic;
using VRageMath;

namespace DSEnhancedVisuals
{
    // Surface generation is pure managed math and may run on MyAPIGateway.Parallel workers.
    public sealed partial class ShieldMesh
    {
        public readonly Vector3 Radii;
        public readonly ShieldShape Shape;
        public bool IsValid { get; private set; }
        public readonly float Side, Pitch;
        public readonly TileGeometry[] Tiles;
        public readonly int[][] Neighbours;
        public readonly int[] SwitchGroups;
        public readonly float[][] EdgeLengths;
        private readonly Dictionary<Vector3I, List<int>> _bins;
        private readonly float _binSize;

        private ShieldMesh(ShieldParameters s, TileGeometry[] tiles)
        {
            Radii = s.Radii; Shape = s.Shape; Side = s.HexSide; Pitch = MathEx.Root3 * Side + s.Gap; Tiles = tiles;
            _binSize = Pitch * 2.8f;
            _bins = new Dictionary<Vector3I, List<int>>();
            SwitchGroups = new int[tiles.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                TileGeometry t = tiles[i];
                t.Q = DetectionFrame.Divide(t.Position, Radii); t.UQ = DetectionFrame.Divide(t.U, Radii); t.VQ = DetectionFrame.Divide(t.V, Radii);
                t.NQ = new Vector3(t.Normal.X * Radii.X, t.Normal.Y * Radii.Y, t.Normal.Z * Radii.Z);
                tiles[i] = t; SwitchGroups[i] = s.UseProtectionGroups ? ProtectionGroup(t.Position, Radii) : t.Direction;
                Insert(_bins, Bin(t.Position, _binSize), i);
            }
            Neighbours = new int[tiles.Length][];
            EdgeLengths = new float[tiles.Length][];
            IsValid = BuildGraph();
        }

        public static ShieldMesh Build(ShieldParameters s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!MathEx.Finite(s.Radii) || s.Radii.X <= 0 || s.Radii.Y <= 0 || s.Radii.Z <= 0 || !MathEx.Finite(s.HexSide) || s.HexSide <= 0 || !MathEx.Finite(s.Gap) || s.Gap < 0 || s.MaxCells < 6 || s.MaxCells >= 32768) return null;
            if (s.Shape != ShieldShape.Ellipsoid && s.Shape != ShieldShape.Octahedron) return null;
            if (s.Shape == ShieldShape.Octahedron) return BuildOctahedron(s);
            float a = s.Radii.X, b = s.Radii.Y, c = s.Radii.Z;
            float pitch = MathEx.Root3 * s.HexSide + s.Gap;
            float rowPitch = pitch * MathEx.Root3 * 0.5f;
            double area = 4 * Math.PI * Math.Pow((Math.Pow(a * b, 1.6075) + Math.Pow(b * c, 1.6075) + Math.Pow(c * a, 1.6075)) / 3, 1 / 1.6075);
            double estimate = area / (pitch * rowPitch);
            if (estimate > s.MaxCells * 1.5)
                return null;
            List<TileGeometry> tiles = new List<TileGeometry>((int)Math.Min(s.MaxCells, estimate + 32));
            Dictionary<Vector3I, List<int>> packed = new Dictionary<Vector3I, List<int>>();
            float binSize = 2 * s.HexSide + s.Gap;
            // Six independent fronts, seeded exactly at the six face centres. The first
            // six tiles are always these seeds, in the public Direction order.
            for (int sector = 0; sector < 6; sector++)
                TryAdd(tiles, packed, s, SectorCenter(sector, s.Radii), SectorU(sector), binSize, sector);
            if (tiles.Count != 6) return null;
            // Share the work queue, but never let one front occupy another sector.
            // Each tile's full hex footprint stays within its sector's four half-spaces.
            for (int index = 0; index < tiles.Count; index++)
            {
                TileGeometry origin = tiles[index];
                for (int k = 0; k < 6; k++)
                {
                    float angle = k * (MathHelper.Pi / 3);
                    Vector3 direction = origin.U * (float)Math.Cos(angle) + origin.V * (float)Math.Sin(angle);
                    float target = MathEx.Root3 * (origin.Side + s.HexSide) * 0.5f + s.Gap + s.HexSide * 0.008f, step = target;
                    Vector3 p = origin.Position;
                    for (int correction = 0; correction < 5; correction++)
                    {
                        p = origin.Position + direction * step;
                        for (int iteration = 0; iteration < 8; iteration++)
                        {
                            Vector3 gradient = new Vector3(p.X / (a * a), p.Y / (b * b), p.Z / (c * c));
                            float error = p.X * gradient.X + p.Y * gradient.Y + p.Z * gradient.Z - 1;
                            p -= gradient * (error / Math.Max(1e-12f, 2 * gradient.LengthSquared()));
                        }
                        p = MathEx.Surface(MathEx.Unit(p, s.Radii), s.Radii);
                        float travelled = Vector3.Dot(p - origin.Position, direction);
                        if (travelled >= target * 0.999f) break;
                        step = Math.Min(Math.Max(a, Math.Max(b, c)) * 2, step * target / Math.Max(s.HexSide * 0.01f, travelled));
                    }
                    TryAdd(tiles, packed, s, p, origin.U, binSize, origin.Direction);
                    if (tiles.Count > s.MaxCells) return null;
                }
            }
            if (tiles.Count < 6) return null;
            ShieldMesh result = new ShieldMesh(s, tiles.ToArray()); return result.IsValid ? result : null;
        }

        public static int ProtectionGroup(Vector3 p, Vector3 r)
        {
            float best = float.MaxValue; int group = 0;
            for (int i = 0; i < 6; i++)
            {
                float distance = i == 0 ? Math.Abs(-r.Z - p.Z) : i == 1 ? Math.Abs(r.Z - p.Z) :
                    i == 2 ? Math.Abs(-r.X - p.X) : i == 3 ? Math.Abs(r.X - p.X) : i == 4 ? Math.Abs(r.Y - p.Y) : Math.Abs(-r.Y - p.Y);
                if (distance < best) { best = distance; group = i; }
            }
            return group;
        }

        public static Vector3 SectorCenter(int direction, Vector3 radii)
        {
            switch (direction)
            {
                case 0: return new Vector3(0, 0, -radii.Z);
                case 1: return new Vector3(0, 0, radii.Z);
                case 2: return new Vector3(-radii.X, 0, 0);
                case 3: return new Vector3(radii.X, 0, 0);
                case 4: return new Vector3(0, radii.Y, 0);
                default: return new Vector3(0, -radii.Y, 0);
            }
        }

        private static Vector3 SectorU(int direction)
        {
            switch (direction)
            {
                case 0: return Vector3.Left;
                case 2: return Vector3.Backward;
                case 3: return Vector3.Forward;
                default: return Vector3.Right;
            }
        }

        public static Vector3 SectorPlane(int direction, int otherAxis, int sign, Vector3 radii)
        {
            int axis = direction < 2 ? 2 : (direction < 4 ? 0 : 1);
            float ownSign = direction == 0 || direction == 2 || direction == 5 ? -1 : 1;
            Vector3 n = Vector3.Zero;
            if (axis == 0) n.X = ownSign / radii.X;
            else if (axis == 1) n.Y = ownSign / radii.Y;
            else n.Z = ownSign / radii.Z;
            if (otherAxis == 0) n.X = sign / radii.X;
            else if (otherAxis == 1) n.Y = sign / radii.Y;
            else n.Z = sign / radii.Z;
            return n;
        }

        private static float SectorSideLimit(TileGeometry t, ShieldParameters s, int sector)
        {
            int axis = sector < 2 ? 2 : (sector < 4 ? 0 : 1);
            float limit = s.HexSide;
            float margin = s.HexSide * s.SectorSeamScale * 0.5f;
            for (int other = 0; other < 3; other++) if (other != axis)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = SectorPlane(sector, other, sign, s.Radii);
                    float support = Support(t, n, 1);
                    float distance = Vector3.Dot(t.Position, n) - margin * n.Length();
                    if (support > 1e-8f) limit = Math.Min(limit, distance / support);
                    else if (distance < 0) return -1;
                }
            return limit;
        }

        private static void TryAdd(List<TileGeometry> tiles, Dictionary<Vector3I, List<int>> bins, ShieldParameters s, Vector3 p, Vector3 u, float size, int sector)
        {
            if (MathEx.Direction(MathEx.Unit(p, s.Radii)) != sector) return;
            Vector3 n = MathEx.Normal(p, s.Radii);
            u -= n * Vector3.Dot(n, u);
            if (u.LengthSquared() < 1e-8f) u = Vector3.Cross(n, Math.Abs(n.Y) < 0.9f ? Vector3.Up : Vector3.Right);
            u.Normalize();
            TileGeometry t = new TileGeometry { Position = p, Normal = n, U = u, V = Vector3.Normalize(Vector3.Cross(n, u)), Direction = sector, Side = s.HexSide, Face = -1 };
            Vector3I bin = Bin(p, size);
            float minimum = s.HexSide * s.MinHexScale;
            float allowed = SectorSideLimit(t, s, sector);
            if (allowed < minimum) return;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                List<int> near;
                if (!bins.TryGetValue(bin + new Vector3I(x, y, z), out near)) continue;
                for (int j = 0; j < near.Count; j++)
                {
                    TileGeometry old = tiles[near[j]];
                    if (Vector3.DistanceSquared(p, old.Position) >= size * size || Vector3.Dot(n, old.Normal) <= 0.15f) continue;
                    t.Side = allowed;
                    if (!Overlap(t, old, s.Gap)) continue;
                    t.Side = minimum;
                    if (Overlap(t, old, s.Gap)) return;
                    float lo = minimum, hi = allowed;
                    for (int iteration = 0; iteration < 10; iteration++)
                    {
                        t.Side = (lo + hi) * 0.5f;
                        if (Overlap(t, old, s.Gap)) hi = t.Side; else lo = t.Side;
                    }
                    allowed = lo;
                }
            }
            t.Side = allowed;
            if (tiles.Count > s.MaxCells) return;
            uint h = MathEx.Hash((uint)(tiles.Count + 1));
            float phase = (h & 65535) * (MathHelper.TwoPi / 65536);
            t.PhaseSin = (float)Math.Sin(phase); t.PhaseCos = (float)Math.Cos(phase);
            Insert(bins, bin, tiles.Count); tiles.Add(t);
        }

        // Conservative 2D SAT in the first tile's tangent plane; six polygon edge axes.
        public static bool Overlap(TileGeometry a, TileGeometry b, float gap)
        {
            Vector3 d = b.Position - a.Position;
            for (int owner = 0; owner < 2; owner++)
            {
                TileGeometry t = owner == 0 ? a : b;
                Vector3 e0 = t.U * (MathEx.Root3 * 0.5f) - t.V * 0.5f;
                Vector3 e1 = -t.V;
                Vector3 e2 = -t.U * (MathEx.Root3 * 0.5f) - t.V * 0.5f;
                if (Separated(a, b, d, Vector3.Cross(a.Normal, e0), gap) ||
                    Separated(a, b, d, Vector3.Cross(a.Normal, e1), gap) ||
                    Separated(a, b, d, Vector3.Cross(a.Normal, e2), gap)) return false;
            }
            return true;
        }

        private static bool Separated(TileGeometry a, TileGeometry b, Vector3 d, Vector3 axis, float gap)
        {
            float l = axis.Length();
            if (l < 1e-8f) return false;
            return Math.Abs(Vector3.Dot(d, axis)) >= Support(a, axis, a.Side) + Support(b, axis, b.Side) + gap * l;
        }

        private static float Support(TileGeometry t, Vector3 axis, float s)
        {
            float u = Vector3.Dot(t.U, axis) * s * MathEx.Root3 * 0.5f, v = Vector3.Dot(t.V, axis) * s;
            return Math.Max(Math.Abs(v), Math.Max(Math.Abs(u + 0.5f * v), Math.Abs(-u + 0.5f * v)));
        }

        private static Vector3I Bin(Vector3 p, float size)
        {
            return new Vector3I((int)Math.Floor(p.X / size), (int)Math.Floor(p.Y / size), (int)Math.Floor(p.Z / size));
        }
        private static void Insert(Dictionary<Vector3I, List<int>> bins, Vector3I key, int index)
        {
            List<int> list;
            if (!bins.TryGetValue(key, out list)) { list = new List<int>(); bins.Add(key, list); }
            list.Add(index);
        }

        private bool BuildGraph()
        {
            const int degree = 20;
            int[] ids = new int[degree]; float[] lengths = new float[degree];
            for (int i = 0; i < Tiles.Length; i++)
            {
                int count = 0;
                Vector3I bin = Bin(Tiles[i].Position, _binSize);
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                {
                    List<int> near;
                    if (!_bins.TryGetValue(bin + new Vector3I(x, y, z), out near)) continue;
                    for (int k = 0; k < near.Count; k++)
                    {
                        int j = near[k]; if (j == i) continue;
                        if (Shape == ShieldShape.Ellipsoid && Vector3.Dot(Tiles[i].Normal, Tiles[j].Normal) < 0.1f) continue;
                        float d = Shape == ShieldShape.Octahedron ? OctaLinkDistance(Tiles[i].Position, Tiles[i].Face, Tiles[j].Position, Tiles[j].Face, Radii) : Vector3.Distance(Tiles[i].Position, Tiles[j].Position);
                        if (d > _binSize) continue;
                        int at = count;
                        if (at == degree) { if (d >= lengths[degree - 1]) continue; at--; }
                        while (at > 0 && lengths[at - 1] > d) { if (at < degree) { lengths[at] = lengths[at - 1]; ids[at] = ids[at - 1]; } at--; }
                        lengths[at] = d; ids[at] = j; count = Math.Min(degree, count + 1);
                    }
                }
                Neighbours[i] = new int[count]; EdgeLengths[i] = new float[count];
                Array.Copy(ids, Neighbours[i], count); Array.Copy(lengths, EdgeLengths[i], count);
            }
            bool[] seen = new bool[Tiles.Length]; int[] queue = new int[Tiles.Length]; int read = 0, write = 1;
            seen[0] = true; queue[0] = 0; int[] sectors = new int[6];
            while (read < write)
            {
                int node = queue[read++]; sectors[Tiles[node].Direction]++;
                for (int j = 0; j < Neighbours[node].Length; j++)
                {
                    int next = Neighbours[node][j]; if (seen[next]) continue;
                    seen[next] = true; queue[write++] = next;
                }
            }
            if (write != Tiles.Length) return false;
            for (int i = 0; i < 6; i++) if (sectors[i] == 0) return false;
            return true;
        }

        public int Nearest(Vector3 point)
        {
            Vector3I bin = Bin(point, _binSize); int best = -1; float ds = float.MaxValue;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                List<int> near; if (!_bins.TryGetValue(bin + new Vector3I(x, y, z), out near)) continue;
                for (int j = 0; j < near.Count; j++) { int k = near[j]; float d = SourceDistance(point, k); if (d < ds) { ds = d; best = k; } }
            }
            if (best >= 0 && ds <= _binSize) return best;
            for (int i = 0; i < Tiles.Length; i++) { float d = SourceDistance(point, i); if (d < ds) { ds = d; best = i; } }
            return best;
        }

        public float SourceDistance(Vector3 point, int tile)
        {
            if (Shape == ShieldShape.Ellipsoid) return Vector3.Distance(point, Tiles[tile].Position);
            float best = float.MaxValue;
            Vector3 q = new Vector3(point.X / Radii.X, point.Y / Radii.Y, point.Z / Radii.Z);
            for (int face = 0; face < 8; face++)
            {
                if (((face & 1) == 0 ? -q.X : q.X) < -0.000001f ||
                    ((face & 2) == 0 ? -q.Y : q.Y) < -0.000001f || ((face & 4) == 0 ? -q.Z : q.Z) < -0.000001f) continue;
                best = Math.Min(best, OctaLinkDistance(point, face, Tiles[tile].Position, Tiles[tile].Face, Radii));
            }
            return best;
        }
    }

    // Reusable indexed heap: a bounded Dijkstra search allocates no per-node objects.
    public sealed class SurfaceSearch
    {
        private readonly ShieldMesh _mesh;
        private readonly int[] _heap, _position, _stamp;
        private int _count, _epoch;
        public readonly float[] Distance;
        public readonly List<int> Reached = new List<int>();
        public SurfaceSearch(ShieldMesh mesh)
        {
            _mesh = mesh; int n = mesh.Tiles.Length;
            _heap = new int[n]; _position = new int[n]; _stamp = new int[n]; Distance = new float[n];
        }
        public void Run(Vector3 sourceUnit, float maxDistance)
        {
            _epoch++; if (_epoch == int.MaxValue) { Array.Clear(_stamp, 0, _stamp.Length); _epoch = 1; }
            _count = 0; Reached.Clear();
            Vector3 p = MathEx.Surface(sourceUnit, _mesh.Radii, _mesh.Shape);
            int seed = _mesh.Nearest(p);
            // Seed surrounding tiles to reduce snapping of a hit to a single hex centre.
            Visit(seed, _mesh.SourceDistance(p, seed), maxDistance);
            int[] first = _mesh.Neighbours[seed];
            for (int i = 0; i < first.Length; i++) Visit(first[i], _mesh.SourceDistance(p, first[i]), maxDistance);
            while (_count > 0)
            {
                int node = Pop(); Reached.Add(node);
                int[] ns = _mesh.Neighbours[node]; float[] es = _mesh.EdgeLengths[node];
                for (int i = 0; i < ns.Length; i++) Visit(ns[i], Distance[node] + es[i], maxDistance);
            }
        }
        private void Visit(int id, float d, float max)
        {
            if (d > max) return;
            if (_stamp[id] == _epoch)
            {
                if (_position[id] < 0 || Distance[id] <= d) return;
                Distance[id] = d; Up(_position[id]); return;
            }
            _stamp[id] = _epoch; Distance[id] = d; _position[id] = _count; _heap[_count++] = id; Up(_count - 1);
        }
        private void Up(int p)
        {
            int id = _heap[p];
            while (p > 0) { int parent = (p - 1) / 2; if (Distance[_heap[parent]] <= Distance[id]) break; _heap[p] = _heap[parent]; _position[_heap[p]] = p; p = parent; }
            _heap[p] = id; _position[id] = p;
        }
        private int Pop()
        {
            int result = _heap[0], id = _heap[--_count]; _position[result] = -1;
            if (_count == 0) return result;
            int p = 0;
            while (p * 2 + 1 < _count)
            {
                int child = p * 2 + 1;
                if (child + 1 < _count && Distance[_heap[child + 1]] < Distance[_heap[child]]) child++;
                if (Distance[id] <= Distance[_heap[child]]) break;
                _heap[p] = _heap[child]; _position[_heap[p]] = p; p = child;
            }
            _heap[p] = id; _position[id] = p; return result;
        }
    }
}

using System;
using System.Collections.Generic;
using VRageMath;

namespace DSEnhancedVisuals
{
    public sealed partial class ShieldMesh
    {
        // Face bits encode positive X/Y/Z. Face identity is independent of Direction.
        private static ShieldMesh BuildOctahedron(ShieldParameters s)
        {
            Vector3 r = s.Radii;
            float pitch = MathEx.Root3 * s.HexSide + s.Gap, rowPitch = pitch * MathEx.Root3 * 0.5f;
            double area = 4 * Math.Sqrt((double)r.X * r.X * r.Y * r.Y + (double)r.Y * r.Y * r.Z * r.Z + (double)r.Z * r.Z * r.X * r.X);
            double estimate = area / ((double)pitch * rowPitch);
            if (estimate > s.MaxCells * 1.5) return null;
            var tiles = new List<TileGeometry>((int)Math.Min(s.MaxCells, estimate + 32));
            for (int face = 0; face < 8; face++)
            {
                Vector3 sign = new Vector3((face & 1) == 0 ? -1 : 1, (face & 2) == 0 ? -1 : 1, (face & 4) == 0 ? -1 : 1);
                Vector3 a = new Vector3(sign.X * r.X, 0, 0), b = new Vector3(0, sign.Y * r.Y, 0), c = new Vector3(0, 0, sign.Z * r.Z);
                Vector3 origin = (a + b + c) / 3;
                Vector3 n = Vector3.Normalize(new Vector3(sign.X / r.X, sign.Y / r.Y, sign.Z / r.Z));
                Vector3 u = Vector3.Normalize(b - a), v = Vector3.Cross(n, u);
                Vector2[] triangle = { Project(a - origin, u, v), Project(b - origin, u, v), Project(c - origin, u, v) };
                float lowY = Math.Min(triangle[0].Y, Math.Min(triangle[1].Y, triangle[2].Y));
                float highY = Math.Max(triangle[0].Y, Math.Max(triangle[1].Y, triangle[2].Y));
                int start = tiles.Count;
                // Clip each lattice row to the triangle, avoiding large empty bounding boxes on thin faces.
                for (int row = (int)Math.Ceiling(lowY / rowPitch); row <= (int)Math.Floor(highY / rowPitch); row++)
                {
                    float y = row * rowPitch, minX = float.MaxValue, maxX = float.MinValue;
                    for (int edge = 0; edge < 3; edge++)
                    {
                        Vector2 p = triangle[edge], q = triangle[(edge + 1) % 3];
                        if (Math.Abs(q.Y - p.Y) < s.HexSide * 1e-6f)
                        {
                            if (Math.Abs(y - p.Y) < s.HexSide * 1e-5f) { minX = Math.Min(minX, Math.Min(p.X, q.X)); maxX = Math.Max(maxX, Math.Max(p.X, q.X)); }
                            continue;
                        }
                        float t = (y - p.Y) / (q.Y - p.Y);
                        if (t < -1e-6f || t > 1 + 1e-6f) continue;
                        float x = p.X + (q.X - p.X) * t; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    }
                    if (minX > maxX) continue;
                    float stagger = (row & 1) * 0.5f;
                    for (int col = (int)Math.Ceiling(minX / pitch - stagger); col <= (int)Math.Floor(maxX / pitch - stagger); col++)
                    {
                        Vector3 p = origin + u * ((col + stagger) * pitch) + v * y;
                        TileGeometry tile = new TileGeometry { Position = p, Normal = n, U = u, V = v, Face = face,
                            Direction = MathEx.Direction(MathEx.Unit(p, r)), Side = s.HexSide };
                        // Direction is a control label only: do not cut additional holes into a planar lattice.
                        float allowed = s.HexSide;
                        float margin = Math.Max(s.Gap, s.HexSide * s.SectorSeamScale) * 0.5f;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            Vector3 inward = axis == 0 ? new Vector3(sign.X, 0, 0) : axis == 1 ? new Vector3(0, sign.Y, 0) : new Vector3(0, 0, sign.Z);
                            float dot = Vector3.Dot(n, inward), inPlane = (float)Math.Sqrt(Math.Max(0, 1 - dot * dot));
                            float distance = Vector3.Dot(p, inward) - margin * inPlane;
                            float support = Support(tile, inward, 1);
                            if (support > 1e-8f) allowed = Math.Min(allowed, distance / support);
                            else if (distance < 0) allowed = -1;
                        }
                        if (allowed < s.HexSide * s.MinHexScale) continue;
                        if (tiles.Count >= s.MaxCells) return null;
                        tile.Side = allowed;
                        float phase = (MathEx.Hash((uint)(tiles.Count + 1)) & 65535) * (MathHelper.TwoPi / 65536);
                        tile.PhaseSin = (float)Math.Sin(phase); tile.PhaseCos = (float)Math.Cos(phase);
                        tiles.Add(tile);
                    }
                }
                if (tiles.Count == start) return null;
            }
            ShieldMesh result = new ShieldMesh(s, tiles.ToArray()); return result.IsValid ? result : null;
        }

        private static Vector2 Project(Vector3 p, Vector3 u, Vector3 v) { return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)); }

        // Shortest route on the two unfolded adjacent triangles, never through the shield interior.
        public static float OctaLinkDistance(Vector3 p, int faceP, Vector3 q, int faceQ, Vector3 r)
        {
            if (faceP == faceQ) return Vector3.Distance(p, q);
            int difference = faceP ^ faceQ;
            if (difference != 1 && difference != 2 && difference != 4) return float.MaxValue;
            Vector3 a, b;
            if (difference == 1) { a = new Vector3(0, (faceP & 2) == 0 ? -r.Y : r.Y, 0); b = new Vector3(0, 0, (faceP & 4) == 0 ? -r.Z : r.Z); }
            else if (difference == 2) { a = new Vector3((faceP & 1) == 0 ? -r.X : r.X, 0, 0); b = new Vector3(0, 0, (faceP & 4) == 0 ? -r.Z : r.Z); }
            else { a = new Vector3((faceP & 1) == 0 ? -r.X : r.X, 0, 0); b = new Vector3(0, (faceP & 2) == 0 ? -r.Y : r.Y, 0); }
            Vector3 edge = b - a; float length = edge.Length(); edge /= length;
            float x = Vector3.Dot(p - a, edge), y = Vector3.Dot(q - a, edge);
            float h = (p - a - edge * x).Length(), k = (q - a - edge * y).Length();
            float crossing = h + k < 1e-8f ? (x + y) * 0.5f : (x * k + y * h) / (h + k);
            if (crossing < 0) return Vector3.Distance(p, a) + Vector3.Distance(q, a);
            if (crossing > length) return Vector3.Distance(p, b) + Vector3.Distance(q, b);
            return (float)Math.Sqrt((double)(x - y) * (x - y) + (double)(h + k) * (h + k));
        }
    }
}

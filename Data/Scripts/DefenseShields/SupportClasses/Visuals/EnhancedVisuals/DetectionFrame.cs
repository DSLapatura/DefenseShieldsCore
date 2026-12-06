using System;
using VRageMath;

namespace DSEnhancedVisuals
{
    // DS matrices are translation + orthogonal axis stretch + rotation, without shear.
    public sealed class DetectionFrame
    {
        public readonly MatrixD Matrix, Inverse, NormalMatrix;
        public bool IsValid { get; private set; }
        public readonly Vector3 Radii;
        public Vector3D Center { get { return Matrix.Translation; } }

        public DetectionFrame(MatrixD matrix, MatrixD inverse)
        {
            if (!matrix.IsValid() || !inverse.IsValid() || Math.Abs(matrix.M14) > 1e-10 || Math.Abs(matrix.M24) > 1e-10 ||
                Math.Abs(matrix.M34) > 1e-10 || Math.Abs(matrix.M44 - 1) > 1e-10 ||
                Math.Abs(inverse.M14) > 1e-10 || Math.Abs(inverse.M24) > 1e-10 || Math.Abs(inverse.M34) > 1e-10 || Math.Abs(inverse.M44 - 1) > 1e-10)
                return;
            Vector3D x = matrix.Right, y = matrix.Up, z = matrix.Backward;
            double a = x.Length(), b = y.Length(), c = z.Length();
            if (a < 0.0001 || b < 0.0001 || c < 0.0001 || a > 1000000 || b > 1000000 || c > 1000000)
                return;
            x /= a; y /= b; z /= c;
            if (Math.Abs(Vector3D.Dot(x, y)) > 1e-6 || Math.Abs(Vector3D.Dot(x, z)) > 1e-6 || Math.Abs(Vector3D.Dot(y, z)) > 1e-6 || Vector3D.Dot(Vector3D.Cross(x, y), z) < 0.999999)
                return;
            // Check basis vectors and the centre separately to tolerate distant world coordinates.
            double tolerance = Math.Max(0.00001, matrix.Translation.Length() * 2e-15 / Math.Min(a, Math.Min(b, c)));
            if (Vector3D.Transform(matrix.Translation, inverse).Length() > tolerance ||
                Vector3D.Distance(Vector3D.TransformNormal(matrix.Right, inverse), Vector3D.Right) > 1e-6 ||
                Vector3D.Distance(Vector3D.TransformNormal(matrix.Up, inverse), Vector3D.Up) > 1e-6 ||
                Vector3D.Distance(Vector3D.TransformNormal(matrix.Backward, inverse), Vector3D.Backward) > 1e-6)
                return;
            Matrix = matrix; Inverse = inverse; NormalMatrix = MatrixD.Transpose(inverse);
            Radii = new Vector3((float)a, (float)b, (float)c); IsValid = true;
        }

        private DetectionFrame(MatrixD matrix, MatrixD inverse, Vector3 radii)
        { Matrix = matrix; Inverse = inverse; NormalMatrix = MatrixD.Transpose(inverse); Radii = radii; IsValid = true; }

        // Old geometry remains regular while a new nonuniform shape is being built.
        public DetectionFrame ForMesh(Vector3 radii)
        {
            if (radii == Radii) return this;
            Vector3D ratio = new Vector3D(radii.X / (double)Radii.X, radii.Y / (double)Radii.Y, radii.Z / (double)Radii.Z);
            MatrixD scale = MatrixD.CreateScale(ratio), undo = MatrixD.CreateScale(new Vector3D(1 / ratio.X, 1 / ratio.Y, 1 / ratio.Z));
            return new DetectionFrame(scale * Matrix, Inverse * undo, radii);
        }

        public Vector3 UnitPoint(Vector3D world) { return (Vector3)Vector3D.Transform(world, Inverse); }
        public Vector3D WorldPoint(Vector3 unit) { return Vector3D.Transform((Vector3D)unit, Matrix); }
        public Vector3 WorldNormal(Vector3 unitNormal) { return Vector3.Normalize((Vector3)Vector3D.TransformNormal((Vector3D)unitNormal, NormalMatrix)); }
        public void Tile(TileGeometry tile, float offset, out Vector3D position, out Vector3 u, out Vector3 v, out Vector3 normal)
        {
            normal = WorldNormal(tile.NQ);
            position = WorldPoint(tile.Q) + (Vector3D)normal * offset;
            u = Vector3.Normalize((Vector3)Vector3D.TransformNormal((Vector3D)tile.UQ, Matrix));
            v = Vector3.Normalize((Vector3)Vector3D.TransformNormal((Vector3D)tile.VQ, Matrix));
        }

        public static Vector3 Divide(Vector3 p, Vector3 radii) { return new Vector3(p.X / radii.X, p.Y / radii.Y, p.Z / radii.Z); }
        public static bool Near(Vector3 a, Vector3 b)
        {
            return Math.Abs(a.X - b.X) <= Math.Max(0.00001f, Math.Abs(a.X) * 0.00001f) &&
                Math.Abs(a.Y - b.Y) <= Math.Max(0.00001f, Math.Abs(a.Y) * 0.00001f) &&
                Math.Abs(a.Z - b.Z) <= Math.Max(0.00001f, Math.Abs(a.Z) * 0.00001f);
        }
    }
}

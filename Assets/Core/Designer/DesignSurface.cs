using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>Collects the faces of all placed parts of a design into one surface that can be painted.</summary>
    public sealed class DesignSurface
    {
        private const double KeyStep = 0.1;      // metres. Finer than any two faces of one part lie apart
        private const double NormalStep = 0.2;

        private readonly List<SurfaceFace> _faces = new List<SurfaceFace>();

        /// <summary>Adds a part. isCovered tells which of its sockets have another part on them, so that the caps there are left out.</summary>
        public void Add(string part, PartShape shape, DesignPlacement placement, Func<string, bool> isCovered)
        {
            var made = new SurfaceFace[shape.Faces.Count];
            for (int i = 0; i < made.Length; i++)
            {
                PartFace face = shape.Faces[i];
                if (face.Socket != null && isCovered(face.Socket)) continue;
                var corners = new Vec3[face.Corners.Length];
                for (int c = 0; c < corners.Length; c++) corners[c] = placement.Point(face.Corners[c]);
                SurfaceFace owner = face.Role == PartFaceRole.Side && face.Owner >= 0 ? made[face.Owner] : null;
                made[i] = new SurfaceFace(_faces.Count, part, face.Material, corners, KeyOf(part, face), owner, face.Role == PartFaceRole.Floor);
                _faces.Add(made[i]);
            }
        }

        public Surface Finish() { return new Surface(_faces); }

        private static string KeyOf(string part, PartFace face)
        {
            Vec3 c = face.Centre / KeyStep, n = face.Normal / NormalStep;
            return string.Join("|", part, Whole(face.Corners.Length), Whole(c.X), Whole(c.Y), Whole(c.Z), Whole(n.X), Whole(n.Y), Whole(n.Z));
        }

        private static string Whole(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
    }
}

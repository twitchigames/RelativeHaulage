using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>Collects the faces of all placed parts of a design into one surface that can be painted.</summary>
    public static class DesignSurface
    {
        private const double KeyStep = 0.1;      // metres. Finer than any two faces of one part lie apart
        private const double NormalStep = 0.2;

        // The designs on the sheets are fitted to about this size, so that panels keep their scale while a design grows.
        private const double StationSize = 2000.0, ShipSize = 250.0;

        /// <summary>How large designs of this kind usually are, in metres. It sets how fine the painted detail is.</summary>
        public static double UsualSize(DesignKind kind) { return kind == DesignKind.Ship ? ShipSize : StationSize; }

        public static Surface Of(IEnumerable<PlacedPart> parts)
        {
            var faces = new List<SurfaceFace>();
            foreach (PlacedPart part in parts) AddPart(part, faces);
            return new Surface(faces);
        }

        private static void AddPart(PlacedPart part, List<SurfaceFace> faces)
        {
            var made = new SurfaceFace[part.Faces.Count];
            for (int pass = 0; pass < 2; pass++)   // plates first, because their sides point to them
                for (int i = 0; i < made.Length; i++)
                {
                    PartFace face = part.Faces[i];
                    bool isSide = face.Role == PartFaceRole.Side;
                    if (isSide != (pass == 1)) continue;
                    made[i] = new SurfaceFace(faces.Count, part.Part.Id, face.Material, Placed(face, part.Placement), KeyOf(part.Part.Id, face),
                        isSide && face.Owner >= 0 ? made[face.Owner] : null, face.Role == PartFaceRole.Floor);
                    faces.Add(made[i]);
                }
        }

        private static Vec3[] Placed(PartFace face, DesignPlacement placement)
        {
            var corners = new Vec3[face.Corners.Length];
            for (int i = 0; i < corners.Length; i++) corners[i] = placement.Point(face.Corners[i]);
            return corners;
        }

        private static string KeyOf(string part, PartFace face)
        {
            Vec3 c = face.Centre / KeyStep, n = face.Normal / NormalStep;
            return string.Join("|", part, Whole(face.Corners.Length), Whole(c.X), Whole(c.Y), Whole(c.Z), Whole(n.X), Whole(n.Y), Whole(n.Z));
        }

        private static string Whole(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
    }
}

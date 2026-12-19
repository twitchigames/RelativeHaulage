using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The steps that change the decals of a design. Like DesignSteps, they give a new design and change nothing.</summary>
    public static class DecalSteps
    {
        /// <summary>More than this is not a design but an attempt to stop the game.</summary>
        public const int MostDecals = 200;

        /// <summary>The decal with this id, or null.</summary>
        public static Decal Find(Design design, int id)
        {
            foreach (Decal d in design.Decals) if (d.Id == id) return d;
            return null;
        }

        /// <summary>Adds decals on top of the others and gives them ids. Returns the same design if it would have too many.</summary>
        public static Design Add(Design design, params Decal[] decals)
        {
            if (design.Decals.Count + decals.Length > MostDecals) return design;
            int id = 0;
            foreach (Decal d in design.Decals) id = Math.Max(id, d.Id);
            var all = new List<Decal>(design.Decals);
            foreach (Decal d in decals) all.Add(d.WithId(++id));
            return design.WithDecals(all);
        }

        /// <summary>Puts changed decals in the place of those with the same ids.</summary>
        public static Design Replace(Design design, params Decal[] changed)
        {
            var all = new List<Decal>(design.Decals);
            foreach (Decal d in changed) all[all.FindIndex(old => old.Id == d.Id)] = d;
            return design.WithDecals(all);
        }

        public static Design Remove(Design design, params int[] ids)
        {
            var left = new List<Decal>();
            foreach (Decal d in design.Decals) if (Array.IndexOf(ids, d.Id) < 0) left.Add(d);
            return design.WithDecals(left);
        }

        /// <summary>
        /// Gives a design that was made from another one the decals of that other one. Those of a part that is gone go too, and
        /// those of a part with other sizes move to the same place on its new shape. Decals that came with new parts stay.
        /// </summary>
        public static Design CarryOver(Design from, Design to)
        {
            var carried = new List<Decal>();
            foreach (Decal d in from.Decals)
            {
                DesignPart before = from.Part(d.Part), after = to.Part(d.Part);
                if (after == null) continue;
                bool hasNewShape = !ReferenceEquals(before.Options, after.Options);
                carried.Add(hasNewShape ? d.WithSpot(d.Part, d.Spot.Moved(DesignSteps.ShapeOf(before, 0), DesignSteps.ShapeOf(after, 0))) : d);
            }
            foreach (Decal d in to.Decals) if (from.Part(d.Part) == null) carried.Add(d);
            return to.WithDecals(carried);
        }

        /// <summary>
        /// Gives a design to which mirrored copies of some parts were added the decals of the design before, and the copies those
        /// of their originals. places is where the originals lie.
        /// </summary>
        internal static Design CopyAcross(Design before, Design grown, IReadOnlyDictionary<string, string> copies, Dictionary<string, DesignPlacement> places, DesignSnap.Reflection across)
        {
            var mirrored = new List<Decal>();
            Dictionary<string, DesignPlacement> now = DesignSteps.Placements(grown);
            foreach (Decal d in before.Decals)
            {
                string copy;
                if (copies.TryGetValue(d.Part, out copy)) mirrored.Add(d.Mirrored(across, places[d.Part], copy, now[copy]));
            }
            return Add(grown.WithDecals(before.Decals), mirrored.ToArray());
        }

        // ---- Left and right ----

        private const double OnTheMiddle = 0.02, SamePlace = 0.05, FurthestOff = 0.5;   // shares of the size of a decal
        private const double SameWay = 0.9;

        /// <summary>
        /// The same decal on the other side of the design, across the plane between left and right. Null if it lies in the middle,
        /// or if there is no surface on the other side.
        /// </summary>
        public static Decal Opposite(Decal decal, IEnumerable<PlacedPart> parts, Surface surface)
        {
            var places = new Dictionary<string, DesignPlacement>();
            foreach (PlacedPart p in parts) places[p.Part.Id] = p.Placement;
            DesignPlacement home = places[decal.Part];
            var across = new DesignSnap.Reflection(Vec3.Zero, new Vec3(1, 0, 0));
            DesignSpot here = decal.Spot.Seen(home);
            Vec3 at = across.Point(here.At), outward = across.Direction(here.Out);
            if (Geometry.Distance(at, here.At) < decal.Size * OnTheMiddle) return null;
            SurfaceFace ground = null;
            double least = decal.Size * FurthestOff;
            foreach (SurfaceFace face in surface.Faces)
            {
                if (face.Owner != null || face.Normal.Dot(outward) < SameWay) continue;
                double away = Geometry.Distance(DesignSpot.ClosestOn(face.Corners, at), at);
                if (away < least) { least = away; ground = face; }
            }
            return ground != null ? decal.Mirrored(across, home, ground.Part, places[ground.Part]) : null;
        }

        /// <summary>The decal in the design that already is the mirror image of another one, or null.</summary>
        public static Decal TwinOf(Design design, Decal decal, IReadOnlyList<PlacedPart> parts, Surface surface)
        {
            Decal opposite = Opposite(decal, parts, surface);
            if (opposite == null) return null;
            foreach (Decal d in design.Decals)
                if (d.Id != decal.Id && d.Part == opposite.Part && d.Source == decal.Source && d.Name == decal.Name
                    && Geometry.Distance(d.Spot.At, opposite.Spot.At) < decal.Size * SamePlace) return d;
            return null;
        }
    }
}

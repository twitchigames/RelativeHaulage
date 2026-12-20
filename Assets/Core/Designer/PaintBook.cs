using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>One step of painting, which can be undone.</summary>
    public sealed class PaintStep
    {
        public readonly IReadOnlyList<(SurfaceFace face, Paint? before, Paint? after)> Changes;
        public PaintStep(IReadOnlyList<(SurfaceFace, Paint?, Paint?)> changes) { Changes = changes; }
    }

    /// <summary>
    /// The paint a player has put on a design. It is kept under the key of each face, so it stays when the design is built again
    /// after a change. A face without paint shows the look its part gives it.
    /// </summary>
    public sealed class PaintBook
    {
        private const int Black = 0x3c3f45, Graphite = 0x777b84, Grey = 0xb9bec6, Gold = 0xe9b13c, White = 0xffffff;

        // What the materials of the parts look like before they are painted.
        private static readonly Dictionary<string, Paint> PartLooks = new Dictionary<string, Paint>
        {
            { "black", new Paint(PaintStyle.Armor, Black) }, { "graphite", new Paint(PaintStyle.Armor, Graphite) },
            { "grey", new Paint(PaintStyle.Armor, Grey) }, { "gold", new Paint(PaintStyle.Armor, Gold) },
            { "warm_light", new Paint(PaintStyle.Residential, Graphite) }, { "core", new Paint(PaintStyle.Smooth, 0x24262b) },
            { "white_light", new Paint(PaintStyle.Light, White) }, { "red_light", new Paint(PaintStyle.Light, 0xff3a26) },
            { "green_light", new Paint(PaintStyle.Light, 0x48ff7a) }, { "yellow_light", new Paint(PaintStyle.Light, 0xffd21f) }, { "fire_light", new Paint(PaintStyle.Light, 0xff8420) },
            { "blue_light", new Paint(PaintStyle.Light, 0x48b4ff) }, { "solar", new Paint(PaintStyle.Smooth, 0x0c1c4a) },
            { PartsMaterials.White, new Paint(PaintStyle.Armor, 0xe4e6ea) }, { PartsMaterials.Glass, new Paint(PaintStyle.Windows, 0x2a6275) },
            { PartsMaterials.Garden, new Paint(PaintStyle.Greenhouse, 0x3f8f45) }
        };
        private static readonly Paint UnknownLook = new Paint(PaintStyle.Armor, Graphite);

        private readonly Dictionary<string, Paint> _paint = new Dictionary<string, Paint>();

        public int Count { get { return _paint.Count; } }

        /// <summary>The paint a player put on a face, or null.</summary>
        public Paint? Own(SurfaceFace face)
        {
            Paint paint;
            return _paint.TryGetValue(face.Key, out paint) ? paint : (Paint?)null;
        }

        /// <summary>What a face shows: its own paint, else the paint of the plate it is a side of, else the look of its part.</summary>
        public Paint Shown(SurfaceFace face)
        {
            Paint? own = Own(face);
            if (own.HasValue) return own.Value;
            Paint? plate = face.Owner != null ? Own(face.Owner) : null;
            if (plate.HasValue) return new Paint(plate.Value.Style == PaintStyle.Light ? PaintStyle.Light : PaintStyle.Smooth, plate.Value.Colour);
            return LookOf(face.Material);
        }

        /// <summary>Whether a material of the parts has a look of its own.</summary>
        public static bool Knows(string material) { return PartLooks.ContainsKey(material); }

        private static Paint LookOf(string material)
        {
            Paint look;
            return PartLooks.TryGetValue(material ?? "", out look) ? look : UnknownLook;
        }

        /// <summary>Paints faces. change gets what a face shows now and gives its new paint, or null for its first look. Returns null if nothing changed.</summary>
        public PaintStep Apply(IEnumerable<SurfaceFace> faces, Func<SurfaceFace, Paint, Paint?> change)
        {
            var changes = new List<(SurfaceFace, Paint?, Paint?)>();
            foreach (SurfaceFace face in faces)
            {
                Paint? before = Own(face), after = change(face, Shown(face));
                if (Nullable.Equals(before, after)) continue;
                Set(face, after);
                changes.Add((face, before, after));
            }
            return changes.Count > 0 ? new PaintStep(changes) : null;
        }

        public void Undo(PaintStep step)
        {
            for (int i = step.Changes.Count - 1; i >= 0; i--) Set(step.Changes[i].face, step.Changes[i].before);
        }

        public void Redo(PaintStep step)
        {
            foreach ((SurfaceFace face, Paint? before, Paint? after) in step.Changes) Set(face, after);
        }

        private void Set(SurfaceFace face, Paint? paint)
        {
            if (paint.HasValue) _paint[face.Key] = paint.Value;
            else _paint.Remove(face.Key);
        }

        /// <summary>Whether a player painted any of these faces.</summary>
        internal bool HasAny(IEnumerable<SurfaceFace> faces)
        {
            foreach (SurfaceFace face in faces) if (Own(face).HasValue) return true;
            return false;
        }

        /// <summary>The same paint for a simpler model of the same design, which is used from far away.</summary>
        public PaintBook For(Surface detailed, Surface simple)
        {
            var book = new PaintBook();
            if (Count == 0) return book;
            foreach (SurfaceFace face in simple.Faces)
            {
                if (!Surface.IsMain(face)) continue;
                SurfaceFace counterpart = detailed.Counterpart(face);
                Paint? own = counterpart != null ? Own(counterpart) : null;
                if (own.HasValue) book._paint[face.Key] = own.Value;
            }
            return book;
        }

        // ---- Files ----

        /// <summary>The paint as names and texts for a design file. Only faces that exist are written, so paint on removed parts is left out.</summary>
        public Dictionary<string, object> Save(Surface surface)
        {
            var saved = new Dictionary<string, object>();
            foreach (SurfaceFace face in surface.Faces)
            {
                Paint? own = Own(face);
                if (own.HasValue) saved[face.Key] = own.Value.ToString();
            }
            return saved;
        }

        /// <summary>Reads what Save wrote. Anything that is not paint is skipped, because a file can come from anybody.</summary>
        public static PaintBook Load(IDictionary<string, object> saved)
        {
            var book = new PaintBook();
            if (saved == null) return book;
            foreach (KeyValuePair<string, object> pair in saved)
            {
                Paint paint;
                if (Paint.TryParse(pair.Value as string, out paint)) book._paint[pair.Key] = paint;
            }
            return book;
        }
    }
}

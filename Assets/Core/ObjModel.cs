using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// A model read from a Wavefront .obj file: positions, and normals and texture coordinates when every face has them, with
    /// every face cut into triangles. Materials and groups are ignored, so a model comes out as one mesh. The numbers are as
    /// the file has them (right-handed). No Unity code, so it can be tested.
    /// </summary>
    public sealed class ObjModel
    {
        /// <summary>Three numbers (x, y, z) per vertex.</summary>
        public float[] Positions = new float[0];
        /// <summary>Three numbers per vertex, or null if some face vertex had no normal.</summary>
        public float[] Normals;
        /// <summary>Two numbers (u, v) per vertex, or null if some face vertex had no texture coordinate.</summary>
        public float[] Uvs;
        /// <summary>Three vertex numbers per triangle.</summary>
        public int[] Triangles = new int[0];
        /// <summary>Faces that were skipped because they pointed at a vertex that does not exist, or had fewer than three corners.</summary>
        public int SkippedFaces;

        public int VertexCount { get { return Positions.Length / 3; } }

        private static bool Float(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>Resolves a 1-based index, or a negative one counted back from the end, to a 0-based one. -1 if it is not there.</summary>
        private static int Resolve(string text, int count)
        {
            if (text.Length == 0) return -2;   // left out, which is allowed for texture coordinates and normals
            int n;
            if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) || n == 0) return -1;
            int index = n > 0 ? n - 1 : count + n;
            return index >= 0 && index < count ? index : -1;
        }

        public static ObjModel Parse(string text)
        {
            var p = new List<float>();     // positions in the file
            var n = new List<float>();
            var t = new List<float>();
            var outP = new List<float>();
            var outN = new List<float>();
            var outT = new List<float>();
            var tris = new List<int>();
            var seen = new Dictionary<string, int>();
            bool allNormals = true, allUvs = true;
            int skipped = 0;

            string[] lines = (text ?? "").TrimStart('\uFEFF').Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float a, b, c;
                switch (w[0])
                {
                    case "v":
                        if (w.Length >= 4 && Float(w[1], out a) && Float(w[2], out b) && Float(w[3], out c)) { p.Add(a); p.Add(b); p.Add(c); }
                        break;
                    case "vn":
                        if (w.Length >= 4 && Float(w[1], out a) && Float(w[2], out b) && Float(w[3], out c)) { n.Add(a); n.Add(b); n.Add(c); }
                        break;
                    case "vt":
                        if (w.Length >= 3 && Float(w[1], out a) && Float(w[2], out b)) { t.Add(a); t.Add(b); }
                        break;
                    case "f":
                    {
                        var corner = new List<int>();
                        bool bad = false;
                        for (int i = 1; i < w.Length && !bad; i++)
                        {
                            string[] part = w[i].Split('/');
                            int vi = Resolve(part[0], p.Count / 3);
                            int ti = part.Length > 1 ? Resolve(part[1], t.Count / 2) : -2;
                            int ni = part.Length > 2 ? Resolve(part[2], n.Count / 3) : -2;
                            if (vi < 0 || ti == -1 || ni == -1) { bad = true; break; }

                            string key = vi + "/" + ti + "/" + ni;
                            int vertex;
                            if (!seen.TryGetValue(key, out vertex))
                            {
                                vertex = outP.Count / 3;
                                seen[key] = vertex;
                                outP.Add(p[vi * 3]); outP.Add(p[vi * 3 + 1]); outP.Add(p[vi * 3 + 2]);
                                if (ni >= 0) { outN.Add(n[ni * 3]); outN.Add(n[ni * 3 + 1]); outN.Add(n[ni * 3 + 2]); }
                                else { allNormals = false; outN.Add(0f); outN.Add(0f); outN.Add(0f); }
                                if (ti >= 0) { outT.Add(t[ti * 2]); outT.Add(t[ti * 2 + 1]); }
                                else { allUvs = false; outT.Add(0f); outT.Add(0f); }
                            }
                            corner.Add(vertex);
                        }
                        if (bad || corner.Count < 3) { skipped++; break; }
                        for (int i = 1; i + 1 < corner.Count; i++) { tris.Add(corner[0]); tris.Add(corner[i]); tris.Add(corner[i + 1]); }
                        break;
                    }
                }
            }

            var model = new ObjModel();
            model.Positions = outP.ToArray();
            model.Normals = allNormals && outN.Count > 0 ? outN.ToArray() : null;
            model.Uvs = allUvs && outT.Count > 0 ? outT.ToArray() : null;
            model.Triangles = tris.ToArray();
            model.SkippedFaces = skipped;
            return model;
        }
    }
}

using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Breaks text into lines for the cockpit panels, whose letters all have the same width.</summary>
    public static class TextWrap
    {
        /// <summary>
        /// Lines of at most a width in characters, broken at spaces where it can. A word longer than a line is cut. Newlines in
        /// the text start new lines.
        /// </summary>
        public static List<string> Lines(string text, int width)
        {
            var lines = new List<string>();
            foreach (string para in (text ?? "").Split('\n'))
            {
                string rest = para.Trim();
                while (rest.Length > width)
                {
                    int cut = rest.LastIndexOf(' ', width);
                    if (cut <= 0) cut = width;
                    lines.Add(rest.Substring(0, cut).TrimEnd());
                    rest = rest.Substring(cut).TrimStart();
                }
                lines.Add(rest);
            }
            return lines;
        }
    }
}

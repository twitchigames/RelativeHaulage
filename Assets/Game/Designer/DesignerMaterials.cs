using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Makes one Unity material for every style and colour in use, and shares it between all parts. The pictures of a style are
/// loaded the first time it is used. They are in Resources/Designer, made by the sheet script of the designer.
/// </summary>
public sealed class DesignerMaterials
{
    private const string Folder = "Designer/";
    // A finished material from the project, so that a build of the game includes the shader with everything these materials use.
    private const string TemplateName = Folder + "Surface";

    private static readonly string[] Kinds = { "base", "normal", "mask", "emit" };

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColour = Shader.PropertyToID("_BaseColor"), NormalMap = Shader.PropertyToID("_BumpMap"),
        MetalMap = Shader.PropertyToID("_MetallicGlossMap"), OcclusionMap = Shader.PropertyToID("_OcclusionMap"), EmissionMap = Shader.PropertyToID("_EmissionMap"), EmissionColour = Shader.PropertyToID("_EmissionColor");

    private readonly Material _template = Resources.Load<Material>(TemplateName);
    private readonly Dictionary<(PaintStyle, int), Material> _made = new Dictionary<(PaintStyle, int), Material>();

    /// <summary>Whether the pictures and the template are in the project.</summary>
    public bool IsReady { get { return _template != null; } }

    /// <summary>
    /// Reads the pictures of some styles in the background, so that making the materials afterwards takes no time. This is for
    /// the flight, which must not stutter. Without it, everything is read at the moment that it is needed. alsoNeeded can name
    /// other files in a Resources folder.
    /// </summary>
    public static async Task Prepare(IEnumerable<PaintStyle> styles, params string[] alsoNeeded)
    {
        IEnumerable<string> pictures = styles.Distinct().SelectMany(style => Kinds.Select(kind => PictureName(style, kind)));
        foreach (string name in alsoNeeded.Append(TemplateName).Concat(pictures)) await Resources.LoadAsync(name);
    }

    public Material Get(PaintStyle style, int colour)
    {
        Material material;
        if (_made.TryGetValue((style, colour), out material)) return material;
        material = new Material(_template) { name = style + " #" + colour.ToString("x6") };
        Color tint = ToColour(colour);
        Texture mask = Picture(style, "mask"), glow = Picture(style, "emit");
        material.SetTexture(BaseMap, Picture(style, "base"));
        material.SetColor(BaseColour, tint);
        material.SetTexture(NormalMap, Picture(style, "normal"));
        material.SetTexture(MetalMap, mask);
        material.SetTexture(OcclusionMap, mask);
        material.SetTexture(EmissionMap, glow);
        material.SetColor(EmissionColour, glow == null ? Color.black : style == PaintStyle.Light ? tint : Color.white);   // a lamp shines in its own colour, a window always warm
        _made[(style, colour)] = material;
        return material;
    }

    /// <summary>A picture of a style, or null if the style has none of this kind.</summary>
    public static Texture2D Picture(PaintStyle style, string kind)
    {
        return Resources.Load<Texture2D>(PictureName(style, kind));
    }

    private static string PictureName(PaintStyle style, string kind) { return Folder + style.ToString().ToLowerInvariant() + "_" + kind; }

    public static Color ToColour(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

    public static int FromColour(Color colour)
    {
        Color32 c = colour;
        return c.r << 16 | c.g << 8 | c.b;
    }

    public void Dispose()
    {
        foreach (Material material in _made.Values) Object.Destroy(material);
        _made.Clear();
    }
}

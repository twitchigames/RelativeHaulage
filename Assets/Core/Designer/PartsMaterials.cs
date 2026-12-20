using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>How a material looks before it is painted. Colours are linear, from 0 to 1.</summary>
    public sealed class PartMaterial
    {
        public readonly string Name;
        public readonly double Red, Green, Blue, Metallic, Roughness;
        /// <summary>A lamp gives light in its own colour.</summary>
        public readonly bool Glows;

        public PartMaterial(string name, double red, double green, double blue, double metallic, double roughness, bool glows)
        {
            Name = name;
            Red = red;
            Green = green;
            Blue = blue;
            Metallic = metallic;
            Roughness = roughness;
            Glows = glows;
        }
    }

    /// <summary>
    /// The materials that parts are made of. The names and the looks are those of the finished ZTI stations. The lamps are
    /// bright in the colour itself, because the game's model loader passes over the strength of a light.
    /// </summary>
    public static class PartsMaterials
    {
        public const string Black = "black", Graphite = "graphite", Grey = "grey", Gold = "gold", Groove = "core";
        public const string WarmLight = "warm_light", WhiteLight = "white_light", RedLight = "red_light", BlueLight = "blue_light", GreenLight = "green_light", YellowLight = "yellow_light";
        /// <summary>The orange glow of a hot engine. WarmLight is for rooms: it gets windows.</summary>
        public const string FireLight = "fire_light";
        /// <summary>The dark blue cells of a solar panel.</summary>
        public const string Solar = "solar";
        /// <summary>White enamel, dark blue glass, and plants that grow in the open or under glass.</summary>
        public const string White = "white", Glass = "glass", Garden = "garden";

        public static readonly IReadOnlyList<PartMaterial> All = new[]
        {
            new PartMaterial(Black, .012, .013, .016, .6, .38, false),
            new PartMaterial(Graphite, .05, .053, .06, .6, .45, false),
            new PartMaterial(Grey, .34, .35, .37, .3, .5, false),
            new PartMaterial(Gold, .60, .36, .10, .9, .35, false),
            new PartMaterial(Groove, .008, .008, .01, 0, .9, false),
            new PartMaterial(WarmLight, 1, .55, .2, 0, .5, true),
            new PartMaterial(WhiteLight, .85, .93, 1, 0, .5, true),
            new PartMaterial(RedLight, 1, .04, .02, 0, .5, true),
            new PartMaterial(BlueLight, .05, .22, 1, 0, .5, true),
            new PartMaterial(GreenLight, .08, 1, .22, 0, .5, true),
            new PartMaterial(YellowLight, 1, .72, .05, 0, .5, true),
            new PartMaterial(FireLight, 1, .24, .03, 0, .5, true),
            new PartMaterial(Solar, .012, .03, .11, .7, .25, false),
            new PartMaterial(White, .70, .71, .72, .1, .45, false),
            new PartMaterial(Glass, .06, .17, .24, .5, .12, false),
            new PartMaterial(Garden, .05, .20, .035, 0, .8, false)
        };

        /// <summary>The material with this name, or null.</summary>
        public static PartMaterial Find(string name)
        {
            foreach (PartMaterial m in All) if (m.Name == name) return m;
            return null;
        }
    }
}

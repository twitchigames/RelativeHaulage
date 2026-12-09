using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>One star from the baked catalogue. Positions are at epoch J2000 in the equatorial frame.</summary>
    public readonly struct Star
    {
        /// <summary>Id in the HYG catalogue, for tracing a star back to the source data.</summary>
        public readonly int HygId;

        /// <summary>Position at the catalogue epoch, in light-years.</summary>
        public readonly Vec3 Position;

        /// <summary>Velocity in the galaxy frame, in light-years per year (a fraction of c).</summary>
        public readonly Vec3 Velocity;

        public readonly float AbsoluteMagnitude;

        /// <summary>B-V colour index. Where the source had none it is set to about 0.65 and ColourMissing is true.</summary>
        public readonly float ColourIndex;

        /// <summary>True when the radial velocity was missing in the source and was estimated by the baker.</summary>
        public readonly bool VelocityEstimated;

        public readonly bool ColourMissing;

        /// <summary>Proper name such as "Barnard's Star", or null if the star has none.</summary>
        public readonly string Name;

        /// <summary>True when Name is a real proper name (Sirius, Vega) rather than a catalogue designation (HD 12345).</summary>
        public readonly bool ProperNamed;

        public Star(int hygId, Vec3 position, Vec3 velocity, float absMag, float colourIndex,
                    bool velocityEstimated, bool colourMissing, string name, bool properNamed = false)
        {
            ProperNamed = properNamed;
            HygId = hygId;
            Position = position;
            Velocity = velocity;
            AbsoluteMagnitude = absMag;
            ColourIndex = colourIndex;
            VelocityEstimated = velocityEstimated;
            ColourMissing = colourMissing;
            Name = name;
        }

        /// <summary>Where the star is at the given time, in years since the catalogue epoch (straight-line motion).</summary>
        public Vec3 PositionAt(double timeYears)
        {
            return Position + Velocity * timeYears;
        }
    }

    /// <summary>
    /// The baked star catalogue (see SourceData/BakeStars.py for the file layout).
    /// Index 0 is always Sol, and the rest are ordered nearest first.
    /// </summary>
    public sealed class StarCatalogue
    {
        public const int SolIndex = 0;

        private const int FormatVersion = 1;
        private const int MaxStars = 10000000;

        private readonly Star[] _stars;
        private readonly Dictionary<string, int> _byName;
        private readonly int[] _properNamed;

        private StarCatalogue(Star[] stars, Dictionary<string, int> byName)
        {
            _stars = stars;
            _byName = byName;

            var list = new List<int>();
            for (int i = 0; i < stars.Length; i++)
                if (stars[i].ProperNamed) list.Add(i);
            _properNamed = list.ToArray();
        }

        /// <summary>Indices of the stars that have a real proper name, in catalogue order (nearest first).</summary>
        public int[] ProperNamed { get { return _properNamed; } }

        public int Count { get { return _stars.Length; } }

        public Star this[int index] { get { return _stars[index]; } }

        /// <summary>Look a star up by proper name, ignoring case.</summary>
        public bool TryFindByName(string name, out int index)
        {
            return _byName.TryGetValue(name, out index);
        }

        /// <summary>Read the catalogue from the raw bytes of stars.bytes.</summary>
        public static StarCatalogue Load(byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");

            using (var stream = new MemoryStream(data))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                byte[] magic = reader.ReadBytes(4);
                if (magic.Length != 4 || magic[0] != (byte)'S' || magic[1] != (byte)'T'
                    || magic[2] != (byte)'R' || magic[3] != (byte)'S')
                    throw new InvalidDataException("Not a star catalogue file (bad header).");

                int version = reader.ReadInt32();
                if (version != FormatVersion)
                    throw new InvalidDataException("Unsupported star catalogue version " + version + ".");

                int count = reader.ReadInt32();
                if (count < 0 || count > MaxStars)
                    throw new InvalidDataException("Star count out of range: " + count + ".");

                var positions = new Vec3[count];
                var velocities = new Vec3[count];
                var absMags = new float[count];
                var colours = new float[count];
                var ids = new int[count];
                var flags = new byte[count];

                for (int i = 0; i < count; i++)
                {
                    positions[i] = new Vec3(reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble());
                    velocities[i] = new Vec3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    absMags[i] = reader.ReadSingle();
                    colours[i] = reader.ReadSingle();
                    ids[i] = reader.ReadInt32();
                    flags[i] = reader.ReadByte();
                }

                var names = new string[count];
                int nameCount = reader.ReadInt32();
                for (int n = 0; n < nameCount; n++)
                {
                    int starIndex = reader.ReadInt32();
                    int length = reader.ReadByte();
                    string name = Encoding.UTF8.GetString(reader.ReadBytes(length));
                    if (starIndex < 0 || starIndex >= count)
                        throw new InvalidDataException("Name refers to a star that does not exist.");
                    names[starIndex] = name;
                }

                var stars = new Star[count];
                var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < count; i++)
                {
                    stars[i] = new Star(ids[i], positions[i], velocities[i], absMags[i], colours[i],
                                        (flags[i] & 1) != 0, (flags[i] & 2) != 0, names[i], (flags[i] & 4) != 0);
                    if (names[i] != null && !byName.ContainsKey(names[i]))
                        byName.Add(names[i], i);
                }

                return new StarCatalogue(stars, byName);
            }
        }
    }
}

using System;
using System.IO;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The rules for the pictures that players put in the Decals folder of a faction. Such a file can come from anybody, so it is
    /// checked before the game opens it: a small file can hold a picture that is too large for the memory. No Unity code, so it
    /// can be tested.
    /// </summary>
    public static class DecalPictureFile
    {
        public const string Extension = ".png";
        public const int MostPictures = 32;
        public const int MostBytes = 4 * 1024 * 1024;
        public const int LargestSide = 2048;

        private static readonly string TooManyBytes = "is larger than " + MostBytes / (1024 * 1024) + " MB.";

        private static readonly byte[] Signature = { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 };
        private const int HeaderLength = 13, AroundChunk = 12;   // a chunk is its length, its name, its content and a checksum
        private static readonly uint[] CheckTable = MakeCheckTable();

        /// <summary>Whether a name can be the name of a picture in the folder itself.</summary>
        public static bool IsName(string name)
        {
            return FactionFolder.IsSafeName(name) && name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>What is wrong with a file on the disk, or null. It is not opened if it is too large.</summary>
        public static string ProblemIn(string path) { return new FileInfo(path).Length > MostBytes ? TooManyBytes : ProblemWith(File.ReadAllBytes(path)); }

        /// <summary>What is wrong with the content of a file, to show to the player, or null.</summary>
        public static string ProblemWith(byte[] file)
        {
            if (file.Length > MostBytes) return TooManyBytes;
            for (int i = 0; i < Signature.Length; i++) if (file.Length <= i || file[i] != Signature[i]) return "is not a PNG picture.";
            bool isFirst = true;
            for (long at = Signature.Length; at + AroundChunk <= file.Length;)
            {
                long length = Number(file, at);
                string name = "" + (char)file[at + 4] + (char)file[at + 5] + (char)file[at + 6] + (char)file[at + 7];
                if (length > file.Length - at - AroundChunk || Number(file, at + 8 + length) != Check(file, at + 4, length + 4)) return Damaged;
                if (isFirst)
                {
                    if (name != "IHDR" || length != HeaderLength) return Damaged;
                    long wide = Number(file, at + 8), high = Number(file, at + 12);
                    if (wide < 1 || high < 1) return Damaged;
                    if (wide > LargestSide || high > LargestSide) return "is larger than " + LargestSide + " by " + LargestSide + " pixels.";
                }
                if (name == "IEND") return null;
                isFirst = false;
                at += AroundChunk + length;
            }
            return Damaged;
        }

        private const string Damaged = "is damaged.";

        private static uint Number(byte[] file, long at) { return (uint)(file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3]); }

        /// <summary>The checksum of PNG files (CRC-32).</summary>
        private static uint Check(byte[] file, long from, long length)
        {
            uint check = 0xFFFFFFFF;
            for (long i = from; i < from + length; i++) check = CheckTable[(check ^ file[i]) & 0xFF] ^ check >> 8;
            return ~check;
        }

        private static uint[] MakeCheckTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ value >> 1 : value >> 1;
                table[i] = value;
            }
            return table;
        }
    }
}

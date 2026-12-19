using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class MaterialJointsTests
    {
        private const int White = 0xFFFFFF, Red = 0xD32A20, Black = 0x3C3F45;

        private static readonly Bend[] Bends = (Bend[])Enum.GetValues(typeof(Bend));

        /// <summary>Every two different paints, in every shape of joint.</summary>
        private static IEnumerable<(Paint a, Paint b, Bend bend, bool groove)> AllJoints()
        {
            var paints = new List<Paint>();
            foreach (PaintStyle style in Enum.GetValues(typeof(PaintStyle))) foreach (int colour in new[] { White, Red }) paints.Add(new Paint(style, colour));
            foreach (Paint a in paints) foreach (Paint b in paints) foreach (Bend bend in Bends) foreach (bool groove in new[] { false, true })
                if (!a.SameMaterial(b)) yield return (a, b, bend, groove);
        }

        private static Trim? Flat(PaintStyle mine, PaintStyle theirs) { return MaterialJoints.Between(new Paint(mine, White), new Paint(theirs, Black), Bend.Flat, false); }

        [Test]
        public void TheSameMaterial_NeverGetsATrim()
        {
            foreach (PaintStyle style in Enum.GetValues(typeof(PaintStyle))) foreach (Bend bend in Bends) foreach (bool groove in new[] { false, true })
                Assert.That(MaterialJoints.Between(new Paint(style, Red, 1, 0), new Paint(style, Red, 2, 3), bend, groove), Is.Null, style.ToString());
        }

        [Test]
        public void NoPair_GetsATrimOnBothSides()
        {
            foreach ((Paint a, Paint b, Bend bend, bool groove) in AllJoints())
                Assert.That(MaterialJoints.Between(a, b, bend, groove).HasValue && MaterialJoints.Between(b, a, bend, groove).HasValue, Is.False, a + " / " + b);
        }

        [Test]
        public void EveryFlatPair_IsJoinedByOneTrim()
        {
            foreach ((Paint a, Paint b, Bend bend, bool groove) in AllJoints())
                if (bend == Bend.Flat && !groove) Assert.That(MaterialJoints.Between(a, b, bend, groove) ?? MaterialJoints.Between(b, a, bend, groove), Is.Not.Null, a + " / " + b);
        }

        [Test]
        public void Trims_AreThinAndNeverGlow()
        {
            foreach ((Paint a, Paint b, Bend bend, bool groove) in AllJoints())
            {
                Trim? trim = MaterialJoints.Between(a, b, bend, groove);
                if (!trim.HasValue) continue;
                Assert.That(trim.Value.Width, Is.InRange(0.05, 0.2));
                Assert.That(trim.Value.Style, Is.Not.EqualTo(PaintStyle.Light));
                Assert.That(trim.Value.Colour, Is.InRange(0, 0xFFFFFF));
            }
        }

        [Test]
        public void Glass_WearsAFrame_AlsoAcrossAGap()
        {
            foreach (PaintStyle glass in new[] { PaintStyle.Windows, PaintStyle.Residential, PaintStyle.Greenhouse })
            {
                Assert.That(Flat(glass, PaintStyle.Armor).Value.Style, Is.EqualTo(PaintStyle.Frame));
                Assert.That(Flat(PaintStyle.Armor, glass), Is.Null);
                Assert.That(MaterialJoints.Between(new Paint(glass, White), new Paint(PaintStyle.Armor, Red), Bend.Ridge, true), Is.Not.Null);
            }
        }

        [Test]
        public void ALamp_NeverWearsATrim_ButItsSurroundingsDo()
        {
            foreach (PaintStyle style in Enum.GetValues(typeof(PaintStyle)))
            {
                if (style == PaintStyle.Light) continue;
                Assert.That(Flat(PaintStyle.Light, style), Is.Null, style.ToString());
                Assert.That(Flat(style, PaintStyle.Light).Value.Style, Is.EqualTo(PaintStyle.Frame), style.ToString());
            }
        }

        [Test]
        public void Armour_IsBoltedOntoStructure_InItsOwnColour()
        {
            Trim lip = MaterialJoints.Between(new Paint(PaintStyle.Armor, Red), new Paint(PaintStyle.Industrial, White), Bend.Flat, false).Value;
            Assert.That(lip.Style, Is.EqualTo(PaintStyle.Lip));
            Assert.That(lip.Colour, Is.EqualTo(Red));
        }

        [Test]
        public void WhatIsNextToARadiator_GetsAHeatShield()
        {
            Assert.That(Flat(PaintStyle.Armor, PaintStyle.Radiator).Value.Style, Is.EqualTo(PaintStyle.Heat));
            Assert.That(Flat(PaintStyle.Radiator, PaintStyle.Armor), Is.Null);
        }

        [Test]
        public void TwoColoursOfArmour_NeedNoSealAtACornerOrAGap()
        {
            Paint white = new Paint(PaintStyle.Armor, White), red = new Paint(PaintStyle.Armor, Red);
            foreach ((Bend bend, bool groove) in new[] { (Bend.Ridge, false), (Bend.Valley, false), (Bend.Flat, true) })
            {
                Assert.That(MaterialJoints.Between(white, red, bend, groove), Is.Null);
                Assert.That(MaterialJoints.Between(red, white, bend, groove), Is.Null);
            }
        }
    }
}

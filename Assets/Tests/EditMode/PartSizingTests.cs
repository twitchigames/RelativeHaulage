using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class PartSizingTests
    {
        private static readonly PartOption Size = new PartOption("size", "Size", 100, 5000, 20, 300);

        [Test]
        public void StepsGrowWithTheSize()
        {
            double small = PartSizing.Next(Size, 100, 1) - 100, large = PartSizing.Next(Size, 2000, 1) - 2000;
            Assert.GreaterOrEqual(small, 20);
            Assert.Greater(large, small * 5);
        }

        [Test]
        public void EveryStepChangesSomethingUntilTheLimit()
        {
            double value = Size.Min;
            int steps = 0;
            while (PartSizing.CanGrow(Size, value)) { double next = PartSizing.Next(Size, value, 1); Assert.Greater(next, value); value = next; steps++; }
            Assert.AreEqual(Size.Max, value);
            Assert.Less(steps, 40, "from smallest to largest must not take forever");
            while (PartSizing.CanShrink(Size, value)) { double next = PartSizing.Next(Size, value, -1); Assert.Less(next, value); value = next; }
            Assert.AreEqual(Size.Min, value);
        }

        [TestCase("pole", true)]
        [TestCase("drum", true)]
        [TestCase("hull", true)]
        [TestCase("deck", false)]
        public void LongPartsHaveTwoEnds(string type, bool expected)
        {
            PartType part = PartsLibrary.Find(type);
            PartSocket one, other;
            Assert.AreEqual(expected, PartSizing.LengthOf(part) != null && PartSizing.TryGetEnds(part.Shape(new Dictionary<string, double>(), 0), out one, out other));
        }
    }
}

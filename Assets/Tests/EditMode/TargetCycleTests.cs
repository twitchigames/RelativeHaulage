using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class TargetCycleTests
    {
        // Codes 10, 20, 30, 40 at distances 1, 2, 3, 4, deliberately not in order in the list.
        private static List<TargetEntry> Entries()
        {
            return new List<TargetEntry>
            {
                new TargetEntry(30, 3.0), new TargetEntry(10, 1.0), new TargetEntry(40, 4.0), new TargetEntry(20, 2.0)
            };
        }

        private static int Step(List<TargetEntry> e, int current, double distance, int dir)
        {
            int code;
            Assert.That(TargetCycle.Next(e, true, current, distance, dir, out code), Is.True);
            return code;
        }

        [Test]
        public void NextGoesToTheNextFarther_AndPreviousToTheNextNearer()
        {
            Assert.That(Step(Entries(), 20, 2.0, +1), Is.EqualTo(30));
            Assert.That(Step(Entries(), 20, 2.0, -1), Is.EqualTo(10));
        }

        [Test]
        public void WithNoTargetNextIsTheNearestAndPreviousTheFarthest()
        {
            int code;
            TargetCycle.Next(Entries(), false, 0, 0.0, +1, out code);
            Assert.That(code, Is.EqualTo(10));
            TargetCycle.Next(Entries(), false, 0, 0.0, -1, out code);
            Assert.That(code, Is.EqualTo(40));
        }

        [Test]
        public void ItWrapsAtBothEnds()
        {
            Assert.That(Step(Entries(), 40, 4.0, +1), Is.EqualTo(10));
            Assert.That(Step(Entries(), 10, 1.0, -1), Is.EqualTo(40));
        }

        [Test]
        public void ATargetNotInTheListIsSteppedFromWhereItWouldSit()
        {
            Assert.That(Step(Entries(), 99, 2.5, +1), Is.EqualTo(30));
            Assert.That(Step(Entries(), 99, 2.5, -1), Is.EqualTo(20));
            Assert.That(Step(Entries(), 99, 9.0, +1), Is.EqualTo(10));   // beyond the farthest: wraps
        }

        [Test]
        public void EntriesAtTheSameDistanceKeepAFixedOrderByCode()
        {
            var e = new List<TargetEntry> { new TargetEntry(7, 5.0), new TargetEntry(3, 5.0), new TargetEntry(9, 5.0) };
            Assert.That(Step(e, 3, 5.0, +1), Is.EqualTo(7));
            Assert.That(Step(e, 7, 5.0, +1), Is.EqualTo(9));
            Assert.That(Step(e, 7, 5.0, -1), Is.EqualTo(3));
        }

        [Test]
        public void TheCurrentTargetItselfIsSkipped()
        {
            var e = new List<TargetEntry> { new TargetEntry(1, 1.0) };
            Assert.That(Step(e, 1, 1.0, +1), Is.EqualTo(1));   // the only entry: wraps back to itself
        }

        [Test]
        public void AnEmptyListGivesNothing()
        {
            int code;
            Assert.That(TargetCycle.Next(new List<TargetEntry>(), false, 0, 0.0, +1, out code), Is.False);
        }

        [Test]
        public void ArrivingAtAStarPutsItsStationNextToItInTheOrder()
        {
            // Tolman 0.0, Proxima star 4.0e-3, Proxima station 4.1e-3, Sol 3.0. From Tolman, stepping toward nearer goes nowhere
            // (wraps) and stepping farther goes star, station, Sol: the order that was asked for.
            const int Tolman = 3, ProximaStar = 2, ProximaStation = -1 - 1, Sol = 0;
            var e = new List<TargetEntry>
            {
                new TargetEntry(Sol, 3.0), new TargetEntry(Tolman, 0.0), new TargetEntry(ProximaStation, 4.1e-3), new TargetEntry(ProximaStar, 4.0e-3)
            };
            int c = Step(e, Tolman, 0.0, +1);
            Assert.That(c, Is.EqualTo(ProximaStar));
            c = Step(e, c, 4.0e-3, +1);
            Assert.That(c, Is.EqualTo(ProximaStation));
            c = Step(e, c, 4.1e-3, +1);
            Assert.That(c, Is.EqualTo(Sol));
        }
    }
}

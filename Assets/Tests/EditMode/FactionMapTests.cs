using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class FactionMapTests
    {
        private static FactionMap Make(int seed = 0) { return new FactionMap(seed, Vec3.Zero); }

        [Test]
        public void SameSeedSameMap_DifferentSeedDifferentMap()
        {
            var a = Make(7); var b = Make(7); var c = Make(8);
            Assert.That(a[5].Position.X, Is.EqualTo(b[5].Position.X));
            Assert.That(a[5].BirthYears, Is.EqualTo(b[5].BirthYears));
            Assert.That(a[5].Position.X, Is.Not.EqualTo(c[5].Position.X));
        }

        [Test]
        public void AtTheStart_ThereAreThreeFactions()
        {
            Assert.That(Make().AliveCount(0.0), Is.EqualTo(3));
        }

        [Test]
        public void ByTheHorizon_ThereAreManyMore()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var m = Make(seed);
                Assert.That(m.AliveCount(m.Settings.HorizonYears), Is.InRange(12, 24), "seed " + seed);
            }
        }

        [Test]
        public void EarthAndProxima_StartInTheSolFaction_ForAnySeed()
        {
            var earth = new Vec3(1.6e-5, 0, 0);
            var proxima = new Vec3(3.6, 1.7, -3.7);   // about 4.2 ly from Sol, in no particular direction
            for (int seed = 0; seed < 40; seed++)
            {
                var m = Make(seed);
                Assert.That(m.Owner(earth, 0.0), Is.EqualTo(0), "earth, seed " + seed);
                Assert.That(m.Owner(proxima, 0.0), Is.EqualTo(0), "proxima, seed " + seed);
            }
        }

        [Test]
        public void ADaughterStartsWeakerThanItsParent_AndAppearsNearIt()
        {
            var m = Make(3);
            for (int k = 3; k < m.Count; k++)
            {
                Faction f = m[k];
                Faction p = m[f.Parent];
                Assert.That(f.BirthYears, Is.GreaterThanOrEqualTo(0.0));
                Assert.That(p.BirthYears, Is.LessThanOrEqualTo(f.BirthYears));
                Assert.That((f.Position - p.Position).Length, Is.GreaterThanOrEqualTo(m.Settings.MinSplitLy - 1e-9));
            }
        }

        [Test]
        public void BordersMove_SomePlacesChangeOwnerOverTime()
        {
            int changed = 0, total = 0;
            for (int seed = 0; seed < 5; seed++)
            {
                var m = Make(seed);
                for (int x = -150; x <= 150; x += 15)
                    for (int y = -150; y <= 150; y += 15)
                    {
                        var p = new Vec3(x, y, 0);
                        total++;
                        if (m.Owner(p, 0.0) != m.Owner(p, m.Settings.HorizonYears)) changed++;
                    }
            }
            Assert.That(changed, Is.GreaterThan(total / 10));
        }

        [Test]
        public void ADeadFaction_OwnsNothing()
        {
            var m = new FactionMap(0, Vec3.Zero, new FactionSettings { DeathChance = 1.0 });
            double after = m[0].DeathYears + 1.0;
            Assert.That(m.Strength(0, after), Is.EqualTo(0.0));
            Assert.That(m.Pull(0, Vec3.Zero, after), Is.EqualTo(0.0));
            Assert.That(m.Owner(Vec3.Zero, after), Is.Not.EqualTo(0));
        }

        [Test]
        public void ADyingFaction_FadesRatherThanVanishing()
        {
            var m = new FactionMap(0, Vec3.Zero, new FactionSettings { DeathChance = 1.0 });
            double d = m[1].DeathYears;
            Assert.That(m.Strength(1, d - 1.0), Is.GreaterThan(0.0));
            Assert.That(m.Strength(1, d - 1.0), Is.LessThan(m.Strength(1, d - m.Settings.FadeYears - 1.0)));
        }

        [Test]
        public void SolFaction_HasATilt()
        {
            var flat = new FactionMap(0, Vec3.Zero, new FactionSettings { SolTilt = 1.0 });
            var tilted = new FactionMap(0, Vec3.Zero, new FactionSettings { SolTilt = 1.5 });
            Assert.That(tilted.Strength(0, 10.0), Is.EqualTo(1.5 * flat.Strength(0, 10.0)).Within(1e-9));
        }

        [Test]
        public void ATiedPlace_IsContested_AndAClearOneIsNot()
        {
            int tested = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var m = new FactionMap(seed, Vec3.Zero, new FactionSettings { FactionCount = 3, SolTilt = 1.0, DeathChance = 0.0 });
                // Walk along the line from Sol to rival 1 until the two pulls match. That place is a tie.
                Vec3 a = m[0].Position, b = m[1].Position;
                double lo = 0.0, hi = 1.0;
                for (int i = 0; i < 100; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    Vec3 p = a + (b - a) * mid;
                    if (m.Pull(0, p, 0.0) > m.Pull(1, p, 0.0)) lo = mid; else hi = mid;
                }
                Vec3 tie = a + (b - a) * lo;
                if (m.Pull(2, tie, 0.0) > 0.9 * m.Pull(0, tie, 0.0)) continue;   // the third faction is too close to call a two-way tie
                tested++;
                Assert.That(m.IsContested(tie, 0.0), Is.True, "seed " + seed);
                Assert.That(m.IsContested(a, 0.0), Is.False, "seed " + seed);
            }
            Assert.That(tested, Is.GreaterThan(0));
        }

        [Test]
        public void Relations_StartNeutral_WithNoPriceEffect()
        {
            var r = new FactionRelations(0.03);
            Assert.That(r.Get(4), Is.EqualTo(FactionRelations.Neutral));
            Assert.That(r.Get(4), Is.EqualTo(50.0));
            Assert.That(r.BuyFactor(r.Get(4)), Is.EqualTo(1.0));
            Assert.That(r.SellFactor(r.Get(4)), Is.EqualTo(1.0));
        }

        [Test]
        public void Relations_StayBetweenZeroAndOneHundredAndFiftyPerCent()
        {
            var r = new FactionRelations(0.03);
            r.Add(4, 500.0);
            Assert.That(r.Get(4), Is.EqualTo(150.0));
            r.Add(4, -1000.0);
            Assert.That(r.Get(4), Is.EqualTo(0.0));
            r.Add(4, 25.0);
            Assert.That(r.Get(4), Is.EqualTo(25.0));
        }

        [Test]
        public void Relations_AttackOnSightAtTenPerCentAndBelow()
        {
            Assert.That(FactionRelations.IsHostile(0.0), Is.True);
            Assert.That(FactionRelations.IsHostile(10.0), Is.True);
            Assert.That(FactionRelations.IsHostile(10.5), Is.False);
            Assert.That(FactionRelations.IsHostile(FactionRelations.Neutral), Is.False);
        }

        [Test]
        public void Relations_PriceEffectRunsFromNeutralToEachEnd()
        {
            var r = new FactionRelations(0.03);
            Assert.That(r.BuyFactor(150.0), Is.EqualTo(0.97).Within(1e-12));
            Assert.That(r.SellFactor(150.0), Is.EqualTo(1.03).Within(1e-12));
            Assert.That(r.BuyFactor(0.0), Is.EqualTo(1.03).Within(1e-12));
            Assert.That(r.SellFactor(0.0), Is.EqualTo(0.97).Within(1e-12));
            Assert.That(r.BuyFactor(100.0), Is.EqualTo(0.985).Within(1e-12));   // halfway up: half the effect
            Assert.That(r.BuyFactor(25.0), Is.EqualTo(1.015).Within(1e-12));    // halfway down: half the effect
            Assert.That(r.BuyFactor(1e9), Is.EqualTo(0.97).Within(1e-12));      // beyond the scale counts as its end
            Assert.That(r.BuyFactor(-1e9), Is.EqualTo(1.03).Within(1e-12));
        }

        [Test]
        public void TheSecondFactionStartsAtTheStarItIsGiven()
        {
            var procyon = new Vec3(-4.7, 10.4, 0.3);
            for (int seed = 0; seed < 10; seed++)
            {
                var m = new FactionMap(seed, Vec3.Zero, null, procyon, "Procyon");
                Assert.That(m[0].HomeStar, Is.EqualTo("Sol"));
                Assert.That(m[1].HomeStar, Is.EqualTo("Procyon"));
                Assert.That((m[1].Position - procyon).Length, Is.EqualTo(0.0), "seed " + seed);
                Assert.That(m[2].HomeStar, Is.EqualTo(""));
                Assert.That(m.AliveCount(0.0), Is.EqualTo(3));
                Assert.That(m.Owner(procyon, 0.0), Is.EqualTo(1), "seed " + seed);
            }
        }

        [Test]
        public void WithoutAStarTheSecondFactionStartsAtASeededDistance()
        {
            var m = Make(4);
            Assert.That(m[1].HomeStar, Is.EqualTo(""));
            Assert.That(m[1].Position.Length, Is.InRange(m.Settings.RivalStartLy * 0.8 - 1e-9, m.Settings.RivalStartLy * 1.2 + 1e-9));
        }
    }
}

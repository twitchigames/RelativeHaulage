using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class HailCatalogTests
    {
        private static KeyValuePair<string, string> File(string id, string text)
        {
            return new KeyValuePair<string, string>("Hails/" + id + ".txt", text);
        }

        private static HailCatalog Load(params KeyValuePair<string, string>[] files)
        {
            return HailCatalog.Load(files);
        }

        private const string Traffic =
            "# a comment\n" +
            "id: traffic-control\n" +
            "name: Approach speed warning\n" +
            "kind: traffic\n" +
            "from: station economy trade\n" +
            "weight: 2\n" +
            "trigger: in-range\n" +
            "range: 1 au\n" +
            "match: speed above 1000 km/s\n" +
            "match: standing above 10%\n" +
            "cooldown-days: 1\n" +
            "text: {from} traffic control. Slow down, {you}.\n";

        [TestCase("years 110-150", 0)]
        [TestCase("years 110 - 150", 0)]
        [TestCase("years 110", 1)]
        [TestCase("years 150-110", 1)]
        [TestCase("years soon", 1)]
        public void ASpanOfYearsNeedsAStartAndALaterEnd(string match, int problems)
        {
            HailCatalog cat = Load(File("old", "id: old\nname: Old\ntrigger: in-range\nrange: 1 au\ntext: hello\nmatch: " + match + "\n"));
            Assert.That(cat.Problems.Count, Is.EqualTo(problems));
            Assert.That(cat.Find("old").Matches.Count, Is.EqualTo(1 - problems));
        }

        [Test]
        public void ReadsEveryKey()
        {
            HailCatalog cat = Load(File("traffic-control", Traffic));
            HailDef h = cat.Find("traffic-control");
            Assert.That(h, Is.Not.Null);
            Assert.That(h.Name, Is.EqualTo("Approach speed warning"));
            Assert.That(h.Kind, Is.EqualTo("traffic"));
            Assert.That(h.Weight, Is.EqualTo(2.0));
            Assert.That(h.Trigger, Is.EqualTo(HailTrigger.InRange));
            Assert.That(h.RangeLy, Is.EqualTo(Units.AuInLightYears).Within(1e-15));
            Assert.That(h.CooldownDays, Is.EqualTo(1.0));
            Assert.That(h.From.Count, Is.EqualTo(1));
            Assert.That(h.From[0].Sender, Is.EqualTo(SenderKind.Station));
            Assert.That(h.From[0].Economy, Is.EqualTo("trade"));
            Assert.That(h.Matches.Count, Is.EqualTo(2));
            Assert.That(h.Matches[0].Kind, Is.EqualTo(HailMatchKind.SpeedAbove));
            Assert.That(h.Matches[0].Value, Is.EqualTo(1000.0));
            Assert.That(h.Matches[1].Kind, Is.EqualTo(HailMatchKind.StandingAbove));
            Assert.That(h.Matches[1].Value, Is.EqualTo(10.0));
            Assert.That(h.Text[0], Is.EqualTo("{from} traffic control. Slow down, {you}."));
            Assert.That(cat.Problems, Is.Empty);
            Assert.That(cat.MaxRangeLy, Is.EqualTo(Units.AuInLightYears).Within(1e-15));
        }

        [Test]
        public void AFileWithNoTriggerIsOnlyABase()
        {
            HailCatalog cat = Load(File("traffic-base", "id: traffic-base\nkind: traffic\nrange: 2 au\n"));
            Assert.That(cat.Find("traffic-base").Sendable, Is.False);
            Assert.That(cat.MaxRangeLy, Is.EqualTo(0.0));
        }

        [Test]
        public void AChildStartsFromItsParentAndReplacesWhatItSets()
        {
            HailCatalog cat = Load(
                File("base", "id: base\nkind: traffic\nrange: 2 au\ncooldown-days: 5\ntext: parent line one\ntext: parent line two\n"),
                File("child", "id: child\nparent: base\ntrigger: in-range\ntext: child line\n"));
            HailDef c = cat.Find("child");
            Assert.That(c.Kind, Is.EqualTo("traffic"));
            Assert.That(c.RangeLy, Is.EqualTo(2.0 * Units.AuInLightYears).Within(1e-15));
            Assert.That(c.CooldownDays, Is.EqualTo(5.0));
            Assert.That(c.Text, Is.EqualTo(new[] { "child line" }));   // a repeated key replaces the parent's whole list
            Assert.That(cat.Problems, Is.Empty);
        }

        [Test]
        public void AMissingParentIsReportedAndTheHailIsKept()
        {
            HailCatalog cat = Load(File("lonely", "id: lonely\nparent: nobody\ntrigger: in-range\nrange: 1 au\ntext: hello\n"));
            Assert.That(cat.Find("lonely"), Is.Not.Null);
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void ACircularParentIsReportedAndTheHailsAreKept()
        {
            HailCatalog cat = Load(
                File("a", "id: a\nparent: b\ntrigger: in-range\nrange: 1 au\ntext: a\n"),
                File("b", "id: b\nparent: a\ntrigger: in-range\nrange: 1 au\ntext: b\n"));
            Assert.That(cat.Find("a"), Is.Not.Null);
            Assert.That(cat.Find("b"), Is.Not.Null);
            Assert.That(cat.Problems, Is.Not.Empty);
        }

        [Test]
        public void NothingIsDropped_MissingValuesGetSeededFallbacks()
        {
            HailCatalog cat = Load(File("sloppy", "id: sloppy\nkind: beacon\ntrigger: repeat\nweight: lots\ncooldown-days: soon\n"));
            HailDef h = cat.Find("sloppy");
            Assert.That(h, Is.Not.Null);
            Assert.That(h.RangeLy, Is.InRange(0.05, 0.2));         // a beacon-sized range
            Assert.That(h.EveryDays, Is.InRange(1.0, 7.0));
            Assert.That(h.Weight, Is.InRange(0.5, 1.5));
            Assert.That(h.CooldownDays, Is.InRange(1.0, 30.0));
            Assert.That(h.Text, Is.EqualTo(new[] { HailCatalog.FallbackText("beacon") }));
            Assert.That(cat.Problems.Count, Is.EqualTo(5));          // range, every-days, weight, cooldown, text
        }

        [Test]
        public void FallbacksAreTheSameEveryLoad()
        {
            string text = "id: sloppy\nkind: warning\ntrigger: in-range\n";
            HailDef a = Load(File("sloppy", text)).Find("sloppy");
            HailDef b = Load(File("sloppy", text)).Find("sloppy");
            Assert.That(a.RangeLy, Is.EqualTo(b.RangeLy));
        }

        [Test]
        public void AnUnknownTriggerFallsBackToInRange()
        {
            HailCatalog cat = Load(File("typo", "id: typo\ntrigger: in-rnage\nrange: 1 au\ntext: hi\n"));
            Assert.That(cat.Find("typo").Trigger, Is.EqualTo(HailTrigger.InRange));
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void UnknownKeysMatchesAndPlaceholdersAreReportedButTheHailStays()
        {
            HailCatalog cat = Load(File("odd", "id: odd\ntrigger: in-range\nrange: 1 au\ncolour: red\nmatch: moon is full\ntext: hello {captain}\n"));
            HailDef h = cat.Find("odd");
            Assert.That(h, Is.Not.Null);
            Assert.That(h.Matches, Is.Empty);
            Assert.That(cat.Problems.Count, Is.EqualTo(3));
        }

        [Test]
        public void AMissingKindIsGeneral()
        {
            HailDef h = Load(File("plain", "id: plain\ntrigger: in-range\nrange: 1 au\ntext: hi\n")).Find("plain");
            Assert.That(h.Kind, Is.EqualTo(HailCatalog.GeneralKind));
        }

        [Test]
        public void ALaterFileWithTheSameIdReplacesTheEarlierOne()
        {
            HailCatalog cat = Load(
                File("hello", "id: hello\ntrigger: in-range\nrange: 1 au\ntext: base game\n"),
                new KeyValuePair<string, string>("Mods/a/Hails/hello.txt", "id: hello\ntrigger: in-range\nrange: 1 au\ntext: from a mod\n"));
            Assert.That(cat.Hails.Count, Is.EqualTo(1));
            Assert.That(cat.Find("hello").Text[0], Is.EqualTo("from a mod"));
        }

        [Test]
        public void AFileWithNoIdUsesItsFileName()
        {
            HailCatalog cat = Load(File("named-by-file", "trigger: in-range\nrange: 1 au\ntext: hi\n"));
            Assert.That(cat.Find("named-by-file"), Is.Not.Null);
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void FromCanNameAStarWithSpaces()
        {
            HailDef h = Load(File("p", "id: p\ntrigger: in-range\nrange: 1 au\ntext: hi\nfrom: station star Proxima Centauri economy trade\n")).Find("p");
            Assert.That(h.From[0].Star, Is.EqualTo("Proxima Centauri"));
            Assert.That(h.From[0].Economy, Is.EqualTo("trade"));
        }

        [Test]
        public void DistancesReadInAuLightYearsAndKilometres()
        {
            double ly;
            Assert.That(ContactFile.TryDistanceLy("1 au", out ly), Is.True);
            Assert.That(ly, Is.EqualTo(Units.AuInLightYears).Within(1e-18));
            Assert.That(ContactFile.TryDistanceLy("0.1 ly", out ly), Is.True);
            Assert.That(ly, Is.EqualTo(0.1));
            Assert.That(ContactFile.TryDistanceLy("15000 km", out ly), Is.True);
            Assert.That(ly, Is.EqualTo(1.5e7 / Units.MetersPerLightYear).Within(1e-20));
            Assert.That(ContactFile.TryDistanceLy("far", out ly), Is.False);
            Assert.That(ContactFile.TryDistanceLy("3 parsecs", out ly), Is.False);
        }
    }
}

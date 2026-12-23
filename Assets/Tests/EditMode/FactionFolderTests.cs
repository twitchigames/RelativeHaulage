using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class FactionFolderTests
    {
        private string _root;

        [SetUp]
        public void MakeRoot()
        {
            _root = Path.Combine(Path.GetTempPath(), "factions-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void RemoveRoot() { Directory.Delete(_root, true); }

        private static FactionDetails Details(string name = "Deep Field", string colour = "#E9B13C", string home = "proxima centauri")
        {
            return new FactionDetails(name, colour, home);
        }

        private FactionFolder Create(FactionDetails details)
        {
            FactionFolder folder;
            string problem;
            Assert.That(FactionFolder.TryCreate(_root, details, StationTests.SampleStars(true), out folder, out problem), Is.True, problem);
            return folder;
        }

        private string Refused(FactionDetails details)
        {
            FactionFolder folder;
            string problem;
            Assert.That(FactionFolder.TryCreate(_root, details, StationTests.SampleStars(true), out folder, out problem), Is.False);
            Assert.That(folder, Is.Null);
            return problem;
        }

        private static void Touch(string path, string text = "")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        private static object Design(string text)
        {
            object value;
            string problem;
            Assert.That(Json.TryParse(text, out value, out problem), Is.True, problem);
            return value;
        }

        [TestCase("Ran")]
        [TestCase("Barnard's Star")]
        [TestCase("82 G. Eri")]
        [TestCase("Bélénos")]
        [TestCase("Deep-Field_2")]
        public void AnOrdinaryNameIsSafe(string name) { Assert.That(FactionFolder.IsSafeName(name), Is.True); }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("..")]
        [TestCase(".hidden")]
        [TestCase("../Sol")]
        [TestCase("a/b")]
        [TestCase("a\\b")]
        [TestCase("a:b")]
        [TestCase("a\nb")]
        [TestCase("dot.")]
        [TestCase("space ")]
        [TestCase("NUL")]
        [TestCase("com1.x")]
        public void ANameThatIsNotPlainIsNotSafe(string name) { Assert.That(FactionFolder.IsSafeName(name), Is.False); }

        [Test]
        public void AVeryLongNameIsNotSafe() { Assert.That(FactionFolder.IsSafeName(new string('a', 65)), Is.False); }

        [Test]
        public void TheFilesGoWhereTheStationModelCatalogueLooks()
        {
            FactionFolder folder = Create(Details());
            string own = Path.Combine(_root, "Mods", "Deep Field");
            Assert.That(folder.DetailsPath, Is.EqualTo(Path.Combine(own, "Factions", "Deep Field.txt")));
            Assert.That(folder.DesignPath("trade"), Is.EqualTo(Path.Combine(own, "Stations", "Proxima Centauri", "trade.design")));
            Assert.That(folder.DesignPath("shipyard"), Is.EqualTo(Path.Combine(own, "Stations", "Proxima Centauri", "shipyard.design")));
            Assert.That(folder.DesignPath("ship"), Is.EqualTo(Path.Combine(own, "Ships", "Proxima Centauri", "ship.design")));
        }

        [TestCase("casino")]
        [TestCase("Trade")]
        [TestCase("../trade")]
        [TestCase(null)]
        public void AUseTheGameDoesNotKnowHasNoPlace(string use)
        {
            Assert.That(FactionFolder.IsUse(use), Is.False);
            Assert.Throws<ArgumentException>(() => Create(Details()).DesignPath(use));
        }

        [Test]
        public void WrongDetailsAreRefusedWithAReason()
        {
            Assert.That(Refused(Details(name: " ")), Does.Contain("name"));
            Assert.That(Refused(Details(name: "../Sol")), Does.Contain("name"));
            Assert.That(Refused(Details(colour: "gold")), Does.Contain("colour"));
            Assert.That(Refused(Details(colour: null)), Does.Contain("colour"));
            Assert.That(Refused(Details(home: "Nowhere")), Does.Contain("Nowhere"));
            Assert.That(Refused(Details(home: null)), Does.Contain("star"));
        }

        [Test]
        public void ASavedFactionIsFoundAgain()
        {
            FactionFolder folder = Create(Details());
            Assert.That(folder.Exists, Is.False);
            Touch(folder.DetailsPath, folder.DetailsText());
            Touch(folder.DesignPath("trade"));
            Touch(folder.DesignPath("ship"));
            Assert.That(folder.Exists, Is.True);

            var problems = new List<string>();
            List<FactionFolder> found = FactionFolder.FindAll(_root, problems);
            Assert.That(problems, Is.Empty);
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0].Path, Is.EqualTo(folder.Path));
            Assert.That(found[0].Details.Name, Is.EqualTo("Deep Field"));
            Assert.That(found[0].Details.Colour, Is.EqualTo("#e9b13c"));
            Assert.That(found[0].Details.HomeStar, Is.EqualTo("Proxima Centauri"));
            Assert.That(found[0].SavedUses(), Is.EqualTo(new[] { "trade", "ship" }));
        }

        [Test]
        public void ASavedShipyardIsListedOnce()
        {
            FactionFolder folder = Create(Details());
            Touch(folder.DesignPath("shipyard"));
            Assert.That(folder.SavedUses(), Is.EqualTo(new[] { "shipyard" }));
        }

        [Test]
        public void OtherModsArePassedOverAndADamagedFactionIsReported()
        {
            Touch(Path.Combine(_root, "Mods", "only goods", "Goods", "tea.txt"));
            Touch(Path.Combine(_root, "Mods", "bad", "Factions", "bad.txt"), "name: Bad\ncolour: #ffffff\nhome: ../../Sol");
            var problems = new List<string>();
            Assert.That(FactionFolder.FindAll(_root, problems), Is.Empty);
            Assert.That(problems.Count, Is.EqualTo(1));
            Assert.That(problems[0], Does.Contain("home star"));
        }

        [Test]
        public void ARootWithoutModsHasNoFactions()
        {
            Assert.That(FactionFolder.FindAll(Path.Combine(_root, "nothing"), new List<string>()), Is.Empty);
        }

        [Test]
        public void TheDetailsFileMayHaveCommentsAndKeysFromANewerGame()
        {
            FactionDetails details;
            string problem;
            Assert.That(FactionFolder.TryReadDetails("\uFEFF# name: no\r\nName : Z: Tech\r\ncolour: #FFFFFF\r\nmotto: hello\r\nhome: Ran\r\n", out details, out problem), Is.True, problem);
            Assert.That(details.Name, Is.EqualTo("Z: Tech"));
            Assert.That(details.Colour, Is.EqualTo("#ffffff"));
            Assert.That(details.HomeStar, Is.EqualTo("Ran"));
        }

        [Test]
        public void ADesignIsCheckedBeforeItIsUsed()
        {
            const string parts = "\"parts\":[{\"id\":\"p1\"}]";
            Assert.That(FactionFolder.ProblemWithDesign(Design("{\"version\":1,\"kind\":\"station\"," + parts + "}"), "trade"), Is.Null);
            Assert.That(FactionFolder.ProblemWithDesign(Design("{\"version\":1,\"kind\":\"ship\"," + parts + "}"), "ship"), Is.Null);
            Assert.That(FactionFolder.ProblemWithDesign(Design("{\"version\":1,\"kind\":\"ship\"," + parts + "}"), "trade"), Does.Contain("not a station"));
            Assert.That(FactionFolder.ProblemWithDesign(Design("{\"version\":2,\"kind\":\"ship\"," + parts + "}"), "ship"), Does.Contain("newer"));
            Assert.That(FactionFolder.ProblemWithDesign(Design("{\"version\":1,\"kind\":\"ship\",\"parts\":[]}"), "ship"), Does.Contain("no parts"));
            Assert.That(FactionFolder.ProblemWithDesign(Design("[]"), "ship"), Does.Contain("not a design"));
            Assert.That(FactionFolder.ProblemWithDesign(Design("{}"), "ship"), Does.Contain("not a design"));
        }
    }
}

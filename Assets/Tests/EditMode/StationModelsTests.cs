using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class StationModelsTests
    {
        private static StationModelCatalogue TwoFactions()
        {
            var c = new StationModelCatalogue();
            foreach (string kind in new[] { "farm", "trade", "mining" })
                for (int lod = 0; lod < 3; lod++)
                {
                    c.Add("Sol", kind, lod, "Sol/" + kind + "_LOD" + lod + ".glb");
                    c.Add("Procyon", kind, lod, "Procyon/" + kind + "_LOD" + lod + ".glb");
                }
            return c;
        }

        // ---- Names ----

        [Test]
        public void ANameGivesItsKindAndLevel()
        {
            string kind; int lod;
            Assert.That(StationModelCatalogue.TryParseName("habitat_LOD1.glb", out kind, out lod), Is.True);
            Assert.That(kind, Is.EqualTo("habitat"));
            Assert.That(lod, Is.EqualTo(1));
            Assert.That(StationModelCatalogue.TryParseName("Trade_lod2.GLB", out kind, out lod), Is.True);
            Assert.That(kind, Is.EqualTo("trade"));
            Assert.That(lod, Is.EqualTo(2));
            Assert.That(StationModelCatalogue.TryParseName("farm.obj", out kind, out lod), Is.True);
            Assert.That(kind, Is.EqualTo("farm"));
            Assert.That(lod, Is.EqualTo(0));
        }

        [Test]
        public void FilesTheGameCannotLoadOrNameBadlyAreLeftOut()
        {
            string kind; int lod;
            Assert.That(StationModelCatalogue.TryParseName("farm.fbx", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("farm_LODx.glb", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("farm_LOD.glb", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("_LOD0.glb", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("farm_LOD0.glb.meta", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("", out kind, out lod), Is.False);
        }

        [Test]
        public void TheExclusiveLineIsReadFromANamesFile()
        {
            Assert.That(StationModelCatalogue.ReadExclusive("id: sol\nexclusive: true"), Is.True);
            Assert.That(StationModelCatalogue.ReadExclusive("EXCLUSIVE : Yes"), Is.True);
            Assert.That(StationModelCatalogue.ReadExclusive("exclusive: false"), Is.False);
            Assert.That(StationModelCatalogue.ReadExclusive("# exclusive: true"), Is.False);
            Assert.That(StationModelCatalogue.ReadExclusive("name: Sol"), Is.False);
            Assert.That(StationModelCatalogue.ReadExclusive(null), Is.False);
        }

        // ---- Finding a model ----

        [Test]
        public void ALevelsComeMostDetailedFirst()
        {
            var c = new StationModelCatalogue();
            c.Add("Sol", "farm", 2, "c");
            c.Add("Sol", "farm", 0, "a");
            c.Add("Sol", "farm", 1, "b");
            StationModel m;
            Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
            Assert.That(m.Paths, Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(m.Borrowed, Is.False);
            Assert.That(m.Substituted, Is.False);
        }

        [Test]
        public void AKindWithNoModelUsesTheFactionsTradeModel()
        {
            var c = TwoFactions();
            StationModel m;
            Assert.That(c.TryResolve("Sol", "shipyard", 0, out m), Is.True);
            Assert.That(m.Folder, Is.EqualTo("Sol"));
            Assert.That(m.Kind, Is.EqualTo("trade"));
            Assert.That(m.Substituted, Is.True);
            Assert.That(m.Borrowed, Is.False);
        }

        [Test]
        public void AKindWithAModelUsesItInTheRightFolder()
        {
            var c = TwoFactions();
            StationModel m;
            Assert.That(c.TryResolve("Procyon", "MINING", 0, out m), Is.True);
            Assert.That(m.Folder, Is.EqualTo("Procyon"));
            Assert.That(m.Paths[0], Is.EqualTo("Procyon/mining_LOD0.glb"));
            Assert.That(m.Substituted, Is.False);
        }

        [Test]
        public void AFactionWithNoFolderBorrowsTheSameOneEveryTime()
        {
            var c = TwoFactions();
            var seen = new HashSet<string>();
            for (int key = 0; key < 60; key++)
            {
                StationModel a, b;
                Assert.That(c.TryResolve(null, "farm", key, out a), Is.True);
                Assert.That(c.TryResolve(null, "farm", key, out b), Is.True);
                Assert.That(a.Folder, Is.EqualTo(b.Folder), "key " + key);
                Assert.That(a.Borrowed, Is.True);
                seen.Add(a.Folder);
            }
            Assert.That(seen.Count, Is.EqualTo(2), "both factions get borrowed from");
        }

        [Test]
        public void AFolderMarkedExclusiveIsNeverBorrowedFrom()
        {
            var c = TwoFactions();
            c.SetExclusive("Procyon", true);
            for (int key = 0; key < 60; key++)
            {
                StationModel m;
                Assert.That(c.TryResolve(null, "mining", key, out m), Is.True);
                Assert.That(m.Folder, Is.EqualTo("Sol"), "key " + key);
            }
            StationModel own;
            Assert.That(c.TryResolve("Procyon", "mining", 0, out own), Is.True);
            Assert.That(own.Folder, Is.EqualTo("Procyon"));
        }

        [Test]
        public void WhenEveryFolderIsExclusiveABorrowerGetsNothing()
        {
            var c = TwoFactions();
            c.SetExclusive("Sol", true);
            c.SetExclusive("Procyon", true);
            StationModel m;
            Assert.That(c.TryResolve(null, "farm", 3, out m), Is.False);
            Assert.That(m, Is.Null);
        }

        [Test]
        public void AFactionWhoseFolderHasNeitherTheKindNorTradeBorrowsTheRest()
        {
            var c = TwoFactions();
            c.Add("Lonely", "farm", 0, "Lonely/farm.glb");
            StationModel m;
            Assert.That(c.TryResolve("Lonely", "mining", 5, out m), Is.True);
            Assert.That(m.Folder, Is.Not.EqualTo("Lonely"));
            Assert.That(m.Borrowed, Is.True);
        }

        [Test]
        public void ANewFileForTheSameFolderKindAndLevelReplacesTheOldOne()
        {
            var c = new StationModelCatalogue();
            c.Add("Sol", "farm", 0, "base/farm_LOD0.glb");
            c.Add("Sol", "farm", 0, "mod/farm_LOD0.glb");
            StationModel m;
            Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
            Assert.That(m.Paths, Is.EqualTo(new[] { "mod/farm_LOD0.glb" }));
        }

        [Test]
        public void NothingFoundMeansTheWireframeStays()
        {
            var c = new StationModelCatalogue();
            StationModel m;
            Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.False);
            Assert.That(c.TryResolve(null, "farm", 0, out m), Is.False);
        }

        // ---- Designs ----

        [Test]
        public void ADesignIsNamedForItsKindAndHoldsEveryLevel()
        {
            string kind; int lod;
            Assert.That(StationModelCatalogue.TryParseName("Trade.design", out kind, out lod), Is.True);
            Assert.That(kind, Is.EqualTo("trade"));
            Assert.That(lod, Is.EqualTo(StationModelCatalogue.EveryLevel));
            Assert.That(StationModelCatalogue.TryParseName("trade_LOD0.design", out kind, out lod), Is.False);
            Assert.That(StationModelCatalogue.TryParseName("trade.design.previous", out kind, out lod), Is.False, "the copy that the designer keeps");
        }

        [Test]
        public void ADesignStandsInForEveryLevelOfTheSameStationOnly()
        {
            var c = TwoFactions();
            c.Add("Sol", "farm", StationModelCatalogue.EveryLevel, "farm.design");
            StationModel m;
            Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
            Assert.That(m.IsDesign, Is.True);
            Assert.That(m.Paths, Is.EqualTo(new[] { "farm.design" }));
            Assert.That(c.TryResolve("Sol", "mining", 0, out m), Is.True);
            Assert.That(m.IsDesign, Is.False);
            Assert.That(c.TryResolve("Procyon", "farm", 0, out m), Is.True);
            Assert.That(m.IsDesign, Is.False);
        }

        [Test]
        public void ADesignIsBorrowedAndSubstitutedLikeAModel()
        {
            var c = new StationModelCatalogue();
            c.Add("Ran", "trade", StationModelCatalogue.EveryLevel, "trade.design");
            StationModel m;
            Assert.That(c.TryResolve(null, "farm", 4, out m), Is.True);
            Assert.That(m.IsDesign && m.Borrowed && m.Substituted, Is.True);
            c.SetExclusive("Ran", true);
            Assert.That(c.TryResolve(null, "farm", 4, out m), Is.False);
            Assert.That(c.TryResolve("Ran", "farm", 4, out m), Is.True);
        }

        [Test]
        public void ADroppedDesignGivesBackTheModelItReplaced()
        {
            var c = TwoFactions();
            c.Add("Sol", "farm", StationModelCatalogue.EveryLevel, "farm.design");
            StationModel m;
            c.TryResolve("Sol", "farm", 0, out m);
            c.DropDesign(m);
            c.DropDesign(m);   // two stations can find the damage at the same time
            Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
            Assert.That(m.Paths, Is.EqualTo(new[] { "Sol/farm_LOD0.glb", "Sol/farm_LOD1.glb", "Sol/farm_LOD2.glb" }));
        }

        [Test]
        public void WithoutAModelBehindItADroppedDesignLeavesTheFactionBorrowing()
        {
            var c = TwoFactions();
            c.Add("Ran", "trade", StationModelCatalogue.EveryLevel, "trade.design");
            StationModel m;
            c.TryResolve("Ran", "farm", 0, out m);
            c.DropDesign(m);
            Assert.That(c.TryResolve("Ran", "farm", 0, out m), Is.True);
            Assert.That(m.Borrowed, Is.True);
            Assert.That(m.IsDesign, Is.False);
            for (int key = 0; key < 60; key++) Assert.That(c.TryResolve(null, "farm", key, out m) && !m.IsDesign, Is.True, "key " + key);
        }

        [Test]
        public void AModelFromALaterModReplacesADesign()
        {
            var c = new StationModelCatalogue();
            c.Add("Sol", "farm", StationModelCatalogue.EveryLevel, "farm.design");
            c.Add("Sol", "farm", 0, "later/farm_LOD0.glb");
            StationModel m;
            c.TryResolve("Sol", "farm", 0, out m);
            Assert.That(m.Paths, Is.EqualTo(new[] { "later/farm_LOD0.glb" }));
        }

        // ---- Reading folders ----

        private static void Touch(string root, string relative, string text = "x")
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        [Test]
        public void TheFolderLoaderReadsBaseFilesModsAndNamesFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "stationmodels-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Touch(root, "Stations/Sol/trade_LOD0.glb");
                Touch(root, "Stations/Sol/trade_LOD1.glb");
                Touch(root, "Stations/Sol/farm_LOD0.glb");
                Touch(root, "Stations/Sol/farm_LOD0.obj");          // the .glb is wanted more
                Touch(root, "Stations/Sol/farm_LOD0.glb.meta");     // Unity's own file, ignored
                Touch(root, "Stations/Sol/readme.txt");
                Touch(root, "Stations/Procyon/trade_LOD0.glb");
                Touch(root, "Names/Procyon.txt", "exclusive: true");
                Touch(root, "Mods/mymod/Stations/Sol/farm_LOD0.gltf");
                Touch(root, "Mods/mymod/Stations/Vega/trade_LOD0.obj");

                StationModelCatalogue c = StationModelCatalogue.LoadFolder(root);
                Assert.That(c.Folders, Is.EqualTo(new[] { "Procyon", "Sol", "Vega" }));
                Assert.That(c.IsExclusive("Procyon"), Is.True);
                Assert.That(c.IsExclusive("Sol"), Is.False);

                StationModel m;
                Assert.That(c.TryResolve("Sol", "trade", 0, out m), Is.True);
                Assert.That(m.Paths.Length, Is.EqualTo(2));
                Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
                Assert.That(Path.GetFileName(m.Paths[0]), Is.EqualTo("farm_LOD0.gltf"), "the mod's file replaces the base one");
                Assert.That(c.TryResolve("Vega", "trade", 0, out m), Is.True);
                Assert.That(Path.GetExtension(m.Paths[0]), Is.EqualTo(".obj"));

                var plain = new StationModelCatalogue();
                Touch(root, "Plain/Stations/Sol/farm_LOD0.glb");
                Touch(root, "Plain/Stations/Sol/farm_LOD0.obj");
                plain = StationModelCatalogue.LoadFolder(Path.Combine(root, "Plain"));
                Assert.That(plain.TryResolve("Sol", "farm", 0, out m), Is.True);
                Assert.That(Path.GetExtension(m.Paths[0]), Is.EqualTo(".glb"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Test]
        public void ThePlayersFolderIsReadAfterTheGameAndItsMods()
        {
            string root = Path.Combine(Path.GetTempPath(), "stationmodels-" + System.Guid.NewGuid().ToString("N"));
            string game = Path.Combine(root, "Game"), player = Path.Combine(root, "Player");
            try
            {
                Touch(game, "Stations/Sol/trade_LOD0.glb");
                Touch(game, "Stations/Sol/farm_LOD0.glb");
                Touch(game, "Mods/Zeta/Stations/Sol/trade_LOD0.glb");
                Touch(player, "Mods/Mine/Stations/Sol/trade.design");
                Touch(player, "Mods/Mine/Stations/Sol/trade.design.previous");
                Touch(player, "Mods/Mine/Ships/Sol/ship.design");

                StationModelCatalogue c = StationModelCatalogue.LoadFolder(game, player, Path.Combine(root, "Missing"));
                StationModel m;
                Assert.That(c.TryResolve("Sol", "trade", 0, out m), Is.True);
                Assert.That(m.Paths, Is.EqualTo(new[] { Path.Combine(player, "Mods/Mine/Stations/Sol/trade.design") }));
                Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
                Assert.That(m.IsDesign, Is.False);
                Assert.That(c.TryResolve("Sol", "ship", 0, out m) && m.Substituted, Is.True, "a ship is not a kind of station");

                Touch(game, "Stations/Sol/farm.design");
                c = StationModelCatalogue.LoadFolder(game);
                Assert.That(c.TryResolve("Sol", "farm", 0, out m), Is.True);
                Assert.That(m.IsDesign, Is.True, "in one folder the design is wanted more than the model");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Test]
        public void ARootWithNoStationsFolderIsEmptyNotAnError()
        {
            string root = Path.Combine(Path.GetTempPath(), "stationmodels-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                StationModelCatalogue c = StationModelCatalogue.LoadFolder(root);
                Assert.That(c.Folders, Is.Empty);
            }
            finally { Directory.Delete(root, true); }
        }
    }
}

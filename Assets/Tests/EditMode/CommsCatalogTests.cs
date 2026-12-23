using System.Collections.Generic;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CommsCatalogTests
    {
        private static Good[] Goods { get { return new[] { TestGoods.Food, TestGoods.Isotopes, TestGoods.Machinery }; } }
        private static double[] Asks { get { return new[] { 12.3, 0.0, 45.0 }; } }

        private static CommsCatalog Load(params string[] texts)
        {
            var files = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < texts.Length; i++)
            {
                string id = texts[i].Substring(4, texts[i].IndexOf('\n') - 4);
                files.Add(new KeyValuePair<string, string>("Comms/" + id + ".txt", texts[i]));
            }
            return CommsCatalog.Load(files);
        }

        [Test]
        public void TheRealFilesLoadWithoutProblems_AndMatchTheBuiltInMenu()
        {
            CommsCatalog files = CommsCatalog.LoadFolder(GoodsTestSetup.DataRoot);
            Assert.That(files.Problems, Is.Empty);
            Assert.That(files.IsBuiltIn, Is.False);
            CommsCatalog builtIn = CommsCatalog.BuiltIn();
            Assert.That(files.All.Count, Is.EqualTo(builtIn.All.Count));
            foreach (CommsDef b in builtIn.All)
            {
                CommsDef f = files.Find(b.Id);
                Assert.That(f, Is.Not.Null, b.Id);
                Assert.That(f.Menu, Is.EqualTo(b.Menu), b.Id);
                Assert.That(f.Order, Is.EqualTo(b.Order), b.Id);
                Assert.That(f.Action, Is.EqualTo(b.Action), b.Id);
                Assert.That(f.Charge, Is.EqualTo(b.Charge), b.Id);
                Assert.That(f.NeedsRange, Is.EqualTo(b.NeedsRange), b.Id);
            }
        }

        [Test]
        public void WithNoFilesTheBuiltInMenuIsUsed()
        {
            CommsCatalog cat = CommsCatalog.Load(new KeyValuePair<string, string>[0]);
            Assert.That(cat.IsBuiltIn, Is.True);
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
            Assert.That(cat.Find("trade").NeedsRange, Is.True);
        }

        [Test]
        public void ATakenOrMissingOrderGoesToTheNextFreePlace()
        {
            CommsCatalog cat = Load(
                "id: a\nname: A\norder: 1\naction: prices\n",
                "id: b\nname: B\norder: 1\naction: prices\n",
                "id: c\nname: C\naction: prices\n");
            Assert.That(cat.Find("a").Order, Is.EqualTo(1));
            Assert.That(cat.Find("b").Order, Is.EqualTo(2));
            Assert.That(cat.Find("c").Order, Is.EqualTo(3));
            Assert.That(cat.Problems.Count, Is.EqualTo(1));   // b's order was taken; c simply had none
        }

        [Test]
        public void ALineInAMenuThatIsNotASubmenuGoesOnTheFirstScreen()
        {
            CommsCatalog cat = Load("id: a\nname: A\nmenu: nowhere\norder: 1\naction: prices\n");
            Assert.That(cat.Find("a").Menu, Is.EqualTo(CommsCatalog.RootMenu));
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void SlipsAreFilledIn_NothingIsDropped()
        {
            CommsCatalog cat = Load("id: odd\norder: two\naction: sing\ncharge: lots\nneeds-range: maybe\nneeds-standing: high\n");
            CommsDef d = cat.Find("odd");
            Assert.That(d, Is.Not.Null);
            Assert.That(d.Name, Is.EqualTo("odd"));
            Assert.That(d.Action, Is.EqualTo(CommsAction.Reply));
            Assert.That(d.Order, Is.EqualTo(1));
            Assert.That(d.Charge, Is.EqualTo(0.0));
            Assert.That(d.NeedsRange, Is.False);
            Assert.That(d.Reply.Count, Is.EqualTo(1));
            // name, action, order, charge, needs-range, needs-standing, reply
            Assert.That(cat.Problems.Count, Is.EqualTo(7));
        }

        [Test]
        public void TradeRefusalsUseTheFilesWords()
        {
            CommsCatalog cat = Load("id: trade\nname: Trade\norder: 1\naction: trade\nrefuse-no-stock: Sorry, we are out of {good}.\n");
            Assert.That(cat.RefuseText("no-stock", "Food"), Is.EqualTo("Sorry, we are out of Food."));
            Assert.That(cat.RefuseText("no-room", "Food"), Is.EqualTo("The station has no room for that much Food."));
        }

        [Test]
        public void AModdedMenuDrivesTheComms_ANewReplyLineAndASubmenuInASubmenu()
        {
            CommsCatalog cat = Load(
                "id: prices\nname: Prices\norder: 1\naction: prices\ncharge: 3\n",
                "id: bar\nname: Bar\norder: 2\naction: submenu\n",
                "id: rumours\nname: Rumours\nmenu: bar\norder: 1\naction: reply\nreply: They say {from} is haunted.\n",
                "id: back-room\nname: Back room\nmenu: bar\norder: 2\naction: submenu\n",
                "id: deal\nname: Deal\nmenu: back-room\norder: 1\naction: reply\nreply: Not here.\n");
            Assert.That(cat.Problems, Is.Empty);

            var m = new CommsMenu(cat);
            m.Open();
            Assert.That(m.Press(1, Goods, Asks), Is.EqualTo(MenuAction.SendPrices));
            Assert.That(m.Chosen.Charge, Is.EqualTo(3.0));
            m.Press(2, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Submenu));
            Assert.That(m.MenuId, Is.EqualTo("bar"));
            Assert.That(m.Press(1, Goods, Asks), Is.EqualTo(MenuAction.SendReply));
            Assert.That(m.Chosen.Id, Is.EqualTo("rumours"));
            m.Press(2, Goods, Asks);
            Assert.That(m.MenuId, Is.EqualTo("back-room"));
            m.Back();
            Assert.That(m.MenuId, Is.EqualTo("bar"));
            m.Back();
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
        }

        [Test]
        public void AHiddenLineCannotBePressed()
        {
            var m = new CommsMenu(CommsCatalog.BuiltIn());
            m.IsShown = d => d.Id != "current-prices";
            m.Open();
            Assert.That(m.Press(2, Goods, Asks), Is.EqualTo(MenuAction.None));
            Assert.That(m.Press(1, Goods, Asks), Is.EqualTo(MenuAction.SendDocking));
        }

        // ---- Other words for a line ----

        private const string Info = "id: info\nname: Info\naction: station-info\nreply: plain\n";
        private static string Answer(string id, string keys) { return "id: " + id + "\nname: " + id + "\nanswers: info\nreply: " + id + "\n" + keys; }
        private static string WordsAt(CommsCatalog cat, double years, double standing = 50.0, int station = 1)
        {
            return cat.ReplyTo(cat.Find("info"), station, years, d => standing >= d.NeedsStanding)[0];
        }

        [Test]
        public void AnAnswerIsNotALineOfTheMenu()
        {
            CommsCatalog cat = Load(Info, Answer("early", "order: 1\n"));
            Assert.That(cat.Problems, Is.Empty);
            Assert.That(cat.All.Count, Is.EqualTo(1));
            Assert.That(cat.Answers.Count, Is.EqualTo(1));
            Assert.That(cat.Find("info").Order, Is.EqualTo(1));
        }

        [Test]
        public void AnAnswerIsGivenOnlyInItsYears()
        {
            CommsCatalog cat = Load(Info, Answer("early", "years: 110-150\n"), Answer("later", "years: 150-200\n"));
            Assert.That(WordsAt(cat, 109.9), Is.EqualTo("plain"));
            Assert.That(WordsAt(cat, 110.0), Is.EqualTo("early"));
            Assert.That(WordsAt(cat, 149.9), Is.EqualTo("early"));
            Assert.That(WordsAt(cat, 150.0), Is.EqualTo("later"));
            Assert.That(WordsAt(cat, 200.0), Is.EqualTo("plain"));
        }

        [Test]
        public void TheYearsOfAnAnswerAreTheYearsTheClocksShow()
        {
            double start;
            GameCalendar.ToYears(110, 0, 0, out start);
            CommsCatalog cat = Load(Info, Answer("early", "years: 110-150\n"));
            Assert.That(WordsAt(cat, start), Is.EqualTo("early"));
            Assert.That(WordsAt(cat, start - 1e-6), Is.EqualTo("plain"));
        }

        [Test]
        public void AnAnswerIsGivenOnlyAtItsOwnStations()
        {
            CommsCatalog cat = Load(Info, Answer("ran", "from: station star Ran\n"));
            string star = "Ran";
            System.Func<CommsDef, bool> fits = d => SenderFilter.AnyMatches(d.From, 0, 10.0, st => star, st => "trade", (st, t) => "");
            Assert.That(cat.ReplyTo(cat.Find("info"), 0, 10.0, fits)[0], Is.EqualTo("ran"));
            star = "Sol";
            Assert.That(cat.ReplyTo(cat.Find("info"), 0, 10.0, fits)[0], Is.EqualTo("plain"));
        }

        [Test]
        public void TheAnswerForTheHighestStandingWins()
        {
            CommsCatalog cat = Load(Info, Answer("anyone", ""), Answer("friend", "needs-standing: 75%\n"));
            Assert.That(WordsAt(cat, 10.0, 50.0), Is.EqualTo("anyone"));
            Assert.That(WordsAt(cat, 10.0, 80.0), Is.EqualTo("friend"));
        }

        [Test]
        public void OfSeveralFittingAnswersTheStationAndTheDayPickOne()
        {
            const double Day = 1.0 / HailWatcher.DaysPerYear;
            CommsCatalog cat = Load(Info, Answer("one", ""), Answer("two", ""), Answer("three", ""));
            CommsCatalog otherOrder = Load(Answer("three", ""), Answer("one", ""), Info, Answer("two", ""));
            var overDays = new HashSet<string>();
            var overStations = new HashSet<string>();
            for (int k = 0; k < 60; k++)
            {
                string words = WordsAt(cat, (k + 0.1) * Day);
                overDays.Add(words);
                overStations.Add(WordsAt(cat, 10.0, 50.0, k));
                Assert.That(WordsAt(cat, (k + 0.9) * Day), Is.EqualTo(words), "later the same day");
                Assert.That(WordsAt(otherOrder, (k + 0.1) * Day), Is.EqualTo(words), "files read in another order");
            }
            Assert.That(overDays.Count, Is.EqualTo(3));
            Assert.That(overStations.Count, Is.EqualTo(3));
        }

        [TestCase("nothing")]
        [TestCase("prices")]
        [TestCase("b")]
        public void AnAnswerToALineThatDoesNotSpeakStaysInTheMenu(string answers)
        {
            CommsCatalog cat = Load("id: prices\nname: Prices\naction: prices\n", "id: b\nname: B\nreply: hello\nanswers: " + answers + "\n");
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
            Assert.That(cat.Answers, Is.Empty);
            Assert.That(cat.Find("b").Reply[0], Is.EqualTo("hello"));
        }

        [Test]
        public void BadYearsAreReportedAndMeanEveryYear()
        {
            CommsCatalog cat = Load(Info, Answer("early", "years: 150-110\n"));
            Assert.That(cat.Problems.Count, Is.EqualTo(1));
            Assert.That(WordsAt(cat, 5.0), Is.EqualTo("early"));
        }
    }
}

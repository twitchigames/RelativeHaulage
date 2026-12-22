using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CommsMenuTests
    {
        private static Good[] Goods { get { return new[] { TestGoods.Food, TestGoods.Isotopes, TestGoods.Machinery }; } }
        private static double[] Asks { get { return new[] { 12.3, 0.0, 45.0 }; } }

        private static CommsMenu Opened() { var m = new CommsMenu(); m.Open(); return m; }

        [Test]
        public void NumberKeysDoNothingWhileTheMenuIsClosed()
        {
            var m = new CommsMenu();
            Assert.That(m.Press(2, Goods, Asks), Is.EqualTo(MenuAction.None));
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void RootNumbersSendOrOpenALevel()
        {
            Assert.That(Opened().Press(1, Goods, Asks), Is.EqualTo(MenuAction.SendDocking));
            Assert.That(Opened().Press(2, Goods, Asks), Is.EqualTo(MenuAction.SendPrices));
            var m = Opened();
            Assert.That(m.Press(3, Goods, Asks), Is.EqualTo(MenuAction.None));
            Assert.That(m.Page, Is.EqualTo(MenuPage.Goods));
            m = Opened();
            m.Press(4, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Submenu));
            Assert.That(m.MenuId, Is.EqualTo("people-and-services"));
            Assert.That(m.Press(1, Goods, Asks), Is.EqualTo(MenuAction.SendStationInfo));
        }

        [Test]
        public void FiveOpensTheHails_AndTheHailIconOpensThemDirectly()
        {
            var m = Opened();
            m.Press(5, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Hails));
            m.Press(0, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));

            var closed = new CommsMenu();
            closed.OpenHails();
            Assert.That(closed.IsOpen, Is.True);
            Assert.That(closed.Page, Is.EqualTo(MenuPage.Hails));
            closed.Back();
            Assert.That(closed.Page, Is.EqualTo(MenuPage.Root));
        }

        [Test]
        public void ZeroAndEscGoBackOneScreen_AndCloseFromTheFirst()
        {
            var m = Opened();
            m.Press(4, Goods, Asks);
            m.Press(0, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
            m.Back();
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void TradeWalksGoodsThenSideThenOrder_WithTheSuggestedLimit()
        {
            var m = Opened();
            m.Press(3, Goods, Asks);
            m.Press(3, Goods, Asks);   // the third good, machinery
            Assert.That(m.Picked.Id, Is.EqualTo(TestGoods.Machinery.Id));
            Assert.That(m.Page, Is.EqualTo(MenuPage.Side));
            m.Press(1, Goods, Asks);   // buy
            Assert.That(m.Page, Is.EqualTo(MenuPage.Order));
            Assert.That(m.Buying, Is.True);
            Assert.That(m.Quantity, Is.EqualTo("1"));
            Assert.That(m.Limit, Is.EqualTo("45"));
        }

        [Test]
        public void TheSuggestedLimitRoundsUp()
        {
            var m = Opened();
            m.Press(3, Goods, Asks);
            m.Press(1, Goods, Asks);   // food, 12.3
            m.Press(1, Goods, Asks);
            Assert.That(m.Limit, Is.EqualTo("13"));
        }

        [Test]
        public void ANumberBeyondTheListDoesNothing()
        {
            var m = Opened();
            m.Press(3, Goods, Asks);
            m.Press(7, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Goods));
        }

        [Test]
        public void TypingReplacesTheDefaultAndEditsTheFieldInFocus()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(1, Goods, Asks);
            m.Backspace();
            Assert.That(m.Quantity, Is.EqualTo(""));
            m.TypeDigit(2); m.TypeDigit(5);
            Assert.That(m.Quantity, Is.EqualTo("25"));
            m.SwitchField();
            Assert.That(m.EditingLimit, Is.True);
            m.Backspace(); m.Backspace();
            m.TypeDigit(9);
            Assert.That(m.Limit, Is.EqualTo("9"));
            Assert.That(m.Quantity, Is.EqualTo("25"));
        }

        [Test]
        public void ASaleHasNoLimitField()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(2, Goods, Asks);   // sell
            m.SwitchField();
            Assert.That(m.EditingLimit, Is.False);
            int q; double l;
            Assert.That(m.TryOrder(out q, out l), Is.True);
            Assert.That(q, Is.EqualTo(1));
        }

        [Test]
        public void ABuyNeedsAQuantityAndALimit()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(2, Goods, Asks); m.Press(1, Goods, Asks);   // isotopes, no known price
            int q; double l;
            Assert.That(m.Limit, Is.EqualTo(""));
            Assert.That(m.TryOrder(out q, out l), Is.False);
            m.SwitchField(); m.TypeDigit(8);
            Assert.That(m.TryOrder(out q, out l), Is.True);
            Assert.That(l, Is.EqualTo(8.0));
            m.SwitchField(); m.Backspace();
            Assert.That(m.TryOrder(out q, out l), Is.False);   // no quantity
        }

        [Test]
        public void ASetQuantityReplacesWhatWasTyped_AndNeverGoesBelowZero()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(1, Goods, Asks);
            m.SetQuantity(42);
            Assert.That(m.Quantity, Is.EqualTo("42"));
            m.SetQuantity(-5);
            Assert.That(m.Quantity, Is.EqualTo("0"));
        }

        [Test]
        public void ClickingAFieldFocusesIt_ButASaleHasNoLimit()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(1, Goods, Asks);
            m.FocusField(true);
            Assert.That(m.EditingLimit, Is.True);
            m.FocusField(false);
            Assert.That(m.EditingLimit, Is.False);

            m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(2, Goods, Asks);   // sell
            m.FocusField(true);
            Assert.That(m.EditingLimit, Is.False);
        }

        [Test]
        public void WithTradeDisabled_TheTradeNumberDoesNothing()
        {
            var m = Opened();
            m.TradeEnabled = false;
            m.Press(3, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
            Assert.That(m.Press(2, Goods, Asks), Is.EqualTo(MenuAction.SendPrices));   // the rest still work
            m.TradeEnabled = true;
            m.Press(3, Goods, Asks);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Goods));
        }

        [Test]
        public void LosingTradeInTheMiddleOfAnOrder_SendsTheMenuBackToTheFirstScreen()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(1, Goods, Asks);
            m.TradeEnabled = false;
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
            Assert.That(m.Quantity, Is.EqualTo(""));
            Assert.That(m.IsOpen, Is.True);
        }

        [Test]
        public void CompletingAnOrderReturnsToTheFirstScreen()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(1, Goods, Asks);
            m.CompleteOrder();
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
            Assert.That(m.IsOpen, Is.True);
            Assert.That(m.Quantity, Is.EqualTo(""));
        }

        [Test]
        public void AFieldHoldsAtMostNineDigits()
        {
            var m = Opened();
            m.Press(3, Goods, Asks); m.Press(1, Goods, Asks); m.Press(2, Goods, Asks);
            m.Backspace();
            for (int i = 0; i < 15; i++) m.TypeDigit(7);
            Assert.That(m.Quantity.Length, Is.EqualTo(CommsMenu.MaxDigits));
        }
    }
}

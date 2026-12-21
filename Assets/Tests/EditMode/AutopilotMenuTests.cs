using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class AutopilotMenuTests
    {
        private static CommsMenu OnAutopilot() { var m = new CommsMenu(); m.OpenAutopilot(); return m; }

        [Test]
        public void TheAutopilotKeyOpensTheAutopilotPage_AndClosesItAgain()
        {
            var m = new CommsMenu();
            m.ToggleAutopilot();
            Assert.That(m.IsOpen, Is.True);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Autopilot));
            m.ToggleAutopilot();
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void TheAutopilotKeyFromAnotherPageSwitchesToTheAutopilotPage()
        {
            var m = new CommsMenu();
            m.Open();
            m.ToggleAutopilot();
            Assert.That(m.IsOpen, Is.True);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Autopilot));
        }

        [Test]
        public void TheNumbersAskForTheThreeActions_AndCloseTheMenu()
        {
            var m = OnAutopilot();
            Assert.That(m.Press(1, null, null), Is.EqualTo(MenuAction.AutopilotFly));
            Assert.That(m.IsOpen, Is.False);

            m = OnAutopilot();
            Assert.That(m.Press(2, null, null), Is.EqualTo(MenuAction.AutopilotStop));
            Assert.That(m.IsOpen, Is.False);

            m = OnAutopilot();
            Assert.That(m.Press(3, null, null), Is.EqualTo(MenuAction.AutopilotOff));
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void OtherNumbersDoNothing_AndLeaveThePageOpen()
        {
            var m = OnAutopilot();
            Assert.That(m.Press(4, null, null), Is.EqualTo(MenuAction.None));
            Assert.That(m.Press(9, null, null), Is.EqualTo(MenuAction.None));
            Assert.That(m.IsOpen, Is.True);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Autopilot));
        }

        [Test]
        public void ZeroAndEscCloseIt()
        {
            var m = OnAutopilot();
            m.Press(0, null, null);
            Assert.That(m.IsOpen, Is.False);

            m = OnAutopilot();
            m.Back();
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void TheCommsKeyFromTheAutopilotPageGoesToTheCommsScreens_ThenClosesThem()
        {
            var m = OnAutopilot();
            m.Toggle();
            Assert.That(m.IsOpen, Is.True);
            Assert.That(m.Page, Is.EqualTo(MenuPage.Root));
            m.Toggle();
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void NumbersDoNothingWhileTheMenuIsClosed()
        {
            var m = new CommsMenu();
            Assert.That(m.Press(1, null, null), Is.EqualTo(MenuAction.None));
        }
    }
}

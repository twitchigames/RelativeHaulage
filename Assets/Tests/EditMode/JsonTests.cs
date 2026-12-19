using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class JsonTests
    {
        private static object Parse(string text)
        {
            object value;
            string problem;
            Assert.That(Json.TryParse(text, out value, out problem), Is.True, problem);
            return value;
        }

        [Test]
        public void ADesignFileComesBackTheSame()
        {
            const string text = "{\"version\":1,\"name\":\"Ran \\\"Trade\\\"\",\"parts\":[{\"id\":\"p1\",\"options\":{\"size\":200.5},\"at\":null}],"
                + "\"paint\":{\"p1|6|-1\":[\"armor\",\"#d32a20\",null,0]},\"mirror\":true,\"empty\":{},\"none\":[]}";
            Assert.That(Json.Write(Parse(text)), Is.EqualTo(text));
        }

        [Test]
        public void EscapesAndSpacesAreRead()
        {
            var named = (Dictionary<string, object>)Parse("\uFEFF { \"a\\u00e9\" : \"x\\n\\/\\\\\" ,\n\"b\" : [ 1 , -2.5e1 , false ] } ");
            Assert.That(named["a\u00e9"], Is.EqualTo("x\n/\\"));
            Assert.That(named["b"], Is.EqualTo(new List<object> { 1.0, -25.0, false }));
            Assert.That(Parse(Json.Write("line\n\t\u0001")), Is.EqualTo("line\n\t\u0001"));
        }

        [Test]
        public void NumbersDoNotDependOnTheLanguageOfTheComputer()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");   // writes 0,5
                Assert.That(Json.Write(new List<object> { 0.5, 3 }), Is.EqualTo("[0.5,3]"));
                Assert.That(Parse("0.5"), Is.EqualTo(0.5));
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\" 1}")]
        [TestCase("{a:1}")]
        [TestCase("[1,]")]
        [TestCase("[1] 2")]
        [TestCase("\"no end")]
        [TestCase("\"\\q\"")]
        [TestCase("\"\\u12\"")]
        [TestCase("tru")]
        [TestCase("1-2")]
        [TestCase("1e999")]
        public void WhatIsNotJsonIsRefusedWithAReason(string text)
        {
            object value;
            string problem;
            Assert.That(Json.TryParse(text, out value, out problem), Is.False);
            Assert.That(problem, Does.StartWith("Not valid JSON"));
        }

        [Test]
        public void AVeryDeepFileIsRefusedInsteadOfCrashing()
        {
            object value;
            string problem;
            Assert.That(Json.TryParse(new string('[', 100000), out value, out problem), Is.False);
        }

        [Test]
        public void WhatJsonCannotHoldIsRefused()
        {
            Assert.Throws<ArgumentException>(() => Json.Write(double.NaN));
            Assert.Throws<ArgumentException>(() => Json.Write(new Vec3(1, 2, 3)));
        }
    }
}

using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace RelativisticTrader.Core.Tests
{
    /// <summary>Loads the base game's goods and economies from the real data files once, before any test that needs them.</summary>
    [SetUpFixture]
    public class GoodsTestSetup
    {
        public static string DataRoot { get { return Path.Combine(Application.dataPath, "StreamingAssets"); } }

        [OneTimeSetUp]
        public void LoadBaseGoods()
        {
            GoodsCatalog.LoadFolder(DataRoot);
        }
    }

    /// <summary>The four goods that ship with the game, found by id, so tests do not depend on the order of the catalogue.</summary>
    public static class TestGoods
    {
        public static Good Food { get { return GoodsCatalog.Find("food"); } }
        public static Good Isotopes { get { return GoodsCatalog.Find("isotopes"); } }
        public static Good Machinery { get { return GoodsCatalog.Find("machinery"); } }
        public static Good Electronics { get { return GoodsCatalog.Find("electronics"); } }

        public static int Economy(string id) { return GoodsCatalog.EconomyIndex(id); }

        /// <summary>Runs a test body against a small catalogue made from text, then puts the base game's files back.</summary>
        public static void WithCatalogue(string[] economyTexts, string[] goodTexts, Action body)
        {
            var economies = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>();
            var goods = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>();
            for (int i = 0; i < economyTexts.Length; i++) economies.Add(new System.Collections.Generic.KeyValuePair<string, string>("economy" + i + ".txt", economyTexts[i]));
            for (int i = 0; i < goodTexts.Length; i++) goods.Add(new System.Collections.Generic.KeyValuePair<string, string>("good" + i + ".txt", goodTexts[i]));
            try
            {
                GoodsCatalog.Load(economies, goods);
                body();
            }
            finally { GoodsCatalog.LoadFolder(GoodsTestSetup.DataRoot); }
        }
    }
}

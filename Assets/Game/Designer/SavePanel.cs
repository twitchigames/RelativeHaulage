using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>The Save page. Left: designs to start from or to open. Right: the faction that this one is saved for.</summary>
public sealed partial class DesignerPanels
{
    private int _factionsRead;   // goes up when the list of saved factions has to be read again

    /// <summary>Reads the list of saved factions again the next time it is shown.</summary>
    public void ForgetFactions() { _factionsRead++; }

    private void MakeFactions(LiveArea area)
    {
        AddHeading(area, "Start");
        Add(area, area, "New station", () => _screen.StartNew(DesignKind.Station));
        Add(area, area, "New ship", () => _screen.StartNew(DesignKind.Ship));
        Add(area, area, "Example station", () => _screen.OpenSample("station"));
        Add(area, area, "Example ship", () => _screen.OpenSample("ship"));
        if (_screen.Session.HasUnsavedChanges) AddText(area, "Your design is not saved yet. Save it first if you want to keep it.").style.color = HudStyle.Warn;
        AddHeading(area, "My factions");
        List<FactionFolder> factions = FactionFiles.LoadAll();
        if (factions.Count == 0) AddText(area, "None yet.", true);
        foreach (FactionFolder faction in factions)
        {
            FactionFolder own = faction;
            AddText(area, own.Details.Name + ", " + own.Details.HomeStar);
            foreach (string use in own.SavedUses()) Add(area, area, "Open " + use, () => _screen.OpenSaved(own, use));
        }
    }

    private void MakeSave(LiveArea area)
    {
        AddHeading(area, "Save as my faction");
        AddText(area, "Faction name");
        AddField(area, area, LongestName, () => State.FactionName, name => State.FactionName = name);
        AddText(area, "Home star");
        AddField(area, area, LongestName, () => State.HomeStar, star => State.HomeStar = star);
        if (_screen.Session.Kind == DesignKind.Station)
        {
            AddText(area, "This station is for");
            foreach (EconomyDef economy in GoodsCatalog.Economies.Where(e => FactionFolder.IsUse(e.Id))) AddUse(area, economy.Name, economy.Id);
            if (GoodsCatalog.EconomyIndex(FactionFolder.ShipyardUse) < 0) AddUse(area, "Shipyard", FactionFolder.ShipyardUse);
        }
        AddHeading(area, "Faction colour");
        AddColours(area, () => State.FactionColour, colour => State.FactionColour = colour);
        AddHeading(area, "Done?");
        Add(area, area, "Save", () => _screen.Save(), null, () => State.CanSave);
    }

    private void AddUse(LiveArea area, string name, string use) { Add(area, area, name, () => State.Use = use, () => State.Use == use); }
}

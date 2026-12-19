using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Saves the player's factions and reads them again. FactionFolder has the rules for names and places, and this class does the
/// reading and writing. Designs are passed as the plain values of their file (see Json).
///
/// Everything is kept under Application.persistentDataPath. StreamingAssets belongs to the installed game: on many computers
/// the game may not write there, and an update can replace it.
/// </summary>
public static class FactionFiles
{
    private const string FreshExtension = ".new";
    private const string PreviousExtension = ".previous";

    /// <summary>The folder that the player's own Mods folder is in.</summary>
    public static string Root { get { return Application.persistentDataPath; } }

    /// <summary>
    /// Saves a design as the trade station, the ship and so on (the use) of a faction, with the faction's details. The faction is
    /// made if it is new. Returns false, with a problem to show to the player, if it could not be saved.
    /// </summary>
    public static bool TrySave(FactionFolder faction, string use, IDictionary<string, object> design, out string problem)
    {
        string text = Json.Write(design);
        object written;
        if (!Json.TryParse(text, out written, out problem)) return false;
        problem = FactionFolder.ProblemWithDesign(written, use);   // checked as it will be read, so nothing is saved that cannot be opened
        if (problem != null) return false;
        try
        {
            MoveToNewHome(faction);
            WriteWhole(faction.DesignPath(use), text);
            WriteWhole(faction.DetailsPath, faction.DetailsText());   // last: a faction only counts once its details are there
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            problem = "The faction could not be saved: " + e.Message;
            return false;
        }
    }

    /// <summary>The factions the player has saved. A damaged one is left out and reported in the log.</summary>
    public static List<FactionFolder> LoadAll()
    {
        var problems = new List<string>();
        List<FactionFolder> found = FactionFolder.FindAll(Root, problems);
        foreach (string problem in problems) Debug.LogWarning("Faction left out: " + problem);
        return found;
    }

    /// <summary>Reads a faction's design for a use. Returns false, with a problem to show to the player, if that is not possible.</summary>
    public static bool TryLoadDesign(FactionFolder faction, string use, out Dictionary<string, object> design, out string problem)
    {
        design = null;
        object value;
        try
        {
            if (!Json.TryParse(File.ReadAllText(faction.DesignPath(use)), out value, out problem)) return false;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            problem = "The design could not be read: " + e.Message;
            return false;
        }
        problem = FactionFolder.ProblemWithDesign(value, use);
        if (problem == null) design = (Dictionary<string, object>)value;
        return problem == null;
    }

    /// <summary>The designs are in a folder named for the home star, so they have to come along when the player picks another star.</summary>
    private static void MoveToNewHome(FactionFolder faction)
    {
        FactionDetails before;
        string ignored;
        if (!faction.Exists || !FactionFolder.TryReadDetails(File.ReadAllText(faction.DetailsPath), out before, out ignored)) return;
        foreach (string kind in new[] { FactionFolder.StationsFolder, FactionFolder.ShipsFolder })
        {
            string from = faction.HomeFolder(kind, before.HomeStar), to = faction.HomeFolder(kind, faction.Details.HomeStar);
            if (Directory.Exists(from) && !Directory.Exists(to)) Directory.Move(from, to);
        }
    }

    /// <summary>Writes next to the file first and then swaps, so that a crash never leaves half a file. The version before is kept.</summary>
    private static void WriteWhole(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string fresh = path + FreshExtension;
        File.WriteAllText(fresh, text);
        if (File.Exists(path)) File.Replace(fresh, path, path + PreviousExtension);
        else File.Move(fresh, path);
    }
}

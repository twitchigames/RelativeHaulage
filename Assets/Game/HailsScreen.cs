using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The hails screen: every hail that has reached the ship, newest first, from any station. It opens over the target panel from
/// the hail icon in the panel's corner, and is separate from comms, which is only about the station being talked to. Esc or C
/// closes it, and opening comms closes it too. A hail never changes the target: clicking a sender's name targets that station.
/// HudPanels owns it and draws its lines; the hails themselves come from the ship's message log (Core).
/// </summary>
public sealed class HailsScreen
{
    /// <summary>A sender's line: ChoiceSender - n targets the sender of the n-th hail shown, newest first.</summary>
    public const int ChoiceSender = -100;
    /// <summary>The line that closes the screen.</summary>
    public const int ChoiceClose = 0;

    private const int MaxLines = 21;
    private const int WrapChars = 40;

    private readonly ShipController _ship;
    // Hails that were unread when the screen showed them, so they keep their NEW mark while it stays open.
    private readonly HashSet<Message> _fresh = new HashSet<Message>();

    public HailsScreen(ShipController ship) { _ship = ship; }

    public bool IsOpen { get; private set; }

    public void Open() { IsOpen = true; }

    public void Close()
    {
        IsOpen = false;
        _fresh.Clear();
    }

    /// <summary>Hails that have reached the ship and not been read yet, for the icon.</summary>
    public int Unread { get { return _ship.Messages != null ? _ship.Messages.UnreadCount(HailWatcher.Category) : 0; } }

    /// <summary>Called every frame. Esc closes the screen, and so does opening comms (C), which uses the same space.</summary>
    public void ReadInput(bool commsOpen)
    {
        if (!IsOpen) return;
        if (commsOpen || ShipInput.PressedMenuKey(MenuKey.Escape)) Close();
    }

    /// <summary>A click on a line: a sender's name targets it, and the close line closes the screen.</summary>
    public void Click(int choice)
    {
        if (!IsOpen || choice == CommsView.NoChoice) return;
        if (choice == ChoiceClose) { Close(); return; }
        if (choice > ChoiceSender || _ship.Messages == null) return;
        List<Message> hails = _ship.Messages.OfCategory(HailWatcher.Category);
        int index = ChoiceSender - choice;
        if (index >= 0 && index < hails.Count && hails[index].Station >= 0) _ship.SetStationTarget(hails[index].Station);
    }

    /// <summary>The lines the screen draws, top to bottom. Showing a hail marks it read.</summary>
    public void BuildLines(List<CommsView.Line> o)
    {
        List<Message> hails = _ship.Messages != null ? _ship.Messages.OfCategory(HailWatcher.Category) : new List<Message>();
        o.Add(new CommsView.Line(hails.Count == 0 ? "NO HAILS RECEIVED" : "CLICK A NAME TO TARGET IT", CommsView.LineStyle.Dim));
        o.Add(new CommsView.Line("ESC  CLOSE", CommsView.LineStyle.Dim, ChoiceClose));

        for (int i = 0; i < hails.Count && o.Count < MaxLines; i++)
        {
            Message m = hails[i];
            if (m.Unread) { _fresh.Add(m); m.Unread = false; }
            string date = GameCalendar.FormatDate(GameCalendar.FromYears(m.SenderClockYears, _ship.startYear));
            o.Add(new CommsView.Line("", CommsView.LineStyle.Dim));
            o.Add(new CommsView.Line((_fresh.Contains(m) ? "NEW  " : "") + m.SenderName.ToUpperInvariant(), CommsView.LineStyle.Bright, ChoiceSender - i));
            o.Add(new CommsView.Line(m.Kind.ToUpperInvariant() + "   SENT " + date, CommsView.LineStyle.Dim));
            foreach (string text in Wrap(m.Text, WrapChars))
            {
                if (o.Count >= MaxLines) break;
                o.Add(new CommsView.Line(text, m.Kind == "warning" ? CommsView.LineStyle.Warn : CommsView.LineStyle.Normal));
            }
        }
    }

    // Breaks text into lines of at most a width, at spaces where it can. Newlines in the text start new lines.
    private static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (string para in (text ?? "").Split('\n'))
        {
            string rest = para.Trim();
            while (rest.Length > width)
            {
                int cut = rest.LastIndexOf(' ', width);
                if (cut <= 0) cut = width;
                lines.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            lines.Add(rest);
        }
        return lines;
    }
}

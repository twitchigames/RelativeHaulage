using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// One message that has reached the ship. It carries the date it was sent on the sender's own clock, because information in
    /// this game always has a date, and when it arrived.
    /// </summary>
    public sealed class Message
    {
        /// <summary>What sort of contact it is: "hail" for now. News and mission messages will use this log too.</summary>
        public string Category = "";
        /// <summary>The hail's kind (warning, traffic, advert, beacon or any word), for grouping and marking.</summary>
        public string Kind = "";
        /// <summary>The id of the file it came from.</summary>
        public string SourceId = "";
        /// <summary>The station that sent it, or -1.</summary>
        public int Station = -1;
        public string SenderName = "";
        /// <summary>The text with its placeholders filled in.</summary>
        public string Text = "";
        /// <summary>Galaxy time it was sent. Hidden from the player; kept for ordering and checks.</summary>
        public double SentAt;
        /// <summary>The sender's own clock when it was sent, in years from the start. This is the date the player sees.</summary>
        public double SenderClockYears;
        /// <summary>Galaxy time it reached the ship.</summary>
        public double ReceivedAt;
        /// <summary>The ship's own clock when it arrived, in years.</summary>
        public double ReceivedShipYears;
        public bool Unread = true;

        // ---- News ----

        /// <summary>A news item's headline, with its placeholders filled in. Empty for other messages.</summary>
        public string Title = "";
        /// <summary>The broadcaster that sent a news item: its name, and its id.</summary>
        public string Network = "";
        public string NetworkId = "";
        /// <summary>Galaxy time the event a news item reports happened. Hidden from the player; used to sort by event.</summary>
        public double EventAt;
        /// <summary>The sender's own clock when the event happened, in years from the start. This is the event date the player sees.</summary>
        public double EventClockYears;
        /// <summary>The broadcaster's call to action under big news, for a player who is not subscribed. Empty otherwise.</summary>
        public string Promo = "";
    }

    /// <summary>
    /// Every message that has reached the ship, newest first. It keeps a set number and lets the oldest go.
    /// </summary>
    public sealed class MessageLog
    {
        public const int DefaultCapacity = 200;

        private readonly List<Message> _messages = new List<Message>();   // newest first
        private readonly int _capacity;

        public MessageLog(int capacity = DefaultCapacity)
        {
            _capacity = Math.Max(1, capacity);
        }

        public int Count { get { return _messages.Count; } }

        /// <summary>A message by place, 0 being the newest.</summary>
        public Message this[int index] { get { return _messages[index]; } }

        /// <summary>Goes up each time a message is added or read, so a view can tell when to redraw.</summary>
        public int Version { get; private set; }

        public void Add(Message m)
        {
            if (m == null) return;
            _messages.Insert(0, m);
            if (_messages.Count > _capacity) _messages.RemoveAt(_messages.Count - 1);
            Version++;
        }

        /// <summary>Say that a message already in the log has changed, such as a beacon's newer date, so views redraw.</summary>
        public void Touch() { Version++; }

        public int UnreadCount(string category = null)
        {
            int n = 0;
            foreach (Message m in _messages)
                if (m.Unread && (category == null || m.Category == category)) n++;
            return n;
        }

        public void MarkAllRead(string category = null)
        {
            bool changed = false;
            foreach (Message m in _messages)
                if (m.Unread && (category == null || m.Category == category)) { m.Unread = false; changed = true; }
            if (changed) Version++;
        }

        /// <summary>The messages of one category, newest first.</summary>
        public List<Message> OfCategory(string category)
        {
            var list = new List<Message>();
            foreach (Message m in _messages) if (m.Category == category) list.Add(m);
            return list;
        }

        public void Clear()
        {
            _messages.Clear();
            Version++;
        }
    }
}

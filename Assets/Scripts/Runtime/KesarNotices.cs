using System;
using System.Collections.Generic;

/// <summary>One line for the player: what kind, how urgent, how long. The same key said again refreshes the line instead of making a second one.</summary>
public struct KesarNotice
{
    public enum Kind { Info, Good, Money, Job, Vehicle, Save, Warning, Danger }
    public Kind kind; public string title, text, key; public float seconds; public int priority;
}

/// <summary>
/// The one queue of messages (jobs, money, saving, tips, warnings), with no Unity in it so the quick tests can check it: at most
/// <see cref="Shown"/> at once, the most urgent first and then the oldest, no line twice, and old unimportant ones dropped before the queue grows long.
/// </summary>
public sealed class KesarNoticeQueue
{
    public sealed class Item { public KesarNotice n; public float until; public int count = 1; public int order; public bool showing; }
    public const int Shown = 3, Kept = 12;

    readonly List<Item> _items = new List<Item>(); int _order;
    public IReadOnlyList<Item> Items => _items;
    /// <summary>Rises whenever what is on screen changes.</summary>
    public int Version { get; private set; }
    /// <summary>While the world loads or is left: lines wait, and none of their time runs out unseen.</summary>
    public bool Held;

    public void Say(KesarNotice n, float now)
    {
        if (string.IsNullOrEmpty(n.text) && string.IsNullOrEmpty(n.title)) return;
        if (string.IsNullOrEmpty(n.key)) n.key = n.kind + "|" + n.title + "|" + n.text; if (n.seconds <= 0f) n.seconds = 3f;
        var old = _items.Find(i => i.n.key == n.key);
        if (old != null) { old.n = n; old.count++; if (old.showing) old.until = now + n.seconds; Version++; return; }
        _items.Add(new Item { n = n, order = _order++ });
        while (_items.Count > Kept) { Item worst = null; foreach (var i in _items) if (!i.showing && (worst == null || i.n.priority < worst.n.priority || i.n.priority == worst.n.priority && i.order < worst.order)) worst = i; if (worst == null) break; _items.Remove(worst); }
        Step(now);
    }

    /// <summary>Takes down what is over and puts up what waits. A line's time runs only while it is on screen.</summary>
    public void Step(float now)
    {
        if (Held) return; bool changed = _items.RemoveAll(i => i.showing && now >= i.until) > 0; int up = 0; foreach (var i in _items) if (i.showing) up++;
        while (up < Shown)
        {
            Item next = null; foreach (var i in _items) if (!i.showing && (next == null || i.n.priority > next.n.priority || i.n.priority == next.n.priority && i.order < next.order)) next = i;
            if (next == null) break; next.showing = true; next.until = now + next.n.seconds; up++; changed = true;
        }
        if (changed) Version++;
    }

    public void Clear() { if (_items.Count == 0) return; _items.Clear(); Version++; }
}

/// <summary>
/// The order of the open screens, with no Unity in it: the top one has the keys; closing gives them back to the one under it. What the open
/// screens ask of the world (held, clock stopped) is worked out here, in one place.
/// </summary>
public sealed class KesarScreenStack<T> where T : class
{
    readonly List<T> _s = new List<T>();
    public T Top => _s.Count > 0 ? _s[_s.Count - 1] : null;
    public int Count => _s.Count;
    public IReadOnlyList<T> All => _s;
    public void Push(T t) { if (t != null && !_s.Contains(t)) _s.Add(t); }
    /// <summary>Takes this one off, and everything opened over it; the ones taken, top first.</summary>
    public List<T> Pop(T t) { var gone = new List<T>(); int at = _s.IndexOf(t); if (at < 0) return gone; for (int i = _s.Count - 1; i >= at; i--) { gone.Add(_s[i]); _s.RemoveAt(i); } return gone; }
    public bool Any(Predicate<T> p) => _s.Exists(p);
}

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one interaction resolver of the Kesar player (his order 2026-12-23). Every frame each source adds what could be done from where the player
/// stands: doors (<see cref="KesarPlayer"/>), delivery collect and deliver, the chai and the ending (<see cref="KesarJobs"/>). Each candidate says
/// its action, the target's id, distance, whether it is seen and in reach, its priority, its prompt and, when it cannot be done, why. The best
/// available one is shown; one press of the use action does exactly that one. A delivery point outranks a door only while every one of its
/// conditions holds (LIFE-008), so elsewhere the door works as before.
///
/// Input comes through <see cref="GameInput"/> actions: <see cref="GameAction.Interact"/> (E on PC, from ControlSettings) is the contextual use.
/// Reserved, with no bindings yet: <see cref="Verb.Grab"/> (G: grab, carry, place or drop) and <see cref="Verb.Throw"/> (F). When they come,
/// their keys go through ControlSettings, and any hold also accepts tap-to-latch (touchpad rule). Docs/OBJECT_INTERACTION_AND_STORAGE.md.
/// </summary>
[DefaultExecutionOrder(15)]
public sealed class KesarInteract : MonoBehaviour
{
    /// <summary>What a candidate does.</summary>
    public enum Kind { Door, Collect, Deliver, Buy, Finish, Hint, Car }

    /// <summary>The verbs. Only Use is bound now; Grab and Throw are names kept for the carrying work.</summary>
    public enum Verb { Use, Grab, Throw }

    /// <summary>Priorities: a job point that holds outranks a door; a hint (wrong house, nothing collected yet) only when nothing else is there.</summary>
    public const int JobPriority = 30, CarPriority = 25, DoorPriority = 20, HintPriority = 5;

    public struct Candidate
    {
        public Kind kind; public Verb verb; public string target, prompt, reason; public float distance; public bool visible, inReach, showWhenUnavailable; public int priority;
        public Action act;
        public bool Available => visible && inReach && string.IsNullOrEmpty(reason) && act != null;
        public override string ToString() => $"{kind} {target} {distance:0.00} m {(Available ? "ready" : "no: " + reason)} p{priority} '{prompt}'";
    }

    /// <summary>Something that offers candidates: added once, asked every frame.</summary>
    public interface ISource { void Gather(KesarInteract who, List<Candidate> into); }

    public static KesarInteract Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    readonly List<ISource> _sources = new List<ISource>();
    readonly List<Candidate> _all = new List<Candidate>();

    /// <summary>This frame's candidates, the ones that cannot be done included (with their reason), for the prompt and the tests.</summary>
    public IReadOnlyList<Candidate> All => _all;
    /// <summary>The one a press does now, if any.</summary>
    public Candidate? Best { get; private set; }
    /// <summary>How many actions presses have done (tests: one press, one action).</summary>
    public int Done { get; private set; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public void Add(ISource s) { if (s != null && !_sources.Contains(s)) _sources.Add(s); }
    public void Remove(ISource s) => _sources.Remove(s);

    /// <summary>Asks every source and picks the best available candidate: highest priority, then nearest.</summary>
    public Candidate? Resolve()
    {
        _all.Clear(); foreach (var s in _sources) s.Gather(this, _all);
        Candidate? best = null;
        foreach (var c in _all) if (c.Available && (best == null || c.priority > best.Value.priority || c.priority == best.Value.priority && c.distance < best.Value.distance)) best = c;
        Best = best; return best;
    }

    /// <summary>What the prompt shows: the best one with its key, else something seen and in reach that says why it cannot be done (a locked door).</summary>
    public string PromptLine(string key)
    {
        if (Best != null) return $"[{key}]  {Best.Value.prompt}";
        foreach (var c in _all) if (c.showWhenUnavailable && c.visible && c.inReach && !string.IsNullOrEmpty(c.prompt)) return c.prompt;
        return "";
    }

    /// <summary>One press: does the best candidate only. Returns what it did.</summary>
    public Candidate? Press(Verb verb = Verb.Use)
    {
        var b = Best; if (b == null || b.Value.verb != verb) return null;
        // a second press on the same thing within RepeatGap is a bounce or a double tap, not a second purchase or toggle
        string key = b.Value.kind + "/" + b.Value.target; if (key == _lastKey && Time.unscaledTime - _lastAt < RepeatGap) return null;
        _lastKey = key; _lastAt = Time.unscaledTime; Best = null; Done++; b.Value.act(); return b;
    }

    /// <summary>Seconds in which the same action on the same target is not done again.</summary>
    public const float RepeatGap = 0.5f;
    string _lastKey = ""; float _lastAt = -10f;
}

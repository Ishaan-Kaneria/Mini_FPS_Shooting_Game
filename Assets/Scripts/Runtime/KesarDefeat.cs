using System;
using UnityEngine;

/// <summary>
/// The player's defeat and respawn in Kesar (lane G, M1 / PT-1b). When the player's Health reaches zero the body is Defeated;
/// after KesarCombat.json defeat.respawn_delay_s they wake at the place lane A's <see cref="FindRespawn"/> gives (the nearest
/// clinic, DECISIONS 2026-12-06, or the district's way in), with health refilled and the reaction cleared.
///
/// The cost is undecided by Ishaan (ROADMAP_V2 section 11): defeat.cost_credits, 0 now. When it is above 0 it is charged once per
/// defeat through <see cref="Charge"/>, which lane A points at the demo credits' one owner (ECON-004); it never touches the main
/// game's <see cref="Wallet"/>, never ends the world (CLAUDE.md "Nothing ends the world but leaving") and calls no Finish.
/// Host only. Added and wired by lane A; it moves the player only through <see cref="Place"/> when one is given.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarDefeat : MonoBehaviour
{
    /// <summary>Lane A: where to wake, from where the player fell (the local position) -> the local position and yaw. Null: where they fell.</summary>
    public Func<Vector3, (Vector3 position, float yaw)> FindRespawn;
    /// <summary>Lane A: puts the player there (its motor, its CharacterController, the origin shift). Null: the transform is set.</summary>
    public Action<Vector3, float> Place;
    /// <summary>Lane A: takes the defeat cost from the demo credits' owner (ECON-004); true when charged. Called only for a cost above 0.</summary>
    public Func<int, bool> Charge;

    /// <summary>Raised when the player is defeated, and when they wake.</summary>
    public event Action<KesarDefeat> Defeated, Respawned;

    public KesarHitTarget Target { get; private set; }
    public bool IsDefeated { get; private set; }
    public float DefeatedAt { get; private set; } = -1f;
    /// <summary>Where they fell and where they woke (local positions), and the counts, for the checks and the report.</summary>
    public Vector3 FellAt, WokeAt;
    public int Defeats, Respawns, Charged;
    public int LastCost;

    Action<Health> _onDied;

    /// <summary>Adds the defeat to the player (and its target, sized from data). Lane A gives the three delegates.</summary>
    public static KesarDefeat Attach(GameObject player)
    {
        var t = KesarHitTarget.Attach(player, KesarBodyRole.Player);
        var d = player.GetComponent<KesarDefeat>(); if (d == null) d = player.AddComponent<KesarDefeat>();
        d.Bind(t);
        return d;
    }

    void OnEnable() { var t = GetComponent<KesarHitTarget>(); if (t != null) Bind(t); }
    void OnDisable() { if (Target != null && Target.Health != null && _onDied != null) Target.Health.Died -= _onDied; _bound = false; }
    bool _bound;

    public void Bind(KesarHitTarget t)
    {
        if (_bound && Target == t) return;
        Target = t;
        if (t.Health != null) { _onDied ??= OnDied; t.Health.Died -= _onDied; t.Health.Died += _onDied; }
        _bound = true;
    }

    void OnDied(Health h)
    {
        if (IsDefeated) return;
        if (!KesarHits.ForceAuthority && !NetSession.IsAuthority) return;
        IsDefeated = true; DefeatedAt = KesarHits.Now; FellAt = transform.position; Defeats++;
        Defeated?.Invoke(this);
    }

    void Update() => Tick(KesarHits.Now);

    /// <summary>Wakes the player once the delay is over. Returns true on the frame they respawn.</summary>
    public bool Tick(float now)
    {
        if (!IsDefeated || now < DefeatedAt + KesarCombatRules.Current.defeat.respawn_delay_s) return false;
        Respawn(now);
        return true;
    }

    /// <summary>Wakes the player now (also a debug or a test's shortcut).</summary>
    public void Respawn(float now)
    {
        var rules = KesarCombatRules.Current.defeat;
        var (pos, yaw) = FindRespawn != null ? FindRespawn(FellAt) : (FellAt, transform.eulerAngles.y);
        if (Place != null) Place(pos, yaw);
        else { transform.position = pos; transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
        WokeAt = pos;
        LastCost = Mathf.Max(0, rules.cost_credits);
        if (LastCost > 0 && Charge != null && Charge(LastCost)) Charged++;
        if (Target != null) { Target.ResetForReuse(); Target.State.Revive(now); }   // full health, standing
        IsDefeated = false; Respawns++;
        Respawned?.Invoke(this);
    }
}

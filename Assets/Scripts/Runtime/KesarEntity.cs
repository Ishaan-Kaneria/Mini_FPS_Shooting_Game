using System;
using UnityEngine;

/// <summary>
/// A stable identity, independent of GameObjects, names and pooled bodies (Ishaan 2026-12-26, the architecture foundations before
/// PT-1b). "PLY-000001" for a player, "VEH-000001" for a persistent vehicle (ITEM-006's format). Empty for things that are not
/// remembered: a passer-by is never saved (NPC-006) and has only a <see cref="KesarEntity.Lifetime"/>.
/// </summary>
[Serializable]
public struct EntityId : IEquatable<EntityId>
{
    public string value;
    public EntityId(string value) { this.value = value ?? ""; }
    public bool IsValid => !string.IsNullOrEmpty(value);
    public string Kind => IsValid && value.Length > 3 ? value.Substring(0, 3) : "";
    public static EntityId Make(string kind, int number) => new EntityId($"{kind}-{number:000000}");
    public static readonly EntityId None = new EntityId("");
    public bool Equals(EntityId o) => string.Equals(value ?? "", o.value ?? "", StringComparison.Ordinal);
    public override bool Equals(object o) => o is EntityId e && Equals(e);
    public override int GetHashCode() => (value ?? "").GetHashCode();
    public static bool operator ==(EntityId a, EntityId b) => a.Equals(b);
    public static bool operator !=(EntityId a, EntityId b) => !a.Equals(b);
    public override string ToString() => IsValid ? value : "(none)";
}

/// <summary>
/// Who a body or a thing is. <see cref="Id"/> is its permanent identity (saved by its owner where it is saved; empty for what is
/// not remembered). <see cref="Lifetime"/> is this life of the body: a new number every time a pooled body is given to someone new,
/// so nothing that happened to the previous wearer (health, fear, injury, a reaction, a blow already counted) can be carried over.
/// Systems that keep state about a body listen to <see cref="Renewed"/> and clear theirs; a check keyed by
/// (source, attack, target lifetime) never mistakes the new person for the old one.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarEntity : MonoBehaviour
{
    public EntityId Id { get; private set; }
    public uint Lifetime { get; private set; }

    /// <summary>Raised on this entity when its body starts a new life (after <see cref="Lifetime"/> has changed).</summary>
    public event Action<KesarEntity> Renewed;

    static uint _nextLifetime;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _nextLifetime = 0; }

    void Awake() { if (Lifetime == 0) Lifetime = ++_nextLifetime; }

    /// <summary>Gives the permanent id (once; the same id again is allowed). A different id on an entity that has one is refused.</summary>
    public bool Assign(EntityId id)
    {
        if (!id.IsValid) return false;
        if (Id.IsValid && Id != id) { Debug.LogWarning($"[Kesar] {name} is {Id}; refused a second id {id}"); return false; }
        Id = id; return true;
    }

    /// <summary>A new life for a pooled body: a fresh lifetime, the permanent id dropped, and every listener told to clear its state.</summary>
    public uint Renew()
    {
        Id = EntityId.None; Lifetime = ++_nextLifetime;
        Renewed?.Invoke(this);
        return Lifetime;
    }

    /// <summary>The entity a collider, body part or component belongs to (its own object or a parent); added on first use.</summary>
    public static KesarEntity Of(Component c, bool add = false)
    {
        if (c == null) return null;
        var e = c.GetComponentInParent<KesarEntity>(true);     // a pooled body is made inactive: it is found all the same
        if (e == null && add) e = c.gameObject.AddComponent<KesarEntity>();
        return e;
    }

    /// <summary>The single player's id. Co-op players take theirs from their player record when M1.5's records reach Kesar.</summary>
    public static readonly EntityId Player = EntityId.Make("PLY", 1);
}

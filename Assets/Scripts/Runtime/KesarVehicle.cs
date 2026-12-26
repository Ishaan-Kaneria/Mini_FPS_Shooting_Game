using UnityEngine;

/// <summary>
/// A persistent vehicle's record (ITEM-006 rev 4, Ishaan 2026-12-26), with each part owned once and never copied:
/// <list type="bullet">
/// <item>identity: the <see cref="KesarEntity"/> id, "VEH-000001" style, never reused;</item>
/// <item>model: the <see cref="VehicleDesign"/> id (a model can be replaced or upgraded without losing ownership or state);</item>
/// <item>ownership: the owner's entity id (the player, or none);</item>
/// <item>condition: <see cref="VehicleDamage.State"/>, owned by the damage authority; read here, never kept twice.</item>
/// </list>
/// Temporary background traffic never has one. Saving it is the ITEM-006 Save v2 section, which waits for his approval of the
/// schema; until then the record lives for the session only.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarVehicle : MonoBehaviour
{
    public EntityId Id => Entity != null ? Entity.Id : EntityId.None;
    public string Model { get; private set; } = "";
    public EntityId Owner { get; private set; }
    public VehicleDamageState Condition => _damage != null ? _damage.State : null;

    KesarEntity _entity; VehicleDamage _damage;
    public KesarEntity Entity => _entity != null ? _entity : (_entity = KesarEntity.Of(this, true));

    /// <summary>The starter car, once claimed (<see cref="ClaimStarter"/>). Cleared on play.</summary>
    public static KesarVehicle Starter { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Starter = null; }

    /// <summary>Makes this car a persistent vehicle: its id, model and owner. Returns false if it already is a different vehicle.</summary>
    public bool Register(EntityId id, string model, EntityId owner)
    {
        if (!Entity.Assign(id)) return false;
        Model = model ?? ""; Owner = owner; _damage = GetComponent<VehicleDamage>();
        return true;
    }

    public void SetOwner(EntityId owner) { Owner = owner; }

    /// <summary>
    /// The starter car (ITEM-005) becomes VEH-000001, owned by the player, model "Saloon". It is recognised here, once, by the name the
    /// Unity builder gives it ("VEH-STARTER"): the one place that reads a name, until the builder writes the record itself (permanent
    /// Unity integration). Everything else asks <see cref="Starter"/>.
    /// </summary>
    public static KesarVehicle ClaimStarter()
    {
        if (Starter != null) return Starter;
        foreach (var car in Object.FindObjectsByType<DrivableCar>(FindObjectsSortMode.None))
        {
            if (!IsBuiltStarter(car)) continue;
            var v = car.GetComponent<KesarVehicle>(); if (v == null) v = car.gameObject.AddComponent<KesarVehicle>();
            if (!v.Id.IsValid) v.Register(StarterId, "Saloon", KesarEntity.Player);
            Starter = v; return v;
        }
        return null;
    }

    /// <summary>The builder's mark for the starter car, its object name: read only here (and by <see cref="ClaimStarter"/>), until the
    /// builder writes the record. A car that already has a record is judged by the record.</summary>
    public static bool IsBuiltStarter(DrivableCar car)
    {
        if (car == null) return false;
        var v = car.GetComponent<KesarVehicle>(); if (v != null && v.Id.IsValid) return v.Id == StarterId;
        return car.name.Contains("VEH-STARTER");
    }

    public static readonly EntityId StarterId = EntityId.Make("VEH", 1);

    /// <summary>The persistent vehicle record of a car, or null for a car that has none (traffic, a test copy).</summary>
    public static KesarVehicle Of(Component c) => c != null ? c.GetComponentInParent<KesarVehicle>() : null;
}

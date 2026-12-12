using System;

/// <summary>
/// The data-driven description of one physical, damageable prop (BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md, 2.1), as
/// the Blender library writes it (Tools/blender/export_physics_proto.py, props.json) and the builder copies onto each
/// <see cref="PhysicsProp"/>. Field names match the JSON exactly (JsonUtility). Plain data: no state, no statics.
/// </summary>
[Serializable]
public class PropSpecFile
{
    public PropSpecEntry[] props;
}

[Serializable]
public class PropSpecEntry
{
    public string id;
    /// <summary>movable, heavy, mounted, anchored, flexible (prototype: movable, heavy, mounted).</summary>
    public string cls = "movable";
    /// <summary>wood, ceramic, paper, electronics, steel, fabric: picks the collision sounds.</summary>
    public string material = "wood";
    public float mass = 1f;
    public float[] com;
    public float hp = 50f;
    /// <summary>Impulse (N s) under which a blow does no damage.</summary>
    public float threshold = 2f;
    /// <summary>Damage per N s of a blow above the threshold.</summary>
    public float hit_scale = 0.5f;
    /// <summary>Impact speed (m/s) under which a fall or collision does no damage.</summary>
    public float v_safe = 2f;
    /// <summary>Damage per (m/s over v_safe)^2 per kg of a fall or collision.</summary>
    public float fall_scale = 0.5f;
    public PropStage[] stages;
    public string[] fragments;
    public bool grabbable;
    public string screen;
    public PropMount mount;
    public PropHinge hinge;
    public PropDoors doors;
    public string[] contents;
    public float spill_tilt_deg = 35f;
}

[Serializable]
public class PropStage
{
    /// <summary>The share of hit points left at which this stage applies (1 = new, 0 = destroyed).</summary>
    public float at;
    /// <summary>scuff, crack_texture, screen, tear, detach, unmount, doors_open, spill, shatter.</summary>
    public string effect;
    public string texture;
    public string state;
    public string[] parts;
    public float tint;
}

[Serializable]
public class PropMount
{
    /// <summary>A single blow at least this strong tears it off its mount, whatever its hit points.</summary>
    public float break_impulse = 90f;
    public string[] keep_parts;
}

[Serializable]
public class PropHinge
{
    public string part;
    public string axis = "x";
    public float min, max;
}

[Serializable]
public class PropDoors
{
    public string[] parts;
    public float[] open_deg;
}

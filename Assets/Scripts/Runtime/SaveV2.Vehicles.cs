using System;
using System.Collections.Generic;

/// <summary>
/// The player's persistent vehicles (ITEM-006 rev 4, approved by Ishaan 2026-12-27; Docs/proposals/ITEM006_VEHICLE_SAVE.md). One
/// section, "vehicles", written by <see cref="KesarSave"/> (the only Kesar save owner) only when the world has a vehicle. Identity, model,
/// ownership, condition and place are separate fields, so a model can be replaced, an owner changed or a car moved without touching the
/// rest. Ids come from <see cref="Vehicles.nextNumber"/> and are never reused: a sold, destroyed or retired vehicle stays in the list,
/// retired. Background traffic is never here. Fields a later version adds (garages, theft, insurance, modifications, fuel) are ignored by
/// this reader and kept by the section version.
/// </summary>
public static partial class SaveV2
{
    /// <summary>The manifest version a save with vehicles is written as: an older build (manifest 1) opens it read-only instead of
    /// dropping the section it cannot read. A save without vehicles keeps manifest 1, so nothing else changes for it.</summary>
    public const int VehiclesManifest = 2;

    /// <summary>The manifest version this world is written as: 1 unless it has the vehicles section.</summary>
    public static int WrittenVersion(World w) => w.vehicles != null && w.vehicles.Used ? VehiclesManifest : 1;

    [Serializable] public class Vehicles
    {
        public int version = 1;
        /// <summary>The number of the next vehicle id (VEH-%06d). Only ever goes up.</summary>
        public long nextNumber = 1;
        public List<Vehicle> vehicles = new List<Vehicle>();
        public bool Used => vehicles.Count > 0;
        public Vehicle Find(string id) => vehicles.Find(v => v.id == id);
        /// <summary>A new permanent id: never one that was used before, whatever happened to that vehicle.</summary>
        public string Allocate()
        {
            long highest = 0; foreach (var v in vehicles) if (v.id != null && v.id.Length > 4 && long.TryParse(v.id.Substring(4), out long n) && n > highest) highest = n;
            if (nextNumber <= highest) nextNumber = highest + 1;
            return EntityId.Make("VEH", (int)nextNumber++).value;
        }
    }

    [Serializable] public class Vehicle
    {
        public string id, model = "", owner = "";
        /// <summary>"parked" is the only state written now: a car is never saved moving or half in the air.</summary>
        public string state = "parked";
        /// <summary>True world metres (never origin-shifted), as Character.x/y/z.</summary>
        public double x, y, z;
        public float yaw;
        public Spot recovery = new Spot();
        public VehicleCondition condition = new VehicleCondition();
        /// <summary>Sold, destroyed or retired: the id stays taken.</summary>
        public bool retired;
        public string retiredWhy = "";
    }

    [Serializable] public class Spot { public double x, y, z; public float yaw; public string slot = ""; }

    /// <summary>
    /// A vehicle's condition, versioned. Parts by name (never by index, so the list of parts can grow and a replacement model takes the
    /// parts it shares). The dents are the car-frame dent field (<see cref="CarDentField"/>: the 32-blow list it replaced was up to 20 cm
    /// out after a long session, the field 0.05 cm), the scratches the paint's own scratch map, both compressed: they belong to
    /// <see cref="model"/>, so a different model keeps the parts but not the marks. Loading never adds to it: everything is set exactly.
    /// </summary>
    [Serializable] public class VehicleCondition
    {
        public int version = 1;
        /// <summary>The model the blows and scratches were measured on.</summary>
        public string model = "";
        public List<KV> parts = new List<KV>();
        public Dents dents = new Dents();
        /// <summary>The paint's scratch map (Horizon skin), deflated, base64; empty when unscratched or unknown.</summary>
        public string paint = "";
        public List<string> glassGone = new List<string>();
        public List<KV> glassCracked = new List<KV>();
        /// <summary>Wear by name: tyres (TyreFL..TyreRR, 0-1) and dirt; more kinds later.</summary>
        public List<KV> wear = new List<KV>();
        /// <summary>Fuel, 0-1; -1 while the game has no fuel.</summary>
        public float fuel = -1f;
    }

    /// <summary>The dent field's lattice (car frame, metres) and its moved points (<see cref="CarDentField.Encode"/>).</summary>
    [Serializable] public class Dents { public float cell, ox, oy, oz; public int nx, ny, nz; public string data = ""; }
}

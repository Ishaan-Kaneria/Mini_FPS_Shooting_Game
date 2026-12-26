using System;
using UnityEngine;

/// <summary>
/// The only way production classes reach the automated checks (Ishaan 2026-12-26: no test-stage dependencies in production code).
/// Production classes offer what a check may use here and raise <see cref="SaveReady"/>. The test stage (KesarSaveStage) fills
/// itself in. No production class names it. Nothing here does anything in a player's session: <see cref="Asked"/> is false unless the
/// game was started with -kesarSaveTest.
/// </summary>
public static class KesarTestHooks
{
    /// <summary>The game was started for the automated checks.</summary>
    public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarSaveTest") >= 0;

    /// <summary>The Kesar save owner is ready (its object). A check stage attaches itself here.</summary>
    public static event Action<GameObject> SaveReady;
    /// <summary>Test runs only: the saved vehicles keep their places but start whole, for the older car checks written for a whole car
    /// in every process (before ITEM-006 kept damage across a continue).</summary>
    public static bool WholeCar => Asked && Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarWholeCar") >= 0;
    public static void RaiseSaveReady(GameObject owner) { if (Asked) SaveReady?.Invoke(owner); }

    /// <summary>Offered by the population (KesarPeople) while checks run: put a citizen at a place, heading and mode; let one go.</summary>
    public static Func<Vector3, float, string, KesarCitizen> PlacePerson;
    public static Action<KesarCitizen> ReleasePerson;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SaveReady = null; PlacePerson = null; ReleasePerson = null; }
}

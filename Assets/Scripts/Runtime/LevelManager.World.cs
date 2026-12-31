using System.Collections;
using UnityEngine;

/// <summary>
/// The open world's population: LevelManager run with no clock, no roster count and no ending
/// (Docs/PHASE1_DESIGN.md section 2, the PopulationDirector role).
///
/// It keeps a number of enemies around the player instead of working through a fixed list, with every rule the
/// level loop already proved kept as it is: the golden-angle spawn ring out of the player's view, the complete
/// NavMesh path to the player before anything is placed, and the leash that discards lost or walled-in bodies
/// (with no score). What changes:
///
///   - <b>How many:</b> a share of the district's level's <c>maxAliveAtOnce</c>, plus one per wanted star.
///   - <b>Who:</b> the district's level ladder is its difficulty. The rung is how many enemies have been killed in
///     this district (<see cref="KillsPerRung"/> each), so a district pushes back harder the longer you fight in
///     it. Jobs, towers and district control replace this in later phases.
///   - <b>Rests:</b> once a group has been put down, the district goes quiet for a while, so the world is not one
///     endless fight.
///   - <b>Death</b> goes to <see cref="WorldDirector"/>, which respawns the player; nothing is scored.
///   - Only the network authority spawns (<see cref="NetSession.IsAuthority"/>): a guest's machine never does.
/// </summary>
public partial class LevelManager
{
    [Header("Open World")]
    [Tooltip("Kills in a district per step up its level ladder: how fast a district hardens the longer you fight there.")]
    public int worldKillsPerRung = 25;

    [Tooltip("Share of the level's Max Alive At Once kept around the player in the open world, before the wanted level adds to it.")]
    [Range(0.2f, 1f)] public float worldPopulationShare = 0.6f;

    [Tooltip("Seconds of quiet after a group has been put down, at the least and the most.")]
    public Vector2 worldRestSeconds = new Vector2(15f, 45f);

    [Tooltip("Seconds of quiet after a respawn, so the player is not killed again on waking.")]
    public float worldRespawnQuiet = 10f;

    int KillsPerRung => Mathf.Max(1, worldKillsPerRung);

    /// <summary>True when this manager is running the open world rather than a level.</summary>
    public bool IsWorld => _world;

    bool _world;
    int _worldLevel = -1;
    float _worldRestUntil;
    int _worldSinceRest;

    /// <summary>Called from Start before the level is resolved: switches to the world when the session says so.</summary>
    void BeginWorldIfActive()
    {
        _world = WorldSession.Active;
        if (!_world) return;

        if (GetComponent<WorldDirector>() == null) gameObject.AddComponent<WorldDirector>();
        _worldLevel = WorldRung();
    }

    /// <summary>The district's rung on its ladder, from the kills made there.</summary>
    int WorldRung()
    {
        int count = levels != null ? levels.Count : 0;
        int kills = WorldSave.DistrictFor(WorldSession.District).kills;
        return count > 0 ? Mathf.Clamp(kills / KillsPerRung, 0, count - 1) : 0;
    }

    /// <summary>How many enemies the district keeps around the player right now.</summary>
    public int WorldTarget
    {
        get
        {
            int most = Mathf.Max(1, Level != null ? Level.maxAliveAtOnce : 4);
            int baseCount = Mathf.Clamp(Mathf.CeilToInt(most * worldPopulationShare), 2, most);
            return baseCount + WantedLevel.Stars;
        }
    }

    /// <summary>Enemies alive and tracked right now. For the world flow check.</summary>
    public int AliveCount => _alive.Count;

    /// <summary>True while the district is resting between groups.</summary>
    public bool WorldResting => _world && Time.time < _worldRestUntil;

    IEnumerator RunWorld()
    {
        Killed = 0;
        CivilianCasualties.Reset();
        _killedWeight = 0f;
        BossKilled = false;
        ProgressChanged?.Invoke(this);

        if (Objective != null) Objective.End();
        Destroy(Objective);
        Objective = null;

        IsBriefing = false;
        BriefingRemaining = 0f;
        TimeLimit = 0f;
        TimeRemaining = 0f;
        IsRunning = true;
        _startedAt = Time.time;
        _worldSinceRest = 0;
        _worldRestUntil = Time.time + 3f;   // a moment to look round before the first arrives

        LevelStarted?.Invoke(this);

        int failures = 0;
        while (!IsFinished)
        {
            var director = WorldDirector.Instance;
            if (!NetSession.IsAuthority || (director != null && director.Respawning) || Level == null)
            {
                yield return null;
                continue;
            }

            // A harder rung once enough have died here. Only who is picked changes; nobody alive is touched.
            int rung = WorldRung();
            if (rung != _worldLevel)
            {
                _worldLevel = rung;
                ResolveLevel();
                TimeLimit = 0f;
                TimeRemaining = 0f;
            }

            if (Time.time < _worldRestUntil)
            {
                yield return null;
                continue;
            }

            int target = WorldTarget;

            // A group has been put down: rest, then the next comes from another side.
            if (_alive.Count == 0 && _worldSinceRest >= Mathf.Max(target, 3))
            {
                _worldSinceRest = 0;
                _worldRestUntil = Time.time + Random.Range(worldRestSeconds.x, Mathf.Max(worldRestSeconds.x, worldRestSeconds.y));
                _waveBearing = Random.value * Mathf.PI * 2f;
                continue;
            }

            if (_alive.Count >= target)
            {
                yield return null;
                continue;
            }

            if (SpawnOne())
            {
                failures = 0;
                _worldSinceRest++;
                yield return new WaitForSeconds(Mathf.Max(0.5f, Level.spawnInterval));
                continue;
            }

            // No room on the navmesh around the player right now (a roof, a corner, a car on a bridge). Not an
            // error in a world: try again in a while rather than give up as a level does.
            if (++failures >= 40)
            {
                failures = 0;
                yield return new WaitForSeconds(5f);
                continue;
            }
            yield return new WaitForSeconds(0.1f);
        }
    }

    /// <summary>
    /// The player woke at the way in: everyone out there goes (no score, nothing lost or replaced) and the
    /// district stays quiet for <see cref="worldRespawnQuiet"/> seconds.
    /// </summary>
    public void ClearForRespawn()
    {
        if (!_world) return;
        DiscardAll(countAsLost: false);
        _worldSinceRest = 0;
        _worldRestUntil = Time.time + Mathf.Max(0f, worldRespawnQuiet);
    }
}

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Lane E1's headless check (2026-12-24): object definitions, instance ids, the one-location table, the hand (grab, carry, drop,
    /// place, throw, put back), the refusals (through a wall, a closed door with a collider, a closed glass door without one, a locked
    /// door, someone else's storage, the wrong category, too heavy, out of reach, not the host), the impact events, a snapshot round
    /// trip, the duplicate repair at load, an origin shift and a tile unload. It builds its own empty scene of primitives, steps the
    /// physics itself (<see cref="Physics.Simulate"/> in script mode, restored after), never opens the Kesar scene and never reads or
    /// writes a save. Report Build/Kesar/kesar-objects.txt; exit code = failures. Run: <c>FPSKitBatch.VerifyKesarObjects</c>.
    /// The PASS conditions were written before any run and are not to be relaxed after one.
    /// </summary>
    public static class FPSKitKesarObjects
    {
        const float Dt = 0.02f;
        static readonly List<string> _lines = new List<string>();
        static int _failed, _passed;
        static float _now;
        static KesarObjectRegistry R;
        static KesarGrab H;
        static readonly List<KesarObjectBody> _bodies = new List<KesarObjectBody>();
        static readonly List<KesarImpact> _events = new List<KesarImpact>();

        static void Say(string s) { _lines.Add(s); Debug.Log("[KesarObjects] " + s); }
        static void Check(string id, string what, bool ok, string detail)
        {
            if (ok) _passed++; else _failed++;
            string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})";
            _lines.Add(s);
            if (ok) Debug.Log("[KesarObjects] " + s); else Debug.LogError("[KesarObjects] " + s);
        }

        static string Saves()
        {
            string dir = Application.persistentDataPath;
            var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly) : new string[0];
            return string.Join("|", files.OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks));
        }

        public static int Verify()
        {
            _lines.Clear(); _failed = _passed = 0; _bodies.Clear(); _events.Clear(); _now = 0f;
            string saves = Saves();
            var mode = Physics.simulationMode; var oldClock = KesarObjectImpacts.Clock; var oldCurrent = KesarObjectRegistry.Current; var oldOrigin = KesarObjectSpace.TestOrigin;
            Action<KesarImpact> listen = e => _events.Add(e);
            Say($"Kesar objects check, {DateTime.Now:yyyy-MM-dd HH:mm}, Unity {Application.unityVersion}");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Physics.simulationMode = SimulationMode.Script;
                KesarObjectImpacts.Clock = () => _now; KesarObjectImpacts.ResetCount(); KesarObjectImpacts.Raised += listen;
                KesarObjectSpace.TestOrigin = Vector3.zero;
                Run();
            }
            catch (Exception e) { Check("KO-RUN", "ran to the end", false, e.ToString()); }
            finally
            {
                KesarObjectImpacts.Raised -= listen; KesarObjectImpacts.Unhook(); KesarObjectImpacts.Clock = oldClock;
                Physics.simulationMode = mode; KesarObjectRegistry.Current = oldCurrent; KesarObjectSpace.TestOrigin = oldOrigin;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Check("KO-99", "Nothing saved: the game's saves and settings untouched", Saves() == saves, "persistentDataPath listing compared");
            Say($"{_passed} passed, {_failed} failed");
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "Kesar");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "kesar-objects.txt"), _lines);
            return _failed;
        }

        // ------------------------------------------------------------------ the scene

        static GameObject Box(string name, Vector3 centre, Vector3 size, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        static KesarObjectBody Spawn(string defId, Vector3 at) => Spawn(defId, KesarObjectLocation.Ground(at, Quaternion.identity), at);
        static KesarObjectBody Spawn(string defId, KesarObjectLocation loc, Vector3 at)
        {
            string res = R.Create("test:create:" + Guid.NewGuid().ToString("N"), defId, loc);
            if (!res.StartsWith("ok:")) throw new Exception($"create {defId} at {loc}: {res}");
            var b = KesarObjectBody.Spawn(res.Substring(3), KesarObjectCatalog.Def(defId), at, Quaternion.identity);
            _bodies.Add(b);
            Physics.SyncTransforms();
            return b;
        }

        static void Look(Vector3 at) { H.eye.LookAt(at); Physics.SyncTransforms(); }
        static void Stand(Vector3 feet) { H.transform.position = feet; Physics.SyncTransforms(); }

        static void Sim(float seconds)
        {
            int n = Mathf.CeilToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                H.Step(Dt);
                Physics.Simulate(Dt);
                _now += Dt;
                foreach (var b in _bodies) if (b) b.StepRest(Dt, _now, R);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Steps until the body rests (or the time runs out). True when it rested.</summary>
        static bool SimUntilRest(KesarObjectBody b, float most)
        {
            for (float t = 0f; t < most; t += Dt) { Sim(Dt); if (b.Resting) return true; }
            return false;
        }

        static KesarObjectLocation At(KesarObjectBody b) => R.Get(b.instanceId).at;
        static bool Ok(string r) => r != null && r.StartsWith("ok");

        sealed class Fridge { public KesarContainer c; public InspectionDoor door; public Collider doorCol; }

        /// <summary>A fridge of five solid walls and a door leaf in front (toward -z), its inside a trigger box.</summary>
        static Fridge MakeFridge(string placement, Vector3 centre, string owner, string household)
        {
            var root = new GameObject("FRIDGE_" + placement); root.transform.position = centre;
            Vector3 s = new Vector3(0.6f, 1.0f, 0.5f); float w = 0.03f;
            Box("back", centre + new Vector3(0, 0, s.z / 2 + w / 2), new Vector3(s.x + 2 * w, s.y + 2 * w, w), root.transform);
            Box("left", centre + new Vector3(-s.x / 2 - w / 2, 0, 0), new Vector3(w, s.y, s.z), root.transform);
            Box("right", centre + new Vector3(s.x / 2 + w / 2, 0, 0), new Vector3(w, s.y, s.z), root.transform);
            Box("top", centre + new Vector3(0, s.y / 2 + w / 2, 0), new Vector3(s.x + 2 * w, w, s.z), root.transform);
            Box("bottom", centre + new Vector3(0, -s.y / 2 - w / 2, 0), new Vector3(s.x + 2 * w, w, s.z), root.transform);
            var inside = new GameObject("inside"); inside.transform.SetParent(root.transform, false);
            var bc = inside.AddComponent<BoxCollider>(); bc.size = s; bc.isTrigger = true;
            var c = inside.AddComponent<KesarContainer>();
            c.placementId = placement; c.partId = "kitchen_fridge"; c.kind = "fridge"; c.displayName = "fridge"; c.owner = owner; c.household = household;
            var leaf = Box("HINGE_cab_fridge", centre + new Vector3(0, 0, -s.z / 2 - w / 2), new Vector3(s.x + 2 * w, s.y + 2 * w, w), root.transform);
            var door = leaf.AddComponent<InspectionDoor>();
            door.kind = InspectionDoor.Kind.Hinge;
            door.closedPosition = leaf.transform.position; door.closedRotation = Quaternion.identity;
            door.openPosition = centre + new Vector3(-s.x / 2 - 0.05f, 0, -s.z / 2 - s.x / 2); door.openRotation = Quaternion.Euler(0, 90, 0);
            c.openWith = new[] { door };
            door.CloseNow();
            Physics.SyncTransforms();
            c.Sync(R);
            return new Fridge { c = c, door = door, doorCol = leaf.GetComponent<Collider>() };
        }

        // ------------------------------------------------------------------ the cases

        static void Run()
        {
            KesarObjectCatalog.Use(null); var file = KesarObjectCatalog.File;   // reload from Resources/KesarObjects.json
            var problems = KesarObjectCatalog.Problems();
            Check("KO-00", "Definitions load and every one has a known category (ITEM-001)", file.objects.Length > 0 && problems.Count == 0, $"{file.objects.Length} definitions, {file.categories.Length} categories; {string.Join("; ", problems)}");

            R = new KesarObjectRegistry("TEST"); KesarObjectRegistry.Current = R;
            Box("floor", new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40));
            Box("table", new Vector3(0, 0.4f, 1.2f), new Vector3(1.0f, 0.8f, 0.6f));
            var player = new GameObject("Player"); var eye = new GameObject("Eye"); eye.transform.SetParent(player.transform, false); eye.transform.localPosition = new Vector3(0, 1.6f, 0);
            H = player.AddComponent<KesarGrab>(); H.eye = eye.transform; H.Registry = R; H.characterId = "player";
            Stand(Vector3.zero);

            // ids
            var bottle = Spawn("obj.water-bottle-1l", new Vector3(0, 0.8f + 0.15f + 0.002f, 1.1f));
            var biscuit = Spawn("obj.biscuit-pack", new Vector3(0.3f, 0.8f + 0.025f + 0.002f, 1.2f));
            string bad = R.Create("test:bad", "obj.does-not-exist", KesarObjectLocation.Ground(Vector3.zero, Quaternion.identity));
            Check("KO-01", "Instances get permanent ids I-<world>-<n>, one each; an unknown definition is refused", bottle.instanceId == "I-TEST-000001" && biscuit.instanceId == "I-TEST-000002" && bad.StartsWith("refused:"), $"{bottle.instanceId}, {biscuit.instanceId}; unknown: {bad}");

            // grab
            Look(bottle.Body.worldCenterOfMass);
            string g = H.Grab();
            Check("KO-02", "G grabs the aimed object: it is in the hand and nowhere else", Ok(g) && H.HeldBody == bottle && At(bottle).place == KesarPlace.Hand && R.Problems().Count == 0, $"{g}; at {At(bottle)}");

            // carry
            Look(eye.transform.position + new Vector3(0.3f, -0.2f, 1f));
            Sim(1.0f);
            var hold = eye.transform.position + eye.transform.forward * KesarObjectCatalog.Hand.hold_distance_m - eye.transform.up * KesarObjectCatalog.Hand.hold_drop_m;
            float miss = Vector3.Distance(bottle.Body.worldCenterOfMass, hold);
            Check("KO-03", "Carried: the held object follows the hand point", miss < 0.15f && At(bottle).place == KesarPlace.Hand, $"{miss:0.000} m from the hand point");

            // place
            var spot = new Vector3(-0.25f, 0.8f, 1.3f);
            Look(spot);
            string p = H.Grab();
            var pl = At(bottle);
            Check("KO-04", "G with something held places it on the aimed flat surface (true coordinates recorded)", Ok(p) && H.HeldBody == null && pl.place == KesarPlace.Ground && Math.Abs(pl.x - spot.x) < 0.05 && Math.Abs(pl.z - spot.z) < 0.05 && Math.Abs(pl.y - (0.8 + 0.152)) < 0.02 && bottle.Resting, $"{p}; at {pl}");

            // put back to the ground spot
            Look(bottle.Body.worldCenterOfMass); string g2 = H.Grab();
            Look(eye.transform.position + Vector3.forward); Sim(0.5f);
            string pb = H.PutBack(); var back = At(bottle);
            Check("KO-05", "R puts it back exactly where it was taken from", Ok(g2) && Ok(pb) && back.place == KesarPlace.Ground && Math.Abs(back.x - pl.x) < 0.01 && Math.Abs(back.z - pl.z) < 0.01 && Math.Abs(back.y - pl.y) < 0.01, $"{g2}; {pb}; at {back}");

            // put back refused when its place is taken
            Look(bottle.Body.worldCenterOfMass); H.Grab();
            var squatter = Spawn("obj.spanner", new Vector3((float)pl.x, 0.8f + 0.01f + 0.002f, (float)pl.z));
            Look(eye.transform.position + Vector3.forward); Sim(0.3f);
            string pbTaken = H.PutBack();
            Check("KO-06", "R is refused when its old place is taken; it stays in the hand", !Ok(pbTaken) && At(bottle).place == KesarPlace.Hand, $"{pbTaken}: {H.LastReason}");

            // drop
            Look(eye.transform.position + new Vector3(0, 0.2f, 1f));   // nothing in reach along the aim
            string d = H.Drop();
            bool rested = SimUntilRest(bottle, 4f);
            var dl = At(bottle); var pos = bottle.transform.position;
            Check("KO-07", "Drop: it falls, rests, and the record holds its rest pose and region", Ok(d) && rested && dl.place == KesarPlace.Ground && dl.holder == WorldGrid.RegionName(dl.x, dl.z) && Math.Abs(dl.y - pos.y) < 0.01 && Math.Abs(dl.x - pos.x) < 0.01, $"{d}; rested {rested}; at {dl}; body {pos}");

            // throw at a wall
            Box("wall_far", new Vector3(0, 1.5f, 5f), new Vector3(4, 3, 0.2f));
            Stand(new Vector3((float)dl.x, 0, (float)dl.z - 0.8f)); Look(bottle.Body.worldCenterOfMass); string g3 = H.Grab();
            Look(eye.transform.position + Vector3.forward); Sim(0.3f);
            int before = _events.Count;
            string th = H.Throw();
            Sim(1.5f);
            var hits = _events.Skip(before).ToList();
            var first = hits.FirstOrDefault();
            Check("KO-08", "F throws along the view; the hit raises one impact event naming the object, Thrown, the thrower and what it struck", Ok(g3) && Ok(th) && hits.Count > 0 && first.instanceId == bottle.instanceId && first.kind == KesarImpactKind.Thrown && first.thrower == "player" && first.struck == KesarStruck.World && first.impulse >= KesarObjectCatalog.Impact.min_impulse_ns, $"{th}; {hits.Count} events; first {first}");
            bool rested2 = SimUntilRest(bottle, 6f);
            Check("KO-09", "A thrown object comes to rest on the ground and stops counting as thrown", rested2 && At(bottle).place == KesarPlace.Ground && !bottle.Thrown, $"at {At(bottle)}");

            // throw at a person
            var person = new GameObject("Citizen"); person.transform.position = new Vector3(2.5f, 0, 2f);
            var cc = person.AddComponent<CharacterController>(); cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.8f; cc.radius = 0.3f;
            Physics.SyncTransforms();
            var tiffin = Spawn("obj.steel-tiffin", new Vector3(2.5f, 0.12f + 0.002f, 0.6f));
            Stand(new Vector3(2.5f, 0, 0)); Look(tiffin.Body.worldCenterOfMass); string g4 = H.Grab();
            Look(person.transform.position + Vector3.up * 1.2f); Sim(0.4f);
            before = _events.Count; string th2 = H.Throw(); Sim(1.0f);
            var onPerson = _events.Skip(before).Where(e => e.instanceId == tiffin.instanceId && e.struck == KesarStruck.Person).ToList();
            var ep = onPerson.FirstOrDefault();
            bool labelRight = onPerson.Count == 0 || ep.mayHarm == (ep.impulse >= KesarObjectCatalog.Impact.harm_impulse_ns);
            Check("KO-10", "A thrown object hitting a person raises a Person event with the thrower, and the may-harm label follows the data threshold (NPC-009 open)", Ok(g4) && Ok(th2) && onPerson.Count >= 1 && ep.kind == KesarImpactKind.Thrown && ep.thrower == "player" && labelRight, $"{onPerson.Count} on the person; {ep}");
            SimUntilRest(tiffin, 6f);

            // weak contact and the repeat window
            int quiet = _events.Count;
            bool weak = KesarObjectImpacts.Report(biscuit, null, biscuit.transform.position, Vector3.up, KesarObjectCatalog.Impact.min_impulse_ns * 0.5f);
            _now += 1f;
            bool one = KesarObjectImpacts.Report(biscuit, null, biscuit.transform.position, Vector3.up, 5f);
            bool two = KesarObjectImpacts.Report(biscuit, null, biscuit.transform.position, Vector3.up, 5f);
            Check("KO-11", "A contact under the weakest impulse raises nothing; one event per body per repeat time; a knock with no thrower is Knocked", !weak && one && !two && _events.Count == quiet + 1 && _events.Last().kind == KesarImpactKind.Knocked && _events.Last().thrower == "", $"weak {weak}, first {one}, repeat {two}");

            // through a wall
            Stand(new Vector3(-4f, 0, 0));
            Box("wall_between", new Vector3(-4f, 1.2f, 0.9f), new Vector3(2f, 2.4f, 0.1f));
            var behind = Spawn("obj.biscuit-pack", new Vector3(-4f, 1.0f, 1.4f));
            behind.Body.useGravity = false;
            Look(behind.Body.worldCenterOfMass);
            string gw = H.Grab(); string whyW = H.WhyNotGrab(behind);
            Check("KO-12", "Never through a wall: nothing is aimed, a direct ask says blocked, and the object has not moved", !Ok(gw) && H.Aimed() == null && whyW == "blocked" && At(behind).place == KesarPlace.Ground && H.HeldBody == null, $"{gw}; direct: {whyW}");

            // fridge
            Stand(new Vector3(6f, 0, 0));
            var fr = MakeFridge("TESTHOUSE", new Vector3(6f, 0.55f, 1.0f), "player", "");
            string fid = fr.c.StorageId;
            var milk = Spawn("obj.milk-pouch-500ml", KesarObjectLocation.InStorage(fid, 0), fr.c.SlotPosition(0, 0.04f));
            Look(milk.Body.worldCenterOfMass);
            string gc = H.Grab(); string whyC = H.WhyNotGrab(milk);
            Check("KO-13", "A closed fridge door (solid) blocks the grab; the milk stays in slot 0", !Ok(gc) && H.Aimed() == null && whyC == "blocked" && At(milk).place == KesarPlace.Container && At(milk).slot == 0, $"{gc}; direct: {whyC}");

            fr.doorCol.enabled = false; Physics.SyncTransforms();   // a glass door with no collider
            string gg = H.Grab();
            Check("KO-14", "A closed glass door without a collider still refuses: the storage record says closed", !Ok(gg) && H.LastReason == "Open the fridge first." && At(milk).place == KesarPlace.Container, $"{gg}: {H.LastReason}");
            fr.doorCol.enabled = true;

            fr.door.locked = true; fr.door.CloseNow(); Physics.SyncTransforms(); fr.doorCol.enabled = false; Physics.SyncTransforms();
            string gl = H.Grab();
            Check("KO-15", "A locked door refuses and says so", !Ok(gl) && H.LastReason == "The fridge is locked.", $"{gl}: {H.LastReason}");
            fr.door.locked = false; fr.doorCol.enabled = true;

            fr.door.OpenNow(); Physics.SyncTransforms(); Look(milk.Body.worldCenterOfMass);
            string go = H.Grab(); var fromRec = R.Get(milk.instanceId).from;
            Check("KO-16", "Opened, the milk can be taken: in the hand, its origin remembered as fridge slot 0", Ok(go) && At(milk).place == KesarPlace.Hand && fromRec.place == KesarPlace.Container && fromRec.holder == fid && fromRec.slot == 0, $"{go}; from {fromRec}");

            Look(eye.transform.position + Vector3.forward * 0.5f + Vector3.up * 0.3f); Sim(0.3f);
            fr.door.CloseNow(); Physics.SyncTransforms();
            string pbc = H.PutBack();
            Check("KO-17", "R into a closed fridge is refused; still held", !Ok(pbc) && At(milk).place == KesarPlace.Hand, $"{pbc}: {H.LastReason}");
            fr.door.OpenNow(); Physics.SyncTransforms();
            string pbo = H.PutBack();
            Check("KO-18", "R into the opened fridge returns it to slot 0", Ok(pbo) && At(milk).place == KesarPlace.Container && At(milk).holder == fid && At(milk).slot == 0 && R.Problems().Count == 0, $"{pbo}; at {At(milk)}");

            // place into the fridge, category, closed
            Look(biscuit.Body.worldCenterOfMass); Stand(new Vector3(0.3f, 0, 0.3f)); Look(biscuit.Body.worldCenterOfMass);
            string gb = H.Grab();
            Stand(new Vector3(6f, 0, 0)); Look(eye.transform.position + Vector3.forward); Sim(0.3f);
            var floorIn = fr.c.SlotPosition(1, 0f) + new Vector3(0.1f, 0, 0);
            fr.door.CloseNow(); Physics.SyncTransforms(); Look(floorIn);
            string pClosed = H.Grab();
            Check("KO-19", "Placing into a closed fridge is refused with the reason; still held", Ok(gb) && !Ok(pClosed) && At(biscuit).place == KesarPlace.Hand && H.LastReason == "Open the fridge first.", $"{gb}; {pClosed}: {H.LastReason}");
            fr.door.OpenNow(); Physics.SyncTransforms(); Look(floorIn);
            string pIn = H.Grab(); var inLoc = At(biscuit);
            Check("KO-20", "Placed into the opened fridge: it takes the first free slot", Ok(pIn) && inLoc.place == KesarPlace.Container && inLoc.holder == fid && inLoc.slot == 1 && R.Problems().Count == 0, $"{pIn}; at {inLoc}");

            var spanner = squatter;
            Stand(new Vector3((float)pl.x, 0, (float)pl.z - 0.7f)); Look(spanner.Body.worldCenterOfMass);
            string gs = H.Grab();
            Stand(new Vector3(6f, 0, 0)); Look(eye.transform.position + Vector3.forward); Sim(0.3f); Look(floorIn);
            string pCat = H.Grab();
            Check("KO-21", "The fridge refuses a category it does not take (ITEM-001: by category)", Ok(gs) && !Ok(pCat) && H.LastReason.Contains("not for hardware") && At(spanner).place == KesarPlace.Hand, $"{gs}; {pCat}: {H.LastReason}");
            Look(eye.transform.position + new Vector3(-1f, 0.4f, 0.2f)); H.Drop(); SimUntilRest(spanner, 4f);

            // someone else's storage
            Stand(new Vector3(9f, 0, 0));
            var fr2 = MakeFridge("NEIGHBOUR", new Vector3(9f, 0.55f, 1.0f), "npc.neighbour", "HH-2");
            fr2.door.OpenNow(); Physics.SyncTransforms();
            var juice = Spawn("obj.water-bottle-1l", KesarObjectLocation.InStorage(fr2.c.StorageId, 0), fr2.c.SlotPosition(0, 0.3f));
            Look(juice.Body.worldCenterOfMass);
            string gn = H.Grab(); string whyN = H.LastReason;
            R.IsMember = (h, c) => h == "HH-2" && c == "player";
            string whyM = H.WhyNotGrab(juice);
            R.IsMember = (h, c) => false;
            Check("KO-22", "Someone else's storage refuses (theft has no rule yet); a household member may use it", !Ok(gn) && whyN == "The fridge isn't yours." && whyM == "" && At(juice).place == KesarPlace.Container, $"{gn}: {whyN}; as a member: '{whyM}'");

            // too heavy, out of reach
            var gas = Spawn("obj.gas-cylinder", new Vector3(9f, 0.3f + 0.002f, -1.0f));
            Look(gas.Body.worldCenterOfMass); string gh = H.Grab();
            var far = Spawn("obj.biscuit-pack", new Vector3(9f, 0.027f, -4.5f));
            Look(far.Body.worldCenterOfMass); string whyFar = H.WhyNotGrab(far);
            Check("KO-23", "Too heavy and out of reach are refused with their reasons", !Ok(gh) && H.LastReason.Contains("too heavy") && whyFar == "out of reach", $"{gh}: {H.LastReason}; far: {whyFar}");

            // not the host
            R.Authority = () => false;
            Look(juice.Body.worldCenterOfMass); string whyHost = H.WhyNotGrab(far);
            string mv = R.Move("test:client", far.instanceId, At(far), KesarObjectLocation.Hand("player"), "player");
            R.Authority = () => true;
            Check("KO-24", "Not the host: the hand waits and the table refuses the move (host authority)", whyHost == "waiting for the host" && mv == "refused:not the host" && At(far).place == KesarPlace.Ground, $"{whyHost}; {mv}");

            // the table's own rules
            var loc0 = At(far);
            string m1 = R.Move("test:same", far.instanceId, loc0, KesarObjectLocation.Inventory("player"), "player");
            long movesAfter = R.Get(far.instanceId).moves;
            string m2 = R.Move("test:same", far.instanceId, loc0, KesarObjectLocation.Inventory("player"), "player");
            Check("KO-25", "The same request id twice gives the first answer and changes nothing", Ok(m1) && m2 == m1 && R.Get(far.instanceId).moves == movesAfter, $"{m1} / {m2}, moves {movesAfter}");
            string stale = R.Move("test:stale", far.instanceId, loc0, KesarObjectLocation.Hand("player"), "player");
            Check("KO-26", "An intent naming where it no longer is is refused (someone took it)", stale == "refused:someone took it" && At(far).place == KesarPlace.Inventory, stale);
            R.Move("test:hand1", far.instanceId, At(far), KesarObjectLocation.Hand("guest"), "guest");
            string second = R.Move("test:hand2", gas.instanceId, At(gas), KesarObjectLocation.Hand("guest"), "guest");
            var spareCopy = Spawn("obj.spanner", new Vector3(12f, 0.012f, 0f));
            string twoHands = R.Move("test:hand3", spareCopy.instanceId, At(spareCopy), KesarObjectLocation.Hand("guest"), "guest");
            string slotTaken = R.Move("test:slot", spareCopy.instanceId, At(spareCopy), KesarObjectLocation.InStorage(fid, 0), "player");
            Check("KO-27", "One thing per hand, nothing too heavy into a hand, one thing per storage slot", twoHands == "refused:hands full" && second.StartsWith("refused:") && slotTaken.StartsWith("refused:") && R.Problems().Count == 0, $"{twoHands}; heavy: {second}; slot: {slotTaken}");
            string own = R.SetOwner("test:owner", spareCopy.instanceId, "player", "paid");
            Check("KO-28", "The ownership hook (for E2's payment) changes the owner only", Ok(own) && R.Get(spareCopy.instanceId).owner == "player" && At(spareCopy).place == KesarPlace.Ground, own);

            string ret = R.Retire("test:retire", spareCopy.instanceId, "used up");
            var fresh = Spawn("obj.spanner", new Vector3(12f, 0.012f, 1f));
            Check("KO-29", "A retired id is gone and never given again (WORLD-006)", Ok(ret) && R.Get(spareCopy.instanceId) == null && R.IsRetired(spareCopy.instanceId) && fresh.instanceId != spareCopy.instanceId, $"{ret}; retired {spareCopy.instanceId}, next {fresh.instanceId}");

            // the invariant, snapshot, duplicate repair
            var problemsNow = R.Problems();
            var places = R.All.Select(i => i.instanceId).ToList();
            Check("KO-30", "One location per instance across everything above: no instance nowhere, twice, or sharing a slot or a hand", problemsNow.Count == 0 && places.Count == places.Distinct().Count(), $"{R.Count} instances; {string.Join("; ", problemsNow)}");

            var snap = R.Capture(); string json = JsonUtility.ToJson(snap);
            var R2 = new KesarObjectRegistry("X"); var rep = R2.Restore(JsonUtility.FromJson<KesarObjectRegistry.Snapshot>(json));
            bool same = R2.Count == R.Count && R.All.All(i => R2.Get(i.instanceId) != null && R2.Get(i.instanceId).at.SameSpot(i.at) && Math.Abs(R2.Get(i.instanceId).at.x - i.at.x) < 1e-9) && R2.IsRetired(spareCopy.instanceId);
            string next2 = R2.Create("test:after-load", "obj.spanner", KesarObjectLocation.Ground(new Vector3(20, 0, 0), Quaternion.identity));
            Check("KO-31", "A snapshot round trip keeps every instance in the same place, the retired ids and the counter", same && rep.Count == 0 && R2.WorldId == "TEST" && Ok(next2) && R.Get(next2.Substring(3)) == null && !R2.IsRetired(next2.Substring(3)), $"{R2.Count} restored; next {next2}");

            var dup = JsonUtility.FromJson<KesarObjectRegistry.Snapshot>(json);
            var orig = dup.objects.First(o => o.instanceId == milk.instanceId);
            var older = JsonUtility.FromJson<KesarObjectRegistry.Instance>(JsonUtility.ToJson(orig));
            older.at = KesarObjectLocation.Ground(new Vector3(1, 0, 1), Quaternion.identity); older.moves = orig.moves - 1;
            dup.objects.Insert(0, older);
            var liveRetired = JsonUtility.FromJson<KesarObjectRegistry.Instance>(JsonUtility.ToJson(orig)); liveRetired.instanceId = spareCopy.instanceId; dup.objects.Add(liveRetired);
            var R3 = new KesarObjectRegistry("X"); var rep3 = R3.Restore(dup);
            Check("KO-32", "Loading a save that names an instance twice keeps the newer copy only (more moves) and reports it; a retired id never comes back", rep3.Count == 2 && R3.Get(milk.instanceId).at.place == KesarPlace.Container && R3.Get(spareCopy.instanceId) == null && R3.Problems().Count == 0, string.Join(" / ", rep3));

            // origin shift
            var tl = At(tiffin); Vector3 shift = new Vector3(1000f, 0f, -2000f);
            KesarObjectSpace.TestOrigin += shift;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) root.transform.position -= shift;   // as WorldStreamer.ShiftOrigin moves every root
            Physics.SyncTransforms();
            KesarObjectSpace.ToTrue(tiffin.transform.position, out double tx, out double ty, out double tz);
            var again = KesarObjectLocation.Ground(tiffin.transform.position, tiffin.transform.rotation);
            R.NoteRest(tiffin.instanceId, again);
            Check("KO-33", "An origin shift changes nothing recorded: true coordinates and region are the same before and after", Math.Abs(tx - tl.x) < 1e-3 && Math.Abs(tz - tl.z) < 1e-3 && Math.Abs(ty - tl.y) < 1e-3 && At(tiffin).holder == tl.holder && Math.Abs(At(tiffin).x - tl.x) < 1e-3, $"before {tl}, after {At(tiffin)}");

            // grab and throw still work after the shift (the hand reads Unity space, the record true space)
            Look(tiffin.Body.worldCenterOfMass);
            Stand(tiffin.transform.position - new Vector3(0, tiffin.transform.position.y, 0.8f)); Look(tiffin.Body.worldCenterOfMass);
            string gShift = H.Grab();
            Look(H.eye.position + Vector3.forward); Sim(0.3f);
            string dShift = H.Drop(); SimUntilRest(tiffin, 4f);
            var ds = At(tiffin); KesarObjectSpace.ToTrue(tiffin.transform.position, out double sx, out _, out double sz);
            Check("KO-34", "After the shift the hand still works and the recorded rest pose is in true coordinates", Ok(gShift) && Ok(dShift) && Math.Abs(ds.x - sx) < 0.01 && Math.Abs(ds.z - sz) < 0.01 && Math.Abs(ds.x - tl.x) < 2.0, $"{gShift}; {dShift}; at {ds}");

            // region crossing
            var rc = At(biscuit); long mvBefore = R.Get(tiffin.instanceId).moves;
            var otherRegion = KesarObjectLocation.Ground(At(tiffin).x + 5000, At(tiffin).y, At(tiffin).z, Quaternion.identity);
            R.NoteRest(tiffin.instanceId, otherRegion);
            Check("KO-35", "Rolling into another region is still one place: the region changes, the move is counted", At(tiffin).holder == otherRegion.holder && At(tiffin).holder != ds.holder && R.Get(tiffin.instanceId).moves == mvBefore + 1 && R.Problems().Count == 0, $"{ds.holder} -> {At(tiffin).holder}");

            // unload in flight
            var flier = Spawn("obj.biscuit-pack", H.eye.position + Vector3.forward * 0.6f);
            flier.Wake(); flier.Body.linearVelocity = new Vector3(0, 3, 2); Sim(0.1f);
            flier.PrepareForUnload(R);
            KesarObjectSpace.ToTrue(flier.transform.position, out double fx, out double fy, out double fz);
            Check("KO-36", "A tile unloading with an object in flight: it stops where it is and the record gets that pose", flier.Resting && Math.Abs(At(flier).y - fy) < 1e-3 && Math.Abs(At(flier).x - fx) < 1e-3, $"at {At(flier)}");

            // snag: carried behind a wall the hand moved away from
            Look(flier.Body.worldCenterOfMass); string gf = H.Grab();
            var here = H.transform.position;
            Box("wall_snag", here + new Vector3(0, 1.2f, -0.6f), new Vector3(3f, 2.4f, 0.1f));
            Stand(here + new Vector3(0, 0, -2.5f)); Look(H.eye.position + Vector3.back);
            H.Step(Dt);
            Check("KO-37", "A held object left behind a wall (farther than hold_break_m) is dropped, never pulled through", Ok(gf) && H.HeldBody == null && At(flier).place == KesarPlace.Ground, $"{gf}; at {At(flier)}");

            // ---- Ishaan's validation list, 2026-12-24 (KO-39..KO-44)
            // grabbing from four sides and from above
            var cube = Spawn("obj.biscuit-pack", new Vector3(8f, 0.05f, 8f)); SimUntilRest(cube, 3f);
            var sides = new[] { (new Vector3(0, 0, -0.9f), "south"), (new Vector3(0.9f, 0, 0), "east"), (new Vector3(0, 0, 0.9f), "north"), (new Vector3(-0.9f, 0, 0), "west"), (new Vector3(0.25f, 0, -0.25f), "above") };
            var sideFails = new List<string>();
            foreach (var (off, nm) in sides)
            {
                var c0 = cube.Body.worldCenterOfMass; Stand(new Vector3(c0.x, 0, c0.z) + off); Look(c0);
                string gSide = H.Grab(); bool held = Ok(gSide) && H.HeldBody == cube && At(cube).place == KesarPlace.Hand;
                string pSide = H.PutBack(); SimUntilRest(cube, 2f);
                if (!held || !Ok(pSide) || At(cube).place != KesarPlace.Ground) sideFails.Add($"{nm}: {gSide} / {pSide}");
            }
            Check("KO-39", "Grabbing works from the four sides and from above, and R returns it each time", sideFails.Count == 0, sideFails.Count == 0 ? "south, east, north, west, above" : string.Join("; ", sideFails));

            // throwing in four directions, from the ground and from a 2 m platform, short and long
            Box("platform", new Vector3(-10f, 1f, -10f), new Vector3(2f, 2f, 2f));
            var throwFails = new List<string>(); int throwsDone = 0;
            foreach (var feet in new[] { new Vector3(-10f, 0f, 0f), new Vector3(-10f, 2f, -10f) })
                foreach (var dir in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                    foreach (float pitch in new[] { 0f, 25f })
                    {
                        Stand(feet + dir * 1.4f); var t = Spawn("obj.biscuit-pack", H.eye.position + dir * 0.5f - Vector3.up * 0.3f); Physics.SyncTransforms();
                        Look(t.Body.worldCenterOfMass); string gt = H.Grab(); Look(H.eye.position + Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, dir)) * dir); Sim(0.2f);
                        var from = t.transform.position; string tw = H.Throw(); bool rest = SimUntilRest(t, 8f); throwsDone++;
                        var moved = t.transform.position - from; moved.y = 0f;
                        if (!Ok(gt) || !Ok(tw) || !rest || At(t).place != KesarPlace.Ground || Vector3.Dot(moved, dir) < 1f) throwFails.Add($"{dir} from {feet.y:0} m pitch {pitch}: {gt}/{tw}, rest {rest}, {Vector3.Dot(moved, dir):0.0} m along");
                    }
            Check("KO-40", "Throws in four directions, from the ground and from a 2 m platform, flat and raised, each fly the way thrown and come to rest on the ground", throwFails.Count == 0, $"{throwsDone - throwFails.Count}/{throwsDone}{(throwFails.Count > 0 ? "; " + string.Join("; ", throwFails.Take(4)) : "")}");

            // fast objects against thin walls
            Box("thin_wall", new Vector3(14f, 1.5f, 0f), new Vector3(0.05f, 3f, 4f));
            var tunnel = new List<string>();
            foreach (float speed in new[] { 15f, 30f, 60f })
            {
                var f = Spawn("obj.water-bottle-1l", new Vector3(11f, 1.2f, 0f)); f.Wake(); f.Body.linearVelocity = new Vector3(speed, 0f, 0f);
                Sim(1.0f); if (f.transform.position.x > 14f) tunnel.Add($"{speed} m/s ended at x {f.transform.position.x:0.00}");
            }
            Check("KO-41", "A fast object (15, 30 and 60 m/s) never passes through a 5 cm wall", tunnel.Count == 0, tunnel.Count == 0 ? "all stopped on the near side" : string.Join("; ", tunnel));

            // carrying between two buildings through their doorways
            Box("roomA_wall", new Vector3(20f, 1.5f, 2f), new Vector3(6f, 3f, 0.2f)); Box("roomA_wall2", new Vector3(20f, 1.5f, -2f), new Vector3(6f, 3f, 0.2f));
            Box("doorway_jamb_l", new Vector3(23f, 1.5f, 1.25f), new Vector3(0.2f, 3f, 1.5f)); Box("doorway_jamb_r", new Vector3(23f, 1.5f, -1.25f), new Vector3(0.2f, 3f, 1.5f));
            var carry = Spawn("obj.steel-tiffin", new Vector3(19f, 0.1f, 0f)); SimUntilRest(carry, 2f); Stand(new Vector3(18.3f, 0, 0)); Look(carry.Body.worldCenterOfMass);
            string gcar = H.Grab(); bool stillHeld = true;
            for (float x = 18.3f; x <= 28f; x += 0.1f) { Stand(new Vector3(x, 0, 0)); Look(H.eye.position + Vector3.right + Vector3.down * 0.3f); Sim(Dt); stillHeld &= H.HeldBody == carry; }
            Look(new Vector3(29f, 0f, 0f)); string pcar = H.Grab(); Sim(0.5f);
            Check("KO-42", "Carried from one building through its doorway into the open and placed there: held all the way, one place throughout", Ok(gcar) && stillHeld && Ok(pcar) && At(carry).place == KesarPlace.Ground && At(carry).x > 24.0 && R.Problems().Count == 0, $"{gcar}; held {stillHeld}; {pcar}; at {At(carry)}");

            // put back onto an occupied spot (KO-06 covers the refusal): it stays in the hand, and once the spot is free R works
            var pbA = Spawn("obj.biscuit-pack", new Vector3(30f, 0.05f, 5f)); SimUntilRest(pbA, 2f); Stand(new Vector3(30f, 0, 4.1f)); Look(pbA.Body.worldCenterOfMass); string gA = H.Grab();
            var squat = Spawn("obj.steel-tiffin", new Vector3(30f, 0.1f, 5f)); SimUntilRest(squat, 2f); string r1 = H.PutBack();
            squat.transform.position = new Vector3(33f, 0.1f, 5f); squat.Body.position = squat.transform.position; Physics.SyncTransforms(); string r2 = H.PutBack(); SimUntilRest(pbA, 2f);
            Check("KO-43", "R onto an occupied spot is refused and the object stays in the hand; with the spot free again, R returns it", Ok(gA) && !Ok(r1) && Ok(r2) && At(pbA).place == KesarPlace.Ground, $"{gA}; {r1}; {r2}");

            // nothing duplicated, vanished or trapped after everything above
            var solids = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => !c.isTrigger && !c.attachedRigidbody).ToList();
            var trapped = new List<string>(); int nowhere = 0;
            foreach (var b in _bodies.Where(b => b))
            {
                var rec = R.Get(b.instanceId); if (rec == null) { nowhere++; continue; }
                if (rec.at.place != KesarPlace.Ground) continue;
                foreach (var col in b.GetComponentsInChildren<Collider>()) foreach (var w in solids)
                        if (Physics.ComputePenetration(col, col.transform.position, col.transform.rotation, w, w.transform.position, w.transform.rotation, out _, out float depth) && depth > 0.02f) trapped.Add($"{b.instanceId} {depth:0.00} m into {w.name}");
            }
            Check("KO-44", "After every test above: no instance missing from the table, none in two places, none sunk more than 2 cm into a solid", nowhere == 0 && R.Problems().Count == 0 && trapped.Count == 0, $"missing {nowhere}; table problems {R.Problems().Count}; trapped {(trapped.Count == 0 ? "none" : string.Join("; ", trapped.Take(4)))}");

            Check("KO-38", "The table is sound at the end", R.Problems().Count == 0, string.Join("; ", R.Problems()));
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One placed building at one address (his brief 2026-12-11). Holds:
/// - <b>buildingInstanceId</b>: permanent. Moving, renaming, streaming or rebuilding the same house keeps it; a
///   duplicate gets a new one (the editor checks this whenever the object is validated: an id already held by another
///   live building whose recorded owner is that other object means this one is a copy).
/// - the address and the households living here (occupancy only: who owns an item and where it is kept are separate
///   records in the save, so moving a family never moves ownership of what is in the house);
/// - finish overrides by slot name. Every other slot inherits the type's default. <see cref="Apply"/> recomputes every
///   slot's material from the type and the overrides, so the renderers' materials are a derived cache, never the record.
/// </summary>
[ExecuteAlways]
public class BuildingInstance : MonoBehaviour
{
    [Serializable] public class Override { public string slot; public Material material; public string text = ""; }
    [Serializable] public class Member { public string memberId, name; public bool player; }
    [Serializable] public class Household { public string householdId, name; public List<Member> members = new List<Member>(); }

    [Tooltip("Permanent id of this placed building. Never edit by hand.")]
    public string buildingInstanceId = "";
    public BuildingType type;
    [Tooltip("Postal address shown in game.")]
    public string address = "";
    public List<Override> overrides = new List<Override>();
    public List<Household> households = new List<Household>();
    [Tooltip("Set once on the shared prefab: the world-to-local matrix of the pose its world-space data (reach boxes) was authored in.")]
    public Matrix4x4 authoredWorldToLocal = Matrix4x4.identity;
    [Tooltip("A shop-house: its shop's id within the type (the bill is <buildingInstanceId>/<this>) and its sales floor, authored.")]
    public string shopLocalId = "";
    public Bounds shopFloor;

    /// <summary>A point stored in world space as authored in the type, moved to where this copy stands.</summary>
    public Vector3 FromAuthored(Vector3 p) => transform.localToWorldMatrix.MultiplyPoint3x4(authoredWorldToLocal.MultiplyPoint3x4(p));
    public Vector3 FromAuthoredDir(Vector3 d) => transform.localToWorldMatrix.MultiplyVector(authoredWorldToLocal.MultiplyVector(d));

    public Material OverrideFor(string slot) => overrides.Find(o => o.slot == slot)?.material;
    public bool Overrides(string slot) => overrides.Exists(o => o.slot == slot && (o.material || !string.IsNullOrEmpty(o.text)));

    /// <summary>A sign slot's text here: this address's own, else the shared finish's, else the type's default.</summary>
    public string ResolveText(string slot)
    {
        var o = overrides.Find(x => x.slot == slot);
        if (o != null && !string.IsNullOrEmpty(o.text)) return o.text;
        var s = type ? type.SlotNamed(slot) : null;
        if (s == null) return "";
        return s.shared ? s.shared.text : s.defaultText;
    }

    /// <summary>This address's own sign: a material and/or text for one slot.</summary>
    public void SetOverride(string slot, Material m, string text)
    {
        overrides.RemoveAll(x => x.slot == slot);
        if (m || !string.IsNullOrEmpty(text)) overrides.Add(new Override { slot = slot, material = m, text = text ?? "" });
        Record(this); Apply();
    }

    /// <summary>The material a slot shows here: this address's override, else the type's default.</summary>
    public Material Resolve(string slot)
    {
        var o = OverrideFor(slot);
        if (o) return o;
        var s = type ? type.SlotNamed(slot) : null;
        if (s == null) return null;
        return s.shared && s.shared.material ? s.shared.material : s.defaultMaterial;
    }

    public void SetOverride(string slot, Material m)
    {
        overrides.RemoveAll(o => o.slot == slot);
        if (m) overrides.Add(new Override { slot = slot, material = m });
        Record(this); Apply();
    }

    /// <summary>Restore inherited finish: drop this address's override for the slot.</summary>
    public void RestoreInherited(string slot) { overrides.RemoveAll(o => o.slot == slot); Record(this); Apply(); }

    /// <summary>Marks an edit on a placed copy as that copy's own (a prefab-instance override). Without it, the next save
    /// of the shared prefab merges the copy back to the prefab's values and the address loses its edit.</summary>
    static void Record(UnityEngine.Object o)
    {
#if UNITY_EDITOR
        if (Application.isPlaying || !o) return;
        UnityEditor.EditorUtility.SetDirty(o);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(o)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(o);
#endif
    }

    /// <summary>Recomputes every slot's material from the type's defaults and this address's overrides.</summary>
    public void Apply()
    {
        var map = GetComponentInChildren<BuildingFinishSlots>(true);
        if (!map) return;
        var byRenderer = new Dictionary<Renderer, Material[]>();
        foreach (var e in map.entries)
        {
            if (!e.renderer) continue;
            var m = Resolve(e.slot);
            if (!m) continue;
            if (!byRenderer.TryGetValue(e.renderer, out var mats)) byRenderer[e.renderer] = mats = e.renderer.sharedMaterials;
            if (e.materialIndex < mats.Length) mats[e.materialIndex] = m;
        }
        if (type)                                                     // sign text: a TextMesh named <slot>_Text
            foreach (var tm in GetComponentsInChildren<TextMesh>(true))
                foreach (var sl in type.slots)
                    if (tm.name == sl.name + "_Text") { string t = ResolveText(sl.name); if (tm.text != t) { tm.text = t; Record(tm); } }
        foreach (var kv in byRenderer)
        {
            bool same = true; var cur = kv.Key.sharedMaterials;
            for (int i = 0; i < cur.Length; i++) if (cur[i] != kv.Value[i]) { same = false; break; }
            if (!same) { kv.Key.sharedMaterials = kv.Value; Record(kv.Key); }
        }
    }

    public BuildingContainer Container(string localId)
    {
        foreach (var c in GetComponentsInChildren<BuildingContainer>(true)) if (c.localContainerId == localId) return c;
        return null;
    }

    void OnEnable() { EnsureId(); Apply(); }

#if UNITY_EDITOR
    void OnValidate() { EnsureId(); UnityEditor.EditorApplication.delayCall += () => { if (this) Apply(); }; }
#endif

    /// <summary>Gives a building with no id its id. Never re-issues one: a refresh of the shared prefab, a move, a rename,
    /// a reload, streaming or a rebuild all keep it. Only <see cref="ReissueIfDuplicate"/> (called when the editor reports a
    /// newly created object: duplicate, paste, placement) gives a copy its own.</summary>
    public void EnsureId()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return;   // the shared prefab holds no id
        var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject);
        if (stage != null || UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return;   // nor while it is being edited
        if (string.IsNullOrEmpty(buildingInstanceId)) { buildingInstanceId = NewId(); Dirty(); }
#endif
    }

    /// <summary>For a newly created building only: if another live building already holds this id, this one is the copy.</summary>
    public bool ReissueIfDuplicate()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return false;
        EnsureId();
        foreach (var other in FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (other != this && other.buildingInstanceId == buildingInstanceId && Live(other)) { buildingInstanceId = NewId(); Dirty(); return true; }
#endif
        return false;
    }

    /// <summary>A building that is really in a loaded scene: not one the editor keeps hidden for undo after a delete or a
    /// rebuild (that one would otherwise look like a second holder of the rebuilt house's id).</summary>
    static bool Live(BuildingInstance b) =>
        b && b.gameObject.scene.IsValid() && b.gameObject.scene.isLoaded && (b.gameObject.hideFlags & (HideFlags.HideInHierarchy | HideFlags.DontSave)) == 0;

    public static string NewId() => "bld." + Guid.NewGuid().ToString("N").Substring(0, 12);

#if UNITY_EDITOR
    void Dirty() { Record(this); }
#endif
}

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Which sub-mesh of which renderer belongs to which finish slot (recorded once on the shared prefab).</summary>
public class BuildingFinishSlots : MonoBehaviour
{
    [Serializable] public class Entry { public Renderer renderer; public int materialIndex; public string slot; }
    public List<Entry> entries = new List<Entry>();
}


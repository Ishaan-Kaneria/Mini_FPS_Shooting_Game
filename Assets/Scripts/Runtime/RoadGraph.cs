using System;

/// <summary>
/// The street network as reusable data (G3a): the vehicle lane and junction graph plus the pedestrian graph, written by
/// the generator (FPSKitWorldGenStreets) alongside the road geometry and kept consistent with it. Pure data with no
/// behaviour. Traffic, NPC navigation, transit, emergency and police systems read it later. G3a builds none of them.
///
/// Coordinates are true world metres (basin x/z, double) with the surface height y, so the data does not change
/// when the floating origin moves. Subtract <c>WorldStreamer</c>'s origin to place a point in the scene.
/// Ids are stable: road segments take the frozen M4 street id (RD-xxxxxx) plus an index along it; lanes, connectors and
/// crossings derive from their segment or the M4 crossing id; nodes from the frozen ids of what they join, or their
/// position on a frozen street.
/// </summary>
[Serializable]
public class RoadGraph
{
    /// <summary>Who may use a lane, link or connector (a bitmask). Transit, Emergency and Police are classes only in
    /// G3a: they mark which lanes those future systems may use; nothing reads them yet.</summary>
    [Flags]
    public enum Access
    {
        None = 0, Car = 1, Auto = 2, TwoWheeler = 4, Pedestrian = 8, Transit = 16, Emergency = 32, Police = 64,
    }

    public int version = 1;
    /// <summary>"left" or "right": the side of the road traffic keeps to (provisional; a rules request is open).</summary>
    public string drivingSide = "left";
    /// <summary>The M4 baseline the graph was generated from, and the hash of the generator inputs.</summary>
    public string baseline, inputHash;
    public Node[] nodes = Array.Empty<Node>();
    public Segment[] segments = Array.Empty<Segment>();
    public Lane[] lanes = Array.Empty<Lane>();
    public Connector[] connectors = Array.Empty<Connector>();
    public Crossing[] crossings = Array.Empty<Crossing>();
    public PedNode[] pedNodes = Array.Empty<PedNode>();
    public PedLink[] pedLinks = Array.Empty<PedLink>();

    [Serializable]
    public class Node
    {
        public string id;
        /// <summary>junction, end (dead end), external (continues outside the generated tiles), gate, bridge-head.</summary>
        public string kind;
        public double x, y, z;
        public string[] segments = Array.Empty<string>();
    }

    [Serializable]
    public class Segment
    {
        public string id, roadId, roadKey, name;
        /// <summary>M4 class: arterial, collector, street, lane.</summary>
        public string cls;
        /// <summary>slow (10-15 km/h), local (20-30), urban (40), main (50).</summary>
        public string speedClass;
        public string fromNode, toNode;
        /// <summary>Centreline points (x, y, z triples) from fromNode to toNode.</summary>
        public double[] pts = Array.Empty<double>();
        /// <summary>Street width wall to wall, carriageway width, footway width each side (0 = shared surface).</summary>
        public float width, carriageway, footway, shoulder;
        public Access access;
        /// <summary>car, small-vehicle, pedestrian: the accessibility class shown on the maps.</summary>
        public string accessClass;
        /// <summary>ground or bridge; for a bridge, the lowest clearance under the deck to the water.</summary>
        public string structure = "ground";
        public float minClearanceM;
        public bool sharedSurface, pedestrianPriority;
    }

    [Serializable]
    public class Lane
    {
        public string id, segment;
        /// <summary>+1 runs from the segment's fromNode to its toNode, -1 the other way.</summary>
        public int dir;
        /// <summary>0 = the lane next to the kerb on the driving side.</summary>
        public int index;
        public float width, speedKmh;
        public Access access;
        public string fromNode, toNode;
        /// <summary>Centreline points (x, y, z triples) in the direction of travel, trimmed at the junctions' stop lines.</summary>
        public double[] pts = Array.Empty<double>();
    }

    [Serializable]
    public class Connector
    {
        public string id, node, fromLane, toLane;
        /// <summary>straight, left, right.</summary>
        public string turn;
        /// <summary>Vehicles for which the swept-path check passed (a subset of both lanes' access).</summary>
        public Access permitted;
        /// <summary>Smallest centre-of-rear-axle radius that fits for the reference car, metres (0 = straight).</summary>
        public float radiusM;
        /// <summary>The reference car needs the opposing lanes to make this turn (normal in narrow old streets, slowly).</summary>
        public bool encroaches;
        public double[] pts = Array.Empty<double>();
    }

    [Serializable]
    public class Crossing
    {
        public string id, segment;
        public double x, y, z;
        /// <summary>From M4: "zebra + tactile" or "zebra + tactile + audible signal"; "lane mouth" for a dropped kerb across a side lane.</summary>
        public string kind;
        public float lengthM;
        public bool tactile, signal;
    }

    [Serializable]
    public class PedNode
    {
        public string id;
        /// <summary>footway, corner, crossing, entrance, chowk, gali, plaza, promenade, ghat-top, ghat-bottom, gate, external.</summary>
        public string kind;
        public string refId;
        public double x, y, z;
    }

    [Serializable]
    public class PedLink
    {
        public string id, a, b;
        /// <summary>footway, crossing, shared (walking on a shared-surface street), gali, passage, plaza, promenade, entrance, ghat, bridge-footway.</summary>
        public string kind;
        public float widthM, lengthM, maxGrade;
        /// <summary>No kerb or step on the way (kerbs are crossed only on dropped kerbs and ramps).</summary>
        public bool stepFree = true;
        public string refId;
    }
}

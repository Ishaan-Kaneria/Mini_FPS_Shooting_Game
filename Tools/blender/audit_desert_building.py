"""Probe the actual Blender meshes for unintended floor and ceiling openings."""
import json
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def mesh_tree(objects):
    vertices,faces=[],[]
    for obj in objects:
        if obj.type!="MESH":
            continue
        offset=len(vertices)
        vertices.extend(obj.matrix_world @ vertex.co for vertex in obj.data.vertices)
        faces.extend(tuple(offset+i for i in face.vertices) for face in obj.data.polygons)
    return BVHTree.FromPolygons(vertices,faces,all_triangles=False)


def audit_structure(proposal,slabs,heights,out):
    # Read actual transformed mesh faces; visibility used for sectional renders is irrelevant.
    tree=mesh_tree(slabs)
    solid_tree=mesh_tree(proposal.all_objects)
    failures=[]
    counts={"floor_probes":0,"ceiling_probes":0,"stairwell_roof_probes":0,"shop_partition_probes":0}
    for level,z in enumerate(heights):
        for xi in range(96):
            x=-11.875+xi*.25
            for yi in range(72):
                y=.125+yi*.25
                in_stair_opening= -2.4<x<2.4 and 11.1<y<16.4
                if level>0 and in_stair_opening:
                    continue
                counts["floor_probes"]+=1
                hit,_,_,distance=tree.ray_cast(Vector((x,y,z+.04)),Vector((0,0,-1)),.35)
                if hit is None or abs(hit.z-z)>.006:
                    failures.append({"type":"missing_floor","level":level,"at":[x,y,z]})
                if level==4 or in_stair_opening:
                    continue
                counts["ceiling_probes"]+=1
                expected=heights[level+1]-.24
                hit,_,_,distance=tree.ray_cast(Vector((x,y,z+.3)),Vector((0,0,1)),heights[level+1]-z)
                if hit is None or abs(hit.z-expected)>.006:
                    failures.append({"type":"missing_ceiling","level":level,"at":[x,y,expected]})

    # Every intentional stair opening must still be enclosed overhead by the stair-head roof.
    for xi in range(18):
        for yi in range(20):
            x=-2.125+xi*.25
            y=11.25+yi*.25
            counts["stairwell_roof_probes"]+=1
            hit,_,_,_=tree.ray_cast(Vector((x,y,14.1)),Vector((0,0,1)),3)
            if hit is None or abs(hit.z-16.5)>.006:
                failures.append({"type":"uncovered_stairwell","at":[x,y,14.1]})

    # Probe above doorway heads, including the narrow strips at the outer-wall junctions.
    shop_spans=[(-11.875,-6.6),(-6.35,-1.35),(1.35,6.35),(6.6,11.875)]
    for a,b in shop_spans:
        points=[a+.015,b-.015]+[a+.1*i for i in range(1,int((b-a)/.1))]
        for x in points:
            for wall_y in [6.5,9]:
                counts["shop_partition_probes"]+=1
                hit,_,_,_=solid_tree.ray_cast(Vector((x,wall_y-.35,2.8)),Vector((0,1,0)),.7)
                if hit is None:
                    failures.append({"type":"shop_partition_gap","at":[x,wall_y,2.8]})

    # Verify that the detector catches an intentionally omitted slab, without changing the scene.
    omitted=[obj for obj in slabs if obj.name.startswith("Slab_West")
             and any(c.name=="02_Residential" for c in obj.users_collection)]
    assert len(omitted)==1
    control_tree=mesh_tree([obj for obj in slabs if obj!=omitted[0]])
    control_hit,_,_,_=control_tree.ray_cast(Vector((-8,4,7.44)),Vector((0,0,-1)),.35)
    negative_control_detected=control_hit is None
    if not negative_control_detected:
        failures.append({"type":"audit_negative_control_failed"})

    result={"method":"Vertical BVH rays against actual world-space slab faces; horizontal partition rays.",
            "grid_spacing_metres":.25,**counts,"failures":failures,
            "intentional_openings":"Only the enclosed stair shaft is excluded from flat floor/ceiling coverage.",
            "outdoor_roof":"Terrace has a floor; an outdoor terrace is intentionally uncovered.",
            "negative_control_missing_slab_detected":negative_control_detected,
            "limits":"Sampled mesh coverage. Does not replace Unity character/collider/NavMesh tests."}
    (out/"floor_ceiling_audit.json").write_text(json.dumps(result,indent=2))
    print("FLOOR_CEILING_AUDIT",json.dumps(result),flush=True)
    if failures:
        raise RuntimeError(f"Building coverage audit failed: {failures[:10]}")
    return result

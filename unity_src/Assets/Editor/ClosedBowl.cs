using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

static class ClosedBowl
{
    public static Transform Bake(ReturnToGlaze app)
    {
        var surfaces=app.pieces.Prepend(app.plate)
            .SelectMany(t=>t.GetComponentsInChildren<MeshFilter>(true))
            .Where(f=>f.name.StartsWith("CobaltRim") || f.name.StartsWith("Bowl_") &&
                (f.name.EndsWith("_ink") || f.name.EndsWith("_rim") || f.name.EndsWith("_glaze")))
            .Concat(app.seam.GetComponentsInChildren<MeshFilter>(true)).ToArray();
        var groups=surfaces.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial).ToArray();
        if(surfaces.Length!=33 || groups.Length!=5)
            throw new InvalidOperationException("Incomplete closed bowl surfaces");

        var ink=app.plate.Find("Bowl_rest_ink").GetComponent<MeshRenderer>().sharedMaterial;
        var root=new GameObject("ClosedBowl");
        root.transform.SetParent(app.vessel,false);
        int triangles=0;
        foreach(var group in groups)
        {
            var parts=group.Select(f=>new CombineInstance{mesh=f.sharedMesh}).ToArray();
            var mesh=new Mesh{name="Closed_"+group.Key.name};
            // Kiln emits all surfaces in vessel coordinates. Avoid round-tripping through world space.
            mesh.CombineMeshes(parts,true,false);
            mesh.RecalculateBounds();
            int indices=(int)mesh.GetIndexCount(0);
            if(indices!=parts.Sum(p=>(int)p.mesh.GetIndexCount(0)) ||
               !mesh.HasVertexAttribute(VertexAttribute.Normal) || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                throw new InvalidOperationException("Incomplete combined mesh "+mesh.name);
            triangles+=indices/3;
            AssetDatabase.CreateAsset(mesh,"Assets/Generated/"+mesh.name+".asset");

            var obj=group.Key==ink?root:new GameObject(mesh.name);
            if(obj!=root) obj.transform.SetParent(root.transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=group.Key;
        }
        // Farthest corner is 310 mm from the pivot. The button strip starts 318 mm below it.
        var pick=root.AddComponent<BoxCollider>();
        pick.center=new Vector3(0,-.077f,0);
        pick.size=new Vector3(.4f,.14f,.37f);
        Debug.Log($"GUIYU closed sources={surfaces.Length} groups={groups.Length} triangles={triangles}");
        return root.transform;
    }
}

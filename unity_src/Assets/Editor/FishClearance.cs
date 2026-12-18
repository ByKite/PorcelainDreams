using UnityEngine;
using System.Linq;
using static UnityEngine.Mathf;

static class FishClearance
{
    // Sample the same meshes and articulated transforms the player uses, including fins and lacquer.
    public static void Check(ReturnToGlaze source)
    {
        var app=Object.Instantiate(source);
        try
        {
            var parts=app.fish.GetComponentsInChildren<MeshFilter>(true)
                .Select(m=>(joint:m.transform,points:m.sharedMesh.vertices)).ToArray();
            float min=1, when=0, extent=0;
            string closest=null;
            const int hz=50, frames=590;
            foreach(bool left in new[]{false,true}){
            app.TestFacing(left);
                min=1;when=extent=0;
                for(int i=0;i<=frames;i++)
                {
                    float t=i/(float)hz;
                    app.Fly(t);
                    foreach(var part in parts)
                    {
                        var world=part.joint.localToWorldMatrix;
                        var local=app.vessel.worldToLocalMatrix*world;
                        foreach(var vertex in part.points)
                        {
                            var v=world.MultiplyPoint3x4(vertex);
                            extent=Max(extent,Max(Abs(v.x),Max(Abs(v.y),Abs(v.z))));
                            var p=local.MultiplyPoint3x4(vertex);
                            float r2=Kiln.RadiusSquared(p);
                            if(r2>1.08f) continue;
                            float gap=p.y-Kiln.Height(Min(1,r2));
                            if(gap>=min) continue;
                            min=gap;when=t;closest=part.joint.name;
                        }
                    }
                }
                Debug.Log($"GUIYU flight left={left} samples={frames+1} vertices={parts.Sum(p=>p.points.Length)} minimum_mm={min*1000:F2} joint={closest} t={when:F2} extent_mm={extent*1000:F2}");
                if(!(extent>0 && extent<.5f && min>.001f && closest!=null))
                    throw new System.Exception("Flight intersects vessel or leaves volume");
            }
            app.CheckTray();
        }
        finally { Object.DestroyImmediate(app.gameObject); }
    }
}
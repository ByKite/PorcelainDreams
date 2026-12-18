using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using static UnityEngine.Mathf;

static class Inscriptions
{
    static Transform Create(Transform parent,string name,Vector3 pos,Mesh mesh,Material material, Vector3 pick)
    {
        var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        var tr=g.transform;
        tr.SetParent(parent,false); tr.localPosition=pos;
        g.GetComponent<MeshFilter>().sharedMesh=mesh;
        g.GetComponent<MeshRenderer>().sharedMaterial=material;
        if(pick.x>0)g.AddComponent<BoxCollider>().size=pick;
        return tr;
    }
    static Mesh Ring(string name,float radius,float width)
    {
        const int steps=40;
        Vector3[] v=new Vector3[steps*4];
        var tris=new List<int>();
        for(int j=0;j<steps;j++){
            float u=2*PI*j/steps;
            for(int k=0;k<4;k++){
                float r=radius+width*Cos(k*PI*.5f);
                int a=j*4+k,b=j*4+(k+1)%4,c=(a+4)%v.Length,d=(b+4)%v.Length;
                v[a]=new Vector3(r*Cos(u),r*Sin(u),width*Sin(k*PI*.5f));
                tris.AddRange(new[]{a,c,b,b,c,d});
            }
        }
        return Bake(name,v,new Vector2[v.Length],tris);
    }
    static Mesh Bake(string name,Vector3[] vertices,Vector2[] uv,List<int> indices)
    {
        var mesh=new Mesh{name=name,vertices=vertices,uv=uv,triangles=indices.ToArray()};
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,"Assets/Generated/"+name+".asset");
        return mesh;
    }
    static Mesh Tag(int line,float w,float h)
    {
        // A chamfered porcelain slip. Front and side share the fired rim from the type atlas.
        float x=w/2,y=h/2,b=.009f;
        var corners=new Vector3[]{new(-x+b,-y),new(-x,-y+b),new(-x,y-b),new(-x+b,y),
            new(x-b,y),new(x,y-b),new(x,-y+b),new(x-b,-y)};
        Vector3[] v=new Vector3[32];
        Vector2[] uv=new Vector2[32];
        var tris=new List<int>();
        for(int j=0;j<8;j++){
            var a=corners[j];
            v[j]=v[j+8]=a;
            v[j+16]=v[j+24]=a+Vector3.forward*.016f;
            uv[j]=new Vector2((a.x/w+.5f)*(line<13?1:332f/768f),1-(line+.5f-a.y/h)/16f);
            uv[j+8]=uv[j+16]=uv[j+24]=new Vector2(.2f,1-13.45f/16f);
            int k=(j+1)%8;
            tris.AddRange(new[]{8+j,16+j,8+k,16+j,16+k,8+k});
            if(j>0&&j<7)tris.AddRange(new[]{0,j,j+1,24,j+25,j+24});
        }
        return Bake("Slip"+line,v,uv,tris);
    }
    public static void Build(ReturnToGlaze app)
    {
        var gold=AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/BurnishedGold.mat");
        var text=Kiln.Finish("Lettering",Color.white,.43f,0,"PorcelainType.png");
        app.captions=new Transform[13];app.modes=new Transform[3];app.seats=new Transform[6];
        var ring=Ring("GoldSeat",.022f,.0031f);
        for(int i=0;i<6;i++){
            app.seats[i]=Create(app.vessel,"Seat"+i,ReturnToGlaze.Centre(i)+Vector3.down*.016f,ring,gold,new(.136f,.131f,.139f));
            app.seats[i].localRotation=Quaternion.Euler(90,0,0);
        }
        app.selection=Create(app.transform,"Halo",Vector3.zero,Ring("Selection",.098f,.0035f),gold,Vector3.zero);
        for(int i=0;i<16;i++){
            bool left=i<13;
            float w=left?.474f:.205f,h=.079f;
            var node=Create(app.transform,"Label"+i,new Vector3(left?-.117f:.247f,-.362f,-.039f),
                Tag(i,w,h),text,new(w,h+.021f,.032f));
            if(left)app.captions[i]=node;
            else app.modes[i-13]=node;
        }
    }
}
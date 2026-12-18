using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// One lathed profile, six shared fracture contours. Coordinates are in display metres.
static class Kiln
{
    const float R = .298f, H = .148f;
    const int K = 24, N = 6*K, M = 26, B = 8, E = 6;
    static readonly Color Milk = new Color(.999f,.996f,.971f);
    static Material landscape, glaze, gold, blue, clay, ivory, quiet;
    static int serial;

    public static Material Finish(string name, Color tint, float smooth, float metal=0, string image=null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name };
        m.SetColor("_BaseColor",tint);
        m.SetFloat("_Smoothness",smooth);
        m.SetFloat("_Metallic",metal);
        if (image!=null)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/"+image);
            if (!t) throw new System.Exception("Missing "+image);
            m.SetTexture("_BaseMap",t);
        }
        AssetDatabase.CreateAsset(m,"Assets/Generated/"+name+".mat");
        return m;
    }

    class Patch
    {
        readonly List<Vector3> v = new(), n = new();
        readonly List<Vector2> uv = new();
        readonly List<int> ids = new();
        public void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 na,Vector3 nb,Vector3 nc,Vector3 nd,float lift=0)
        {
            int j=v.Count;
            Point(a,na,lift); Point(b,nb,lift); Point(c,nc,lift); Point(d,nd,lift);
            if ((a-b).sqrMagnitude>1e-14f && (b-c).sqrMagnitude>1e-14f) { ids.Add(j);ids.Add(j+1);ids.Add(j+2); }
            if ((a-d).sqrMagnitude>1e-14f && (c-d).sqrMagnitude>1e-14f) { ids.Add(j);ids.Add(j+2);ids.Add(j+3); }
        }
        void Point(Vector3 p,Vector3 normal,float lift=0)
        {
            v.Add(p+normal*lift); n.Add(normal.normalized);
            uv.Add(new Vector2(.5f+p.x/(2*R),.5f+p.z/(2*R)));
        }
        public void OuterUV(int i,int j)
        {
            Vector2 Band(int x,int y) => new Vector2(Bent(x,y)/PI+.31f, InverseLerp(.30f,1,Fraction(x,y)));
            int k=uv.Count-4;
            uv[k]=Band(i,j+1);uv[k+1]=Band(i+1,j+1);uv[k+2]=Band(i+1,j);uv[k+3]=Band(i,j);
        }
        public void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            var norm=Vector3.Cross((b-a)*100,(c-a)*100).normalized;
            ids.Add(v.Count);ids.Add(v.Count+1);ids.Add(v.Count+2);
            Point(a,norm);Point(b,norm);Point(c,norm);
        }
        public void Flat(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            var normal=Vector3.Cross((b-a)*100,(c-a)*100).normalized;
            Add(a,b,c,d,normal,normal,normal,normal);
        }
        public Transform Create(Transform root,string name,Material mat)
        {
            var mesh=new Mesh { name=name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0,uv); mesh.SetTriangles(ids,0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,"Assets/Generated/Porcelain"+(++serial)+".asset");
            var g = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(root,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;
            g.GetComponent<MeshRenderer>().sharedMaterial=mat;
            return g.transform;
        }
    }

    static float Fraction(int i,int j)
    {
        float a=((i%N)/(float)K-.5f)*PI/3;
        float r=.34f+.027f*Sin(5*a+.29f)+.014f*Sin(11*a)+.006f*Sin(33*a+.5f)+.002f*Cos(61*a-.4f);
        return j<=B ? r*j/B : Lerp(r,1,(j-B)/(float)(M-B));
    }
    static float Bent(int i,int j)
    {
        float k=Max(0,j-B);
        float Shift(int p)
        {
            int t=p%6;
            return .038f*Sin(1.7f*t+.49f*k)+.015f*Cos(2.4f*t+1.31f*k)+.006f*Sin(4.3f*t+2.65f*k);
        }
        return (i/(float)K-.5f)*PI/3+Lerp(Shift(i/K),Shift(i/K+1),(i%K)/(float)K);
    }
    public static float Height(float r2) => H*(.72f*r2+.28f*r2*r2-1);
    public static float RadiusSquared(Vector3 p) => (p.x*p.x+p.z*p.z)/(R*R);
    static Vector3 Point(int i,int j,int layer=0)
    {
        float r=Fraction(i,j), a=Bent(i,j);
        if (i==N) a=Bent(0,j);
        float height=Height(r*r);
        var pos=new Vector3(R*r*Cos(a),height,R*r*Sin(a));
        if (layer==0) return pos;
        var normal=Normal(i,j);
        float thickness=.0082f+.007f*(1-r*r);
        if (layer==E) return pos-normal*thickness;
        float t=PI*layer/E;
        var outward=Vector3.Cross(normal,new Vector3(Sin(a),0,-Cos(a))).normalized;
        return pos-.5f*thickness*(normal*(1-Cos(t))+outward*Sin(t));
    }
    static Vector3 Normal(int i,int j)
    {
        float a=Bent(i==N?0:i,j),r=Fraction(i,j);
        float slope=(H/R)*(1.44f*r+1.12f*r*r*r);
        return new Vector3(-slope*Cos(a),1,-slope*Sin(a)).normalized;
    }
    static Vector3 LipNormal(int i,int k)
    {
        var n=Normal(i,M);
        float a=Bent(i==N?0:i,M);
        return n*Cos(PI*k/E)+Vector3.Cross(n,new Vector3(-Sin(a),0,Cos(a)))*Sin(PI*k/E);
    }

    static void Shell(Transform rest,Transform[] chips,Transform erased)
    {
        Patch plain=new();
        for(int h=0;h<=6;h++)
        {
            bool basePlate=h==6;
            var g=basePlate?rest:chips[h];
            string prefix=basePlate?"Bowl_rest_":"Bowl_"+h+"_";
            Patch inner=new(),outer=new(),lip=new(),line=new();
            int start=basePlate?0:h*K, end=basePlate?N:start+K;
            for(int i=start;i<end;i++)
            {
                for(int j=basePlate?0:B;j<(basePlate?B:M);j++)
                {
                    var a=Point(i,j);var b=Point(i+1,j);var c=Point(i+1,j+1);var d=Point(i,j+1);
                    var na=Normal(i,j);var nb=Normal(i+1,j);var nc=Normal(i+1,j+1);var nd=Normal(i,j+1);
                    inner.Add(a,b,c,d,na,nb,nc,nd);
                    if(j==M-1)
                    {
                        Vector3 Rim(Vector3 u,Vector3 w,Vector3 n,float t) => Vector3.Lerp(u,w,t)+n*.00055f;
                        void Stripe(float low,float high) => line.Add(Rim(a,d,na,low),Rim(b,c,nb,low),
                            Rim(b,c,nb,high),Rim(a,d,na,high),na,nb,nc,nd);
                        Stripe(.18f,.27f); Stripe(.49f,.64f);
                    }
                    // Include the full boundary quad and preserve the painted UVs before lifting.
                    if(Min(Min(a.x,b.x),Min(c.x,d.x))<=.202f && Max(Max(a.x,b.x),Max(c.x,d.x))>=-.202f &&
                       Min(Min(a.z,b.z),Min(c.z,d.z))<=.101f && Max(Max(a.z,b.z),Max(c.z,d.z))>=-.068f)
                    {
                        plain.Add(a,b,c,d,na,nb,nc,nd,.00072f);
                    }
                    // Plain porcelain under the foot avoids a texture singularity at the pole.
                    Patch underside=basePlate && j<4 ? lip : outer;
                    underside.Add(Point(i,j+1,E),Point(i+1,j+1,E),Point(i+1,j,E),Point(i,j,E),-nd,-nc,-nb,-na);
                    if(underside==outer) outer.OuterUV(i,j);
                }
                if(!basePlate)
                    for(int k=0;k<E;k++)
                        lip.Add(Point(i,M,k),Point(i+1,M,k),Point(i+1,M,k+1),Point(i,M,k+1),
                            LipNormal(i,k),LipNormal(i+1,k),LipNormal(i+1,k+1),LipNormal(i,k+1));
            }
            inner.Create(g,prefix+"ink",glaze);
            outer.Create(g,prefix+"glaze",landscape);
            lip.Create(g,prefix+"rim",ivory);
            if(!basePlate) line.Create(g,"CobaltRim"+h,blue);
        }
        plain.Create(erased,"Reserve0",quiet);
    }

    static void Fracture(Transform rest,Transform[] chips,Transform seam)
    {
        var cuts=new Patch[6];
        for(int h=0;h<6;h++) cuts[h]=new Patch();
        var plate=new Patch();
        for(int h=0;h<6;h++)
        {
            int start=h*K;
            Patch here=cuts[h], neighbor=cuts[(h+5)%6], gild=new();
            var edge=new List<(int i,int j)>();
            for(int j=M;j>=B;j--) edge.Add((start,j));
            for(int i=start+1;i<=start+K;i++) edge.Add((i,B));
            for(int k=1;k<E;k++)
            {
                var a=Point(start,M);var b=Point(start,M,k);var c=Point(start,M,k+1);
                here.Triangle(a,b,c);
                neighbor.Triangle(a,c,b);
            }
            Vector3 Trace(int idx,int layer,int side)
            {
                var q=edge[idx];var u=edge[Max(0,idx-1)];var w=edge[Min(edge.Count-1,idx+1)];
                var tangent=Point(w.i,w.j,layer)-Point(u.i,u.j,layer);
                Vector3 normal=Normal(q.i,q.j)*(layer==0?1:-1);
                float width=.00128f+.00034f*Sin(idx*1.8f+h);
                return Point(q.i,q.j,layer)+normal*(side==0?.00245f:.00117f)+side*width*Vector3.Cross(tangent.normalized,normal);
            }
            for(int i=0;i<edge.Count-1;i++)
            {
                var s=edge[i];var t=edge[i+1];
                var a=Point(s.i,s.j);var b=Point(t.i,t.j);
                var f=Point(s.i,s.j,E);var g=Point(t.i,t.j,E);
                // Identical diagonal on both fracture faces, with opposite winding.
                here.Flat(b,a,f,g);
                (s.j>B?neighbor:plate).Flat(b,g,f,a);
                for(int layer=0;layer<=E;layer+=E)
                for(int side=-1;side<1;side++)
                    gild.Flat(Trace(i,layer,side),Trace(i,layer,side+1),Trace(i+1,layer,side+1),Trace(i+1,layer,side));
            }
            gild.Create(seam,"Lacquer"+h,gold);
        }
        for(int h=0;h<6;h++) cuts[h].Create(chips[h],"Bowl_"+h+"_cut",clay);
        plate.Create(rest,"Bowl_rest_cut",clay);
    }

    static void Turn(Transform parent,string name,Material mat,params Vector2[] profile)
    {
        var band = new Patch();
        const int steps=144;
        Vector3 V(int i,int j)
        {
            float a=2*PI*i/steps;
            return new Vector3(Cos(a)*profile[j].x,profile[j].y,Sin(a)*profile[j].x);
        }
        for(int i=0;i<steps;i++)
        for(int j=0;j<profile.Length-1;j++)
        {
            Vector3 Norm(int k) => Vector3.Cross(V(k,j+1)-V(k,j),V(k+1,j)-V(k-1,j)).normalized;
            var n=Norm(i);var nn=Norm(i+1);
            band.Add(V(i,j),V(i,j+1),V(i+1,j+1),V(i+1,j),n,n,nn,nn);
        }
        band.Create(parent,name,mat);
    }

    public static void Build(Transform rest,Transform[] chips,Transform cover,Transform seam)
    {
        if(chips==null || chips.Length!=6) throw new System.ArgumentException("Six shards required",nameof(chips));
        serial=0;
        glaze=Finish("JadeGlaze",Milk,.875f,.018f,"Inlaid.png");
        quiet=Finish("QuietGlaze",Milk,.875f,.018f,"Reservoir.png");
        landscape=Finish("RiverGlaze",Milk,.75f,.035f,"River.png");
        ivory=Finish("WarmPorcelain",Milk,.82f);
        clay=Finish("Biscuit",new Color(.84f,.725f,.588f),.09f);
        gold=Finish("BurnishedGold",new Color(1f,.658f,.203f),.7f,.51f);
        blue=Finish("FootInk",new Color(.045f,.16f,.42f),.6f);
        var wood=Finish("Rosewood",new Color(.19f,.095f,.057f),.44f);
        Shell(rest,chips,cover);
        Fracture(rest,chips,seam);
        Turn(rest,"Foot",ivory,new(.061f,-.154f),new(.061f,-.177f),new(.064f,-.18f),new(.076f,-.18f),new(.081f,-.175f),new(.084f,-.15f));
        Turn(rest,"Cobalt",blue,new(.0814f,-.174f),new(.0818f,-.171f));
        Turn(rest,"CarvedStand",wood,new(.0001f,-.216f),new(.138f,-.216f),new(.145f,-.211f),new(.145f,-.207f),new(.136f,-.202f),new(.14f,-.193f),new(.147f,-.189f),new(.147f,-.184f),new(.144f,-.18f),new(.0001f,-.18f));
        Turn(rest,"StandGold",gold,new(.1472f,-.1885f),new(.1473f,-.186f));
    }
}

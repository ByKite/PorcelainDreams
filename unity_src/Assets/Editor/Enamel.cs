using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// Bake two layers from the same underglaze. Only the pigment changes when the fish lifts.
static class Enamel
{
    const string Folder="Assets/Art/";
    const int N=1536;
    static Texture2D Read(string path)
    {
        var t=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
        if(!t.LoadImage(File.ReadAllBytes(path)))throw new IOException(path);
        t.wrapMode=TextureWrapMode.Clamp;
        return t;
    }
    // Two asymmetrical sprays distinguish the otherwise similar blank shards.
    static float Water(float x,float z)
    {
        if(Abs(x)>.30f||Abs(z)>.145f)return 0;
        float y=z+.16f*x;
        float a=Sqrt(x*x+11*y*y);
        float b=Sqrt((x+.018f)*(x+.018f)+13*(y-.009f)*(y-.009f));
        float fade=SmoothStep(0,1,InverseLerp(-.04f,.01f,y+.12f*x));
        float wash=.65f*Exp(-Pow((a-.15f)/.009f,2))*fade;
        wash+=.48f*Exp(-Pow((b-.214f)/.0065f,2))*(1-fade);
        wash+=.55f*Exp(-Pow((b-.26f)/.0055f,2))*SmoothStep(0,1,InverseLerp(.21f,-.16f,x));
        float bubble=Sqrt((x+.065f)*(x+.065f)+(y-.068f)*(y-.068f));
        return wash+.62f*Exp(-Pow((bubble-.022f)/.0042f,2));
    }
    public static void Bake()
    {
        var lotus=Read(Folder+"Lotus.png");
        var stamp=Read(Path.Combine(Application.dataPath,"../../Art/KoiStamp.png"));
        var other=Read(Path.Combine(Application.dataPath,"../../Art/KoiWest.png"));
        var plain=new Color32[N*N];
        var ink=new Color32[N*N];
        var west=new Color32[N*N];
        var celadon=new Color(.68f,.848f,.865f);
        var porcelain=new Color(1f,.995f,.955f);
        for(int j=0;j<N;j++)
        for(int i=0;i<N;i++){
            float u=(i+.5f)/N,v=(j+.5f)/N,x=2*u-1,z=2*v-1,r=Sqrt(x*x+z*z);
            var leaf=Abs(x)<.722f && Abs(z)<.307f?Color.white:lotus.GetPixelBilinear(u,v);
            float pooling=Exp(-Pow((r-.971f)/.032f,2));
            float depth=.52f*Exp(-Pow((r-.59f)/.34f,2))+.23f*pooling;
            float brush=.011f*Sin(r*314f+Sin(15*z))+.021f*(PerlinNoise(u*31,v*31)-.5f);
            var baseColor=Color.Lerp(porcelain,celadon,depth+brush);
            // A thin double cobalt wash collects just inside the rounded lip.
            float edge=Exp(-Pow((r-.925f)/.0032f,2))+.6f*Exp(-Pow((r-.915f)/.0019f,2));
            baseColor=Color.Lerp(baseColor,new Color(.115f,.29f,.52f),edge*.94f);
            baseColor*=leaf;
            float wave=Water(x+.415f,z-.537f)+Water((x-.382f)*1.14f,(z+.623f)*1.28f);
            baseColor=Color.Lerp(baseColor,new Color(.035f,.19f,.52f),wave);
            var pigment=stamp.GetPixelBilinear(u,v);
            float a=pigment.a;
            pigment.a=1;
            int k=i+j*N;
            plain[k]=baseColor;
            Color wash=new Color(.85f,.939f,1);
            ink[k]=Color.Lerp(baseColor,pigment*wash,a);
            var turned=other.GetPixelBilinear(u,v);
            float cover=turned.a;turned.a=1;
            west[k]=Color.Lerp(baseColor,turned*wash,cover);
        }
        var target=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
        void Write(string name,Color32[] data){
            target.SetPixels32(data);
            target.Apply();
            string file=Folder+name+".png";
            File.WriteAllBytes(file,target.EncodeToPNG());
            AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
        }
        Write("Reservoir",plain);Write("Inlaid",ink);Write("West",west);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(stamp);
        UnityEngine.Object.DestroyImmediate(other);
        UnityEngine.Object.DestroyImmediate(lotus);
    }
}
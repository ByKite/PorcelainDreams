using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using ByteDance.PICO.SpatialAdapter;
using Object=UnityEngine.Object;

public static class PorcelainBuild
{
    const string Scene="Assets/Scenes/SampleScene.unity";
    static Transform Node(string name,Transform parent)
    {
        var node=new GameObject(name).transform;
        node.SetParent(parent,false);
        return node;
    }
    static void Pick(Transform obj,Vector3 centre,Vector3 size)
    {
        var c=obj.gameObject.AddComponent<BoxCollider>();
        c.center=centre; c.size=size;
    }
    static AudioClip Sound(string name,bool sweep)
    {
        var path="Assets/Generated/"+name+".wav";
        const int rate=44100;
        int n=sweep?56000:34000;
        using (var w=new BinaryWriter(File.Create(path)))
        {
            w.Write("RIFF".ToCharArray()); w.Write(36+2*n); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(2*rate);
            w.Write((short)2);w.Write((short)16);w.Write("data".ToCharArray());w.Write(2*n);
            var rng=new System.Random(731);
            for(int i=0;i<n;i++)
            {
                double t=(double)i/rate, p=2*Math.PI*t;
                double tone=sweep ? (.15*Math.Sin((510+270*t)*p)+.10*Math.Sin((763+400*t)*p)+.05*(rng.NextDouble()-.5))*Math.Pow(Math.Sin(Math.PI*i/n),2) :
                    (.48*Math.Sin(1228*p)*Math.Exp(-7*t)+.22*Math.Sin(2639*p)*Math.Exp(-12*t)+.16*Math.Sin(3510*p)*Math.Exp(-21*t)+.09*(rng.NextDouble()-.5)*Math.Exp(-160*t))*Math.Min(i/38d,1);
                w.Write((short)(tone*31000));
            }
        }
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
    static float MinFit(float side) => Mathf.Clamp(side*.89f,.162f,.21f);
    public static void Make()
    {
        var sc=EditorSceneManager.OpenScene(Scene);
        if(!Object.FindFirstObjectByType<SpatialCamera>()) throw new Exception("No SpatialCamera");
        var old=GameObject.Find("PorcelainDemo");
        if(old) Object.DestroyImmediate(old);
        // File indexing can briefly hold a generated mesh open. Never mix two generations.
        for(int attempt=0;AssetDatabase.IsValidFolder("Assets/Generated");attempt++){
            if(AssetDatabase.DeleteAsset("Assets/Generated")) break;
            if(attempt==3)throw new IOException("Generated mesh directory still in use.");
            System.Threading.Thread.Sleep(500);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
        AssetDatabase.CreateFolder("Assets","Generated");
        Enamel.Bake();
        foreach(var name in new[]{"River","Lotus","KoiInk","PorcelainType","Inlaid","Reservoir","West"})
        {
            var import=(TextureImporter)AssetImporter.GetAtPath("Assets/Art/"+name+".png");
            if(!import) throw new Exception("Missing texture "+name);
            import.isReadable=true; import.npotScale=TextureImporterNPOTScale.None;
            import.maxTextureSize=2048; import.textureCompression=TextureImporterCompression.Uncompressed;
            import.wrapMode=name=="PorcelainType"?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
            import.SaveAndReimport();
        }
        var main=Node("PorcelainDemo",null);
        var app=main.gameObject.AddComponent<ReturnToGlaze>();
        var v=app.vessel=Node("GuiYou",main);
        v.localPosition=new Vector3(-.065f,.006f,.018f);
        v.localRotation=ReturnToGlaze.Home;
        app.plate=Node("Whiteware",v);
        app.pieces=new Transform[6];
        for(int i=0;i<6;i++)app.pieces[i]=Node("Shard"+i,v);
        app.seam=Node("GoldLacquer",v);
        app.reserve=Node("Unpainted",v);
        Kiln.Build(app.plate,app.pieces,app.reserve,app.seam);
        // The alternate pigment shares the exact curved glaze mesh and static foliage.
        app.west=Object.Instantiate(app.reserve,v,false);
        app.west.name="WestPigment";
        var west=Kiln.Finish("WestGlaze",Color.white,.875f,.018f,"West.png");
        var under=app.reserve.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        west.SetColor("_BaseColor",under.GetColor("_BaseColor"));
        foreach(var part in app.west.GetComponentsInChildren<MeshRenderer>()){
            part.name="West"+part.name;
            part.sharedMaterial=west;
        }
        app.closed=ClosedBowl.Bake(app);
        app.edge=new Vector3[54];
        for(int i=0;i<6;i++){
            var ink=app.pieces[i].Find("Bowl_"+i+"_ink");
            var c=ReturnToGlaze.Centre(i);
            var size=ink.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            Pick(ink,c,new Vector3(MinFit(size.x),.144f,MinFit(size.z)));
            var cut=app.pieces[i].Find("Bowl_"+i+"_cut").GetComponent<MeshFilter>().sharedMesh.vertices;
            for(int k=0;k<9;k++) app.edge[9*i+k]=cut[k*(cut.Length-1)/8];
        }
        Pick(app.plate.Find("Bowl_rest_ink"),new Vector3(0,-.133f,0),new Vector3(.164f,.085f,.164f));
        Inscriptions.Build(app);
        app.fish=FishArt.Build(main);
        app.fish.transform.localScale=Vector3.one*.38f;
        app.fish.transform.localPosition=new Vector3(0,.21f,0);
        app.kilnSound=main.gameObject.AddComponent<AudioSource>();
        app.kilnSound.playOnAwake=false;
        app.note=Sound("Chime",false);app.brush=Sound("Gold",true);
        if(!app.note||!app.brush)throw new Exception("Sound import");
        FishClearance.Check(app);
        if(!EditorSceneManager.SaveScene(sc))throw new Exception("Save failed");
        PlayerSettings.productName="瓷梦 · 归游";
        PlayerSettings.companyName="ByKite";
        PlayerSettings.bundleVersion="1.0.0";
        PlayerSettings.Android.bundleVersionCode=11;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.bykite.porcelaindreams");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
        EditorUserBuildSettings.exportAsGoogleAndroidProject=true;
        EditorUserBuildSettings.buildAppBundle=false;
        EditorUserBuildSettings.development=false;
        AssetDatabase.SaveAssets();
        Debug.Log("GUIYU generated "+main.GetComponentsInChildren<MeshFilter>().Length+" meshes");
    }

    public static void Export()
    {
        Make();
        var path=Environment.GetEnvironmentVariable("PORCELAIN_OUT");
        if(string.IsNullOrEmpty(path))throw new Exception("PORCELAIN_OUT not set");
        var result=BuildPipeline.BuildPlayer(new[]{Scene},path,BuildTarget.Android,BuildOptions.None);
        if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed "+result.summary.result);
        Debug.Log("GUIYU exported "+path);
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DeepColony.Game;
using static MechPalette;

// 메카와 몬스터를 나란히 세워 동작을 확인하는 UnitDemo 씬을 만든다
public static class UnitDemoScene
{
    public const string ScenePath = "Assets/00_Scene/UnitDemo.unity";

    static readonly string[] Units={"Worker","Kestrel","Bastion","Cinder","Nibbler","Spitter","Stomper","Flapper"};
    // 아군은 갑판 위 한 줄, 몬스터는 갑판 앞 땅 위 한 줄
    static Vector3 Pad(int i)=>i<4?P((i-1.5f)*4.86f,0,0):P((i-5.5f)*4.86f,-0.15f,-12f);

    static Transform Node(Transform parent,string name,Vector3 p)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=p;
        return t;
    }

    static void Sign(Transform parent,string title,Vector3 pos,float fontSize,Color color)
    {
        var label=Node(parent,title,pos);
        var tm=label.gameObject.AddComponent<TextMesh>();
        tm.text=title;
        tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize=80;
        tm.characterSize=fontSize/8f;
        tm.anchor=TextAnchor.MiddleCenter;
        tm.alignment=TextAlignment.Center;
        tm.fontStyle=FontStyle.Bold;
        tm.color=color;
        label.localRotation=R(32);
        var renderer=label.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=tm.font.material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }

    static void Deck(Transform parent)
    {
        var stage=New(parent,"Service deck",Vector3.zero);
        stage.Box(Ground,P(0,-0.48f,0),80,0.31f,80);
        for(int i=-10;i<=10;i++)
        for(int j=-9;j<=9;j++)
        {
            stage.Box((i+j)%4==0?Rust:Dust,P(i*2.48f,-0.316f,j*2.48f),2.45f,0.105f,2.45f,0.027f);
        }
        stage.Box(Ink,P(0,-0.18f,-0.3f),25,0.29f,8.8f);
        for(int i=-5;i<=5;i++)stage.Box(Steel,P(i*2.1f,-0.046f,-0.3f),2.078f,0.043f,8.69f);
        foreach(int side in Sides)
        {
            float z=side>0?4f:-4.6f;
            stage.Box(Black,P(0,-0.03f,z),29,0.18f,0.59f);
            stage.Box(Gold,P(0,0.071f,z-0.215f*side),29,0.025f,0.05f);
            for(int i=-17;i<=17;i++)stage.Box(Steel,P(i*0.7f,0.079f,z+0.05f*side),0.54f,0.04f,0.295f);
        }
        for(int i=-5;i<=5;i++)
        {
            float x=i*2.48f;
            stage.Box(Ink,P(x,0.046f,6.45f),2.38f,0.61f,0.68f,0.09f);
            stage.Box(Edge,P(x,0.36f,6.45f),2.38f,0.12f,0.72f,0.041f);
            stage.Box(Gold,P(x,0.159f,6.099f),0.66f,0.139f,0.069f);
        }
        for(int i=0;i<Units.Length;i++)
        {
            var o=Pad(i);
            stage.Y(Black,o.x,o.y-0.026f,o.z,0.18f,2.204f,2.19f,12);
            stage.Y(i>2?Heat:MechPalette.Sky,o.x,o.y+0.155f,o.z,0.056f,2.133f,2.112f,12);
            stage.Y(Ink,o.x,o.y+0.211f,o.z,0.108f,2.065f,2.005f,12);
            stage.Y(Steel,o.x,o.y+0.319f,o.z,0.066f,1.84f,1.81f,12);
            for(int j=0;j<12;j++)
            {
                var rot=R(0,j*30);
                stage.Box(j%3==0?Gold:Edge,o+P(0,0.327f,0)+rot*P(0,0,1.878f),j%3==0?0.43f:0.079f,0.018f,0.095f,0,rot);
            }
            stage.Box(Ink,o+P(0,0.207f,-2.96f),4.17f,0.66f,0.249f,0.091f,R(32));
            var at=o+P(0,0.207f,-2.96f)+R(32)*P(0,0,-0.14f);
            var accent=i>2?new Color(1,0.54f,0.24f):new Color(0.48f,0.85f,1);
            Sign(parent,"0"+(i+1),at+Vector3.left*1.56f,0.302f,accent);
            Sign(parent,Units[i].ToUpperInvariant(),at+Vector3.right*0.27f,0.366f,Color.white);
        }
        stage.Save("ServiceDeck");
    }

    public static void Build()
    {
        var previous=SceneManager.GetActiveScene();
        var demo=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(demo);
            var root=new GameObject("UnitDemo");
            var show=root.AddComponent<UnitDemo>();
            var light=Node(root.transform,"Key",Vector3.zero).gameObject.AddComponent<Light>();
            light.type=LightType.Directional;
            light.intensity=1.56f;light.color=new Color(1,0.926f,0.855f);
            light.transform.rotation=R(48,-32);
            light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(0.74f,0.79f,0.9f);
            RenderSettings.fog=false;
            var cam=Node(root.transform,"Main Camera",Vector3.zero).gameObject.AddComponent<Camera>();
            cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=6.4f;
            cam.backgroundColor=new Color(0.13f,0.17f,0.24f);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.transform.rotation=R(24);
            cam.transform.position=P(0,0.97f,-5.4f)-cam.transform.forward*20f;
            show.showcaseCamera=cam;
            Deck(root.transform);
            show.units=new Transform[Units.Length];
            for(int i=0;i<Units.Length;i++)
            {
                var prefab=i==0?Resources.Load<GameObject>("ColonyWorker"):AssetDatabase.LoadAssetAtPath<GameObject>(MonsterBuilder.PrefabFolder+Units[i]+".prefab");
                var t=((GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform)).transform;
                t.localPosition=Pad(i)+Vector3.up*0.385f;
                t.localRotation=R(0,i==2?167:155);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                show.units[i]=t;
            }
            if(!EditorSceneManager.SaveScene(demo,ScenePath))throw new System.Exception("UnitDemo save failed");
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(demo,true);
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using DeepColony.Game;
using static MechPalette;
using static MechParts;

// 메카 프리팹 생성기. 로컬 +Z가 정면. 가동부마다 메시 하나와 공통 팔레트를 쓴다.
public static class ColonyMechBuilder
{
    static readonly string[] Names={"Kestrel","Bastion","Cinder"};

    static void MakeUnit(int kind)
    {
        string name=Names[kind];
        var root=new GameObject(name);
        try
        {
            var rig=root.AddComponent<MechRig>();
            rig.role=(MechRig.Role)kind;
            float y=kind==1?1.38f:1.115f;
            var chassis=New(root.transform,"Chassis",Vector3.zero);
            chassis.Y(Ink,0,0.71f,0,0.26f,0.45f);
            chassis.Box(Blue,P(0,0.81f,0),kind==1?1.62f:0.96f,0.29f,0.78f,0.105f);
            var body=New(root.transform,"Turret",P(0,y,0));
            var head=New(body.t,"Cabin",P(0,kind==1?0.79f:0.689f,0.035f));
            rig.turret=body.t;rig.cabin=head.t;
            Cabin(body,head,kind);
            var legs=new List<Transform>();
            foreach(int s in Sides)
            {
                if(kind==1)
                {
                    Tread(chassis,s);
                    body.Box(Blue,P(s*0.81f,0.29f,0),0.78f,0.8f,1.1f,0.205f);
                    body.Box(Ivory,P(s*0.83f,0.63f,0),0.68f,0.25f,1.03f,0.091f);
                    for(int j=0;j<3;j++)body.Box(Steel,P(s*0.83f,0.765f,-0.31f+j*0.19f),0.47f,0.044f,0.09f);
                }
                else
                {
                    int count=kind==0?1:2;
                    for(int j=0;j<count;j++)
                    {
                        var leg=New(root.transform,"Strut"+legs.Count,P(s*(kind==0?0.36f:0.784f),0,kind==0?0:(j==0?0.55f:-0.61f)));
                        if(kind==2)leg.t.localRotation=R(0,s*(j==0?23:154));
                        Leg(leg,s,kind==2);
                        legs.Add(leg.t);
                        leg.Save(name+"Leg"+s+(j==0?"":"Rear"));
                    }
                }
                var arm=New(body.t,s<0?"Port":"Starboard",kind==1?P(s*0.716f,-0.318f,1.135f):P(s*(kind==2?0.915f:0.811f),0.088f,0.046f));
                if(s<0)rig.port=arm.t;else rig.starboard=arm.t;
                if(kind==0)Rifle(arm,s);
                else if(kind==1){Shield(arm,s);arm.t.localRotation=R(0,s*14);}
                else Flamer(arm,body,s);
                arm.Save(name+arm.t.name);
                if(kind!=1)
                {
                    if(rig.effects==null)rig.effects=new Transform[2];
                    var fx=New(arm.t,"Discharge",kind==0?P(0,-0.22f,1.545f):P(0,-0.055f,1.48f));
                    float length=kind==0?0.55f:1.66f;
                    fx.Z(Gold,0,0,0,length,0.175f,0.012f,7);
                    for(int j=0;j<5;j++)
                    {
                        float a=j*1.25664f;
                        var dir=P(Mathf.Sin(a),Mathf.Cos(a),0);
                        fx.Tube(kind==0?White:Heat,dir*0.13f,dir*0.32f+Vector3.forward*(length*(0.36f+j*0.103f)),0.102f,0.01f,6);
                    }
                    fx.Save(name+"Discharge");
                    rig.effects[s<0?0:1]=fx.t;
                    fx.t.gameObject.SetActive(false);
                }
            }
            if(kind==1)
            {
                var link=New(chassis.t,"TrackPlate",Vector3.zero);
                foreach(int side in Sides)
                    link.Box(Steel,P(side*0.695f,0,0),0.74f,0.13f,0.16f,0.023f);
                link.Save("BastionTrackPlate");
                rig.links=new Transform[24];
                rig.links[0]=link.t;
                for(int i=1;i<rig.links.Length;i++)
                {
                    rig.links[i]=Object.Instantiate(link.t,chassis.t);
                    rig.links[i].name="TrackPlate"+i;
                }
                MechRig.Roll(rig.links,0);
            }
            rig.legs=legs.ToArray();
            body.Save(name+"Turret");head.Save(name+"Cabin");chassis.Save(name+"Chassis");
            root.transform.localScale=Vector3.one*(kind==0?0.96f:kind==1?1.08f:0.965f);
            PrefabUtility.SaveAsPrefabAsset(root,MonsterBuilder.PrefabFolder+name+".prefab");
        }
        finally{Object.DestroyImmediate(root);}
    }

    [MenuItem("Tools/DeepColony/Rebuild Mech Assets")]
    public static void Generate()
    {
        if(SceneManager.GetSceneByPath(UnitDemoScene.ScenePath).isLoaded || EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Close UnitDemo and exit Play Mode before rebuilding.");
        if(!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/03_Model","ColonyMechs");
        MechPalette.Build();
        for(int i=0;i<3;i++)MakeUnit(i);
        UnitDemoScene.Build();
        AssetDatabase.SaveAssetIfDirty(paint);
        foreach(string guid in AssetDatabase.FindAssets("",new[]{Folder.TrimEnd('/')}))
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
    }
}

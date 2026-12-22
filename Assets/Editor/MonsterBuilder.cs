using DeepColony.Core;
using DeepColony.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static MonsterParts;

// 몬스터 프리팹과 MonsterDemo 씬 생성기
public static class MonsterBuilder
{
    public const string PrefabFolder = "Assets/02_Prefab/Ingame/";
    const string ScenePath = "Assets/00_Scene/MonsterDemo.unity";

    static GameObject Make(MonsterType kind)
    {
        var root = new GameObject(kind.ToString());
        try
        {
            var rig = root.AddComponent<MonsterRig>();
            rig.kind = kind;
            rig.pivot = new GameObject("Pivot").transform;
            rig.pivot.SetParent(root.transform, false);
            if (kind == MonsterType.Nibbler) MonsterBodies.Nibbler(rig);
            else if (kind == MonsterType.Spitter) MonsterBodies.Spitter(rig);
            else if (kind == MonsterType.Stomper) MonsterBodies.Stomper(rig);
            else MonsterBodies.Flapper(rig);
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + kind + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void MakeScene(GameObject[] prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("MonsterDemo");
        var demo = root.AddComponent<MonsterDemo>();
        demo.monsters = new MonsterRig[prefabs.Length];
        float[] x = { -4.3f, -2.4f, 0.4f, 3.8f };
        for (int i = 0; i < prefabs.Length; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.transform);
            go.transform.localPosition = P(x[i], 0, 0);
            go.transform.localRotation = Quaternion.Euler(0, 155, 0);
            demo.monsters[i] = go.GetComponent<MonsterRig>();
        }
        var ground = New(root.transform, "Ground", Vector3.zero);
        ground.Box(Dust, P(0, -0.5f, 0), 80, 1, 80);
        ground.Save("DemoGround");

        var light = new GameObject("Key").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.rotation = Quaternion.Euler(48, -32, 0);
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.color = new Color(1f, 0.93f, 0.86f);
        light.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.58f, 0.66f);
        var cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.transform.SetParent(root.transform, false);
        cam.tag = "MainCamera";
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.32f, 0.24f);
        cam.transform.rotation = Quaternion.Euler(20, 0, 0);
        cam.transform.position = P(0.1f, 1f, 0) - cam.transform.forward * 12f;
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    [MenuItem("Tools/DeepColony/Rebuild Monster Assets")]
    public static void Generate()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Play Mode를 끝낸 뒤 실행하세요.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/03_Model", "Monsters");
        BuildPalette();
        MakeScene(new[] { Make(MonsterType.Nibbler), Make(MonsterType.Spitter), Make(MonsterType.Stomper), Make(MonsterType.Flapper) });
        AssetDatabase.SaveAssets();
    }
}

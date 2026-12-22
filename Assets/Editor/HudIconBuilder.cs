using System.IO;
using System.Linq;
using DeepColony.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// HUD에 쓰는 건물·메카 그림을 실제 모델에서 찍는다. 모델을 바꾸면 메뉴를 다시 실행한다
public static class HudIconBuilder
{
    const string Folder = "Assets/03_Sprite/Hud/";
    const string ScenePath = "Assets/00_Scene/BuildingDemo.unity";
    const string MechFolder = "Assets/03_Model/ColonyMechs/";
    const int Size = 256, Layer = 31;
    // 그림이 작게 줄어도 외곽선이 보이는 굵기
    const int Ink = 8;

    [MenuItem("Tools/DeepColony/Rebuild HUD Icons")]
    public static void Rebuild()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string before = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.OpenScene(ScenePath);
        // 안개가 배경에 섞이면 투명한 자리가 남지 않는다
        RenderSettings.fog = false;

        var demo = Object.FindFirstObjectByType<BuildingDemo>();
        var all = demo.GetComponentsInChildren<Transform>();
        foreach (var name in new[] { "Gun1", "Solar1", "Battery1", "Relay1", "Cooler1", "Radar1", "RepairBay1", "Depot1", "LandingPad1", "Miner" })
            Shoot(name.TrimEnd('1'), 25f, all.First(t => t.name == name).gameObject);
        // 본부 지붕은 태양광 패널과 같은 모델이라 건물에 딸린 것은 거른다
        Shoot("Hq", 25f, all.Where(t => (t.name == demo.art.hq.name + "(Clone)" || t.name == demo.art.hqRoof.name + "(Clone)") && t.parent.name == "Surface").Select(t => t.gameObject).ToArray());
        foreach (var name in new[] { "Kestrel", "Bastion", "Cinder" })
        {
            var mech = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MechFolder + name + ".prefab"));
            Shoot(name, 205f, mech);
            Object.DestroyImmediate(mech);
        }

        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(Folder, "*.png"))
        {
            var import = (TextureImporter)AssetImporter.GetAtPath(path);
            import.mipmapEnabled = false;
            import.alphaIsTransparency = true;
            import.npotScale = TextureImporterNPOTScale.None;
            import.wrapMode = path.EndsWith("hazard.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            // 압축하면 가는 외곽선과 단색 면에 얼룩이 생긴다
            import.textureCompression = TextureImporterCompression.Uncompressed;
            import.maxTextureSize = 128;
            import.SaveAndReimport();
        }
        if (!string.IsNullOrEmpty(before)) EditorSceneManager.OpenScene(before);
    }

    static void Shoot(string name, float yaw, params GameObject[] targets)
    {
        var renderers = targets.SelectMany(t => t.GetComponentsInChildren<MeshRenderer>()).Where(r => r.enabled).ToArray();
        var bounds = renderers[0].bounds;
        foreach (var r in renderers)
        {
            bounds.Encapsulate(r.bounds);
            r.gameObject.layer = Layer;
        }

        var cam = new GameObject("IconCamera").AddComponent<Camera>();
        var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 8);
        cam.transform.rotation = Quaternion.Euler(32f, yaw, 0f);
        cam.transform.position = bounds.center - cam.transform.forward * 60f;
        cam.orthographic = true;
        cam.orthographicSize = 1f;
        cam.farClipPlane = 200f;
        cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        // HDR 중간 버퍼에는 알파가 없다
        cam.allowHDR = false;
        Frame(cam, bounds);
        cam.targetTexture = target;
        cam.Render();

        RenderTexture.active = target;
        var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(cam.gameObject);
        foreach (var r in renderers) r.gameObject.layer = 0;

        image.SetPixels32(Outline(image.GetPixels32()));
        File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
        Object.DestroyImmediate(image);
    }

    static void Frame(Camera cam, Bounds b)
    {
        Vector2 min = Vector2.one * float.MaxValue, max = -min;
        for (int i = 0; i < 8; i++)
        {
            var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
            Vector2 p = cam.transform.InverseTransformPoint(corner);
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        cam.transform.position += cam.transform.TransformVector((min + max) / 2f);
        cam.orthographicSize = Mathf.Max(max.x - min.x, max.y - min.y) / 2f / (1f - 2f * (Ink + 1f) / Size);
    }

    static Color32[] Outline(Color32[] source)
    {
        var result = new Color32[source.Length];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float near = Ink + 1f;
            for (int j = Mathf.Max(0, y - Ink); j <= Mathf.Min(Size - 1, y + Ink); j++)
            for (int i = Mathf.Max(0, x - Ink); i <= Mathf.Min(Size - 1, x + Ink); i++)
                if (source[j * Size + i].a > 127) near = Mathf.Min(near, Mathf.Sqrt((i - x) * (i - x) + (j - y) * (j - y)));
            var body = source[y * Size + x];
            var c = Color32.Lerp(new Color32(18, 20, 28, 255), body, body.a / 255f);
            c.a = (byte)Mathf.Max(body.a, 255f * Mathf.Clamp01(Ink + 0.5f - near));
            result[y * Size + x] = c;
        }
        return result;
    }
}

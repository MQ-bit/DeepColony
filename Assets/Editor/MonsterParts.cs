using UnityEditor;
using UnityEngine;

// 몬스터가 함께 쓰는 색과 재질, 눈·산성 주머니·다리
public static class MonsterParts
{
    public const string Folder = "Assets/03_Model/Monsters/";

    // Ink, Bone, White, Black, Dust는 메카 팔레트와 같은 색이다.
    // 모두 같은 배색을 쓴다: 등딱지는 Shell·Plate, 몸과 팔은 Skin, 뒤로 물러나 보여야 할 다리는 Shade.
    // 스피터만 한눈에 구분되도록 Lilac·LilacShade를 쓴다
    public const int Ink = 0, Skin = 1, Shade = 2, Shell = 3, Plate = 4, Bone = 5, White = 6, Belly = 7, Mouth = 8, Tongue = 9, Acid = 10, Dust = 11, Black = 12, Lilac = 13, LilacShade = 14;
    public static readonly string[] Colors =
    {
        "202938", "C27FA6", "85507F", "4B3880", "8F72C4", "D8D8CB", "F5F0D7", "E3BBA6", "3B1B33", "E0606C", "B4E84A", "B86440", "111720", "A9A0DC", "6F66A8"
    };

    public static Material paint;
    public static readonly int[] Sides = { -1, 1 };

    public static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
    public static Quaternion R(float x = 0, float y = 0, float z = 0) => Quaternion.Euler(x, y, z);
    public static MeshPart New(Transform parent, string name, Vector3 at) => new MeshPart(parent, name, at, Folder, Colors.Length, paint);

    // 메카의 눈과 같은 원판 구조. 위에서 내려다보는 게임 화면에서도 보이게 살짝 들어 올린다
    public static void Eye(MeshPart eyes, float x, float y, float r, Vector2 look, float pupil = 0.44f)
    {
        var q = R(-16, Mathf.Sign(x) * 7);
        Vector3 At(float u, float v, float depth) => P(x, y, 0) + q * (P(u, v, depth) * r);
        eyes.Tube(Black, At(0, 0, -0.5f), At(0, 0, 0.2f), r * 1.13f, -1, 12);
        eyes.Tube(White, At(0, 0, 0.2f), At(0, 0, 0.52f), r, r * 0.84f, 12);
        eyes.Tube(Black, At(look.x, look.y, 0.5f), At(look.x, look.y, 0.6f), r * pupil);
        eyes.Tube(White, At(look.x - 0.14f, look.y + 0.18f, 0.58f), At(look.x - 0.14f, look.y + 0.18f, 0.66f), r * 0.15f, -1, 8);
    }

    // 옆구리의 산성 주머니. 메카의 바퀴 축·귀 원판과 같은 모양이다
    public static void Gland(MeshPart part, int side, Vector3 at, float r)
    {
        part.Tube(Ink, at, at + P(side * r * 0.7f, 0, 0), r);
        part.Tube(Acid, at + P(side * r * 0.7f, 0, 0), at + P(side * r, 0, 0), r * 0.72f, r * 0.56f);
    }

    // 다리 메시는 하나만 만들고 나머지는 같은 메시를 놓는다
    public static Transform[] Legs(Transform pivot, MeshPart leg, string mesh, params Vector3[] feet)
    {
        var legs = new Transform[feet.Length];
        leg.Save(mesh);
        legs[0] = leg.t;
        for (int i = 0; i < legs.Length; i++)
        {
            if (i > 0) legs[i] = Object.Instantiate(legs[0], pivot);
            legs[i].name = "Leg" + i;
            legs[i].localPosition = feet[i];
        }
        return legs;
    }

    public static void BuildPalette()
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Skin.asset");
        bool create = texture == null || texture.width != Colors.Length;
        if (create) texture = new Texture2D(Colors.Length, 1, TextureFormat.RGBA32, false) { name = "Skin" };
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < Colors.Length; i++)
        {
            ColorUtility.TryParseHtmlString("#" + Colors[i], out var c);
            texture.SetPixel(i, 0, c);
        }
        texture.Apply();
        if (create) AssetDatabase.CreateAsset(texture, Folder + "Skin.asset");
        else EditorUtility.SetDirty(texture);
        paint = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Skin.mat");
        if (paint == null)
        {
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(paint, Folder + "Skin.mat");
        }
        paint.SetTexture("_BaseMap", texture);
        paint.SetColor("_BaseColor", Color.white);
        paint.SetFloat("_Smoothness", 0.32f);
        paint.SetFloat("_Metallic", 0.11f);
        EditorUtility.SetDirty(paint);
    }
}

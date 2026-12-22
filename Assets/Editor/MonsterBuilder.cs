using DeepColony.Core;
using DeepColony.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Part = ColonyMechBuilder.Part;

// 몬스터 프리팹 생성기. 로컬 +Z가 정면이고 발바닥이 y=0이다.
public static class MonsterBuilder
{
    public const string Folder = "Assets/03_Model/Monsters/";
    public const string PrefabFolder = "Assets/02_Prefab/Ingame/";
    const string ScenePath = "Assets/00_Scene/MonsterDemo.unity";

    // Ink, Bone, White, Black, Dust는 메카 팔레트와 같은 색이다.
    // 모두 같은 배색을 쓴다: 등딱지는 Shell·Plate, 몸과 팔은 Skin, 뒤로 물러나 보여야 할 다리는 Shade.
    // 스피터만 한눈에 구분되도록 Lilac·LilacShade를 쓴다
    const int Ink = 0, Skin = 1, Shade = 2, Shell = 3, Plate = 4, Bone = 5, White = 6, Belly = 7, Mouth = 8, Tongue = 9, Acid = 10, Dust = 11, Black = 12, Lilac = 13, LilacShade = 14;
    static readonly string[] Colors =
    {
        "202938", "C27FA6", "85507F", "4B3880", "8F72C4", "D8D8CB", "F5F0D7", "E3BBA6", "3B1B33", "E0606C", "B4E84A", "B86440", "111720", "A9A0DC", "6F66A8"
    };

    static Material paint;
    static readonly int[] Sides = { -1, 1 };

    static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
    static Quaternion R(float x = 0, float y = 0, float z = 0) => Quaternion.Euler(x, y, z);
    static Part New(Transform parent, string name, Vector3 at) => new Part(parent, name, at, Folder, Colors.Length, paint);

    // 메카의 눈과 같은 원판 구조. 위에서 내려다보는 게임 화면에서도 보이게 살짝 들어 올린다
    static void Eye(Part eyes, float x, float y, float r, Vector2 look, float pupil = 0.44f)
    {
        var q = R(-16, Mathf.Sign(x) * 7);
        Vector3 At(float u, float v, float depth) => P(x, y, 0) + q * (P(u, v, depth) * r);
        eyes.Tube(Black, At(0, 0, -0.5f), At(0, 0, 0.2f), r * 1.13f, -1, 12);
        eyes.Tube(White, At(0, 0, 0.2f), At(0, 0, 0.52f), r, r * 0.84f, 12);
        eyes.Tube(Black, At(look.x, look.y, 0.5f), At(look.x, look.y, 0.6f), r * pupil);
        eyes.Tube(White, At(look.x - 0.14f, look.y + 0.18f, 0.58f), At(look.x - 0.14f, look.y + 0.18f, 0.66f), r * 0.15f, -1, 8);
    }

    // 옆구리의 산성 주머니. 메카의 바퀴 축·귀 원판과 같은 모양이다
    static void Gland(Part part, int side, Vector3 at, float r)
    {
        part.Tube(Ink, at, at + P(side * r * 0.7f, 0, 0), r);
        part.Tube(Acid, at + P(side * r * 0.7f, 0, 0), at + P(side * r, 0, 0), r * 0.72f, r * 0.56f);
    }

    // 다리 메시는 하나만 만들고 나머지는 같은 메시를 놓는다
    static Transform[] Legs(Transform pivot, Part leg, string mesh, params Vector3[] feet)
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

    // 작고 빠른 떼. 머리가 몸만 하고 늘 신이 나 있다
    static void Nibbler(MonsterRig rig)
    {
        rig.height = 0.92f;
        var body = New(rig.pivot, "Body", P(0, 0.44f, -0.04f));
        body.Soft(Skin, P(0, -0.03f, -0.04f), 0.5f, 0.4f, 0.74f);
        body.Soft(Belly, P(0, -0.19f, 0f), 0.34f, 0.12f, 0.6f);
        for (int i = 0; i < 3; i++)
            body.Soft(i == 1 ? Plate : Shell, P(0, 0.12f - i * 0.03f, 0.1f - i * 0.2f), 0.58f - i * 0.06f, 0.3f, 0.25f, R(12));
        for (int i = 0; i < 2; i++) body.Taper(Bone, P(0, 0.22f, -0.04f - i * 0.22f), P(0, 0.46f - i * 0.08f, -0.2f - i * 0.24f), 0.065f);
        body.Taper(Skin, P(0, 0f, -0.36f), P(0, 0.32f, -0.8f), 0.12f, 0, P(0, -0.09f, -0.04f));
        foreach (int s in Sides) Gland(body, s, P(s * 0.25f, 0.1f, -0.1f), 0.065f);

        var head = New(body.t, "Head", P(0, 0.17f, 0.36f));
        head.Soft(Skin, P(0, 0.03f, 0.04f), 0.68f, 0.42f, 0.54f);
        head.Soft(Shell, P(0, 0.17f, -0.04f), 0.74f, 0.34f, 0.56f);
        head.Soft(Plate, P(0, 0.335f, -0.05f), 0.24f, 0.07f, 0.46f);
        head.Soft(Mouth, P(0, -0.12f, 0.2f), 0.5f, 0.14f, 0.24f);
        foreach (int s in Sides)
        {
            head.Taper(Plate, P(s * 0.24f, 0.24f, -0.12f), P(s * 0.48f, 0.56f, -0.42f), 0.115f, 0, P(s * 0.05f, 0.04f, 0));
            head.Taper(Bone, P(s * 0.13f, -0.1f, 0.33f), P(s * 0.12f, -0.27f, 0.37f), 0.05f);
            head.Soft(Shell, P(s * 0.175f, 0.325f, 0.25f), 0.36f, 0.13f, 0.38f, R(-4, 0, s * 20));
        }
        var eyes = New(head.t, "Eyes", P(0, 0.17f, 0.31f));
        Eye(eyes, -0.165f, 0, 0.155f, new Vector2(0.26f, -0.05f));
        Eye(eyes, 0.165f, 0, 0.155f, new Vector2(-0.26f, -0.05f));

        var jaw = New(head.t, "Jaw", P(0, -0.13f, 0.02f));
        jaw.Soft(Skin, P(0, -0.07f, 0.16f), 0.54f, 0.14f, 0.46f);
        jaw.Soft(Tongue, P(0, 0.01f, 0.2f), 0.24f, 0.05f, 0.34f, R(-6));
        foreach (int s in Sides) jaw.Taper(Bone, P(s * 0.2f, -0.02f, 0.33f), P(s * 0.22f, 0.15f, 0.38f), 0.055f);

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = New(body.t, "Arm" + i, P(s * 0.26f, 0.0f, 0.18f));
            arm.Taper(Skin, P(0, 0, 0), P(s * 0.18f, 0.15f, 0.1f), 0.07f, 0.06f);
            arm.Tube(Ink, P(s * 0.14f, 0.17f, 0.1f), P(s * 0.23f, 0.17f, 0.1f), 0.075f);
            arm.Taper(Bone, P(s * 0.185f, 0.19f, 0.1f), P(s * 0.19f, -0.12f, 0.48f), 0.07f, 0, P(0, 0.09f, 0.05f));
            rig.arms[i] = arm.t;
            arm.Save("NibblerArm" + i);
        }
        var leg = New(rig.pivot, "Leg", Vector3.zero);
        leg.Taper(Shade, P(0, 0.05f, 0), P(0, 0.4f, 0), 0.07f, 0.1f);
        leg.Soft(Shell, P(0, 0.07f, 0.03f), 0.19f, 0.14f, 0.25f);
        foreach (int s in Sides) leg.Soft(Bone, P(s * 0.045f, 0.045f, 0.16f), 0.065f, 0.08f, 0.06f);
        rig.legs = Legs(rig.pivot, leg, "NibblerLeg", P(-0.21f, 0, 0.16f), P(0.21f, 0, 0.16f), P(-0.23f, 0, -0.26f), P(0.23f, 0, -0.26f));
        Finish(rig, body, head, jaw, eyes, P(0, -0.04f, 0.42f));
    }

    // 볼에 산을 머금은 저격수. 늘 졸린 눈이다
    static void Spitter(MonsterRig rig)
    {
        rig.height = 1.62f;
        var body = New(rig.pivot, "Body", P(0, 0.62f, 0));
        body.Soft(Lilac, P(0, 0.02f, 0.01f), 0.74f, 0.92f, 0.66f);
        body.Soft(Lilac, P(0, -0.13f, 0.03f), 0.86f, 0.66f, 0.76f);
        body.Soft(Shell, P(0, 0.05f, -0.18f), 0.84f, 0.86f, 0.5f);
        for (int i = 0; i < 3; i++)
        {
            body.Soft(Belly, P(0, 0.17f - i * 0.18f, i == 0 ? 0.335f : 0.38f), 0.46f - (i == 2 ? 0.06f : 0), 0.16f, 0.12f);
            body.Taper(Bone, P(0, 0.34f - i * 0.24f, -0.34f), P(0, 0.52f - i * 0.3f, -0.7f - (i == 1 ? 0.07f : 0)), 0.085f);
        }
        body.Taper(Lilac, P(0, 0.3f, -0.02f), P(0, 0.7f, 0.08f), 0.25f, 0.2f);
        body.Tube(Ink, P(0, 0.4f, 0f), P(0, 0.46f, 0.015f), 0.265f);
        body.Taper(Lilac, P(0, -0.26f, -0.2f), P(0, -0.26f, -1.05f), 0.22f, 0, P(0, -0.08f, 0));
        foreach (int s in Sides)
        {
            body.Soft(Acid, P(s * 0.42f, 0.04f, -0.04f), 0.27f, 0.42f, 0.27f);
            body.Y(Ink, s * 0.42f, 0.015f, -0.04f, 0.05f, 0.152f);
        }

        var head = New(body.t, "Head", P(0, 0.72f, 0.1f));
        for (int i = -2; i <= 2; i++)
        {
            float a = i * 34f * Mathf.Deg2Rad;
            head.Taper(i % 2 == 0 ? Plate : Shell, P(Mathf.Sin(a) * 0.2f, 0.14f + Mathf.Cos(a) * 0.1f, -0.16f), P(Mathf.Sin(a) * 0.68f, 0.14f + Mathf.Cos(a) * 0.62f, -0.48f), 0.15f);
        }
        head.Soft(Lilac, P(0, 0.03f, 0.02f), 0.68f, 0.46f, 0.6f);
        head.Soft(Shell, P(0, 0.18f, -0.07f), 0.74f, 0.34f, 0.58f);
        foreach (int s in Sides)
        {
            head.Soft(Acid, P(s * 0.29f, -0.09f, 0.17f), 0.22f, 0.22f, 0.28f);
            head.Soft(Plate, P(s * 0.18f, 0.29f, 0.27f), 0.37f, 0.2f, 0.42f, R(-2, 0, s * -10));
        }
        var eyes = New(head.t, "Eyes", P(0, 0.19f, 0.34f));
        Eye(eyes, -0.175f, 0, 0.155f, new Vector2(0.12f, -0.2f));
        Eye(eyes, 0.175f, 0, 0.155f, new Vector2(-0.12f, -0.2f));

        var snout = New(head.t, "Jaw", P(0, -0.06f, 0.28f));
        snout.Taper(Lilac, P(0, 0, -0.06f), P(0, 0, 0.24f), 0.17f, 0.125f);
        snout.Z(Plate, 0, 0, 0.22f, 0.1f, 0.135f, 0.16f);
        snout.Z(Mouth, 0, 0, 0.32f, 0.012f, 0.115f);
        snout.Tube(Acid, P(0.03f, -0.09f, 0.32f), P(0.03f, -0.24f, 0.33f), 0.022f, 0.045f, 8);

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = New(body.t, "Arm" + i, P(s * 0.35f, 0.28f, 0.1f));
            arm.Taper(Lilac, P(0, 0, 0), P(s * 0.2f, -0.18f, 0.16f), 0.09f, 0.07f);
            arm.Soft(Shell, P(s * 0.21f, -0.19f, 0.18f), 0.18f, 0.15f, 0.16f);
            foreach (int f in Sides) arm.Taper(Bone, P(s * 0.21f + f * 0.05f, -0.21f, 0.23f), P(s * 0.21f + f * 0.08f, -0.32f, 0.38f), 0.045f);
            rig.arms[i] = arm.t;
            arm.Save("SpitterArm" + i);
        }
        var leg = New(rig.pivot, "Leg", Vector3.zero);
        leg.Taper(LilacShade, P(0, 0.08f, 0), P(0, 0.45f, -0.02f), 0.13f, 0.16f);
        leg.Soft(Shell, P(0, 0.09f, 0.06f), 0.3f, 0.18f, 0.4f);
        for (int k = -1; k <= 1; k++) leg.Soft(Bone, P(k * 0.088f, 0.055f, 0.27f), 0.07f, 0.1f, 0.08f);
        rig.legs = Legs(rig.pivot, leg, "SpitterLeg", P(-0.24f, 0, 0.04f), P(0.24f, 0, 0.04f));
        Finish(rig, body, head, snout, eyes, P(0, -0.06f, 0.62f));
    }

    // 걸어 다니는 바위. 눈 크기가 짝짝이고 주먹이 머리만 하다
    static void Stomper(MonsterRig rig)
    {
        rig.height = 2.25f;
        var body = New(rig.pivot, "Body", P(0, 1.15f, -0.1f));
        body.Soft(Skin, P(0, -0.05f, 0), 1.6f, 1.16f, 2.1f);
        body.Soft(Belly, P(0, -0.6f, 0.05f), 1.05f, 0.18f, 1.6f);
        body.Soft(Shell, P(0, 0.2f, -0.72f), 1.56f, 1.04f, 0.78f, R(-16));
        body.Soft(Plate, P(0, 0.33f, -0.17f), 1.84f, 1.16f, 0.66f);
        body.Soft(Shell, P(0, 0.33f, 0.42f), 1.72f, 1.06f, 0.62f, R(12));
        foreach (int s in Sides)
        {
            for (int i = 0; i < 3; i++)
            {
                float up = i == 1 ? 0.12f : 0;
                var root = P(s * 0.46f, 0.74f + up - (i == 2 ? 0.1f : 0), 0.38f - i * 0.56f);
                body.Taper(Bone, root, P(s * 0.68f, 1.22f + up, 0.12f - i * 0.62f), 0.17f, 0, P(s * 0.05f, 0, 0.04f));
            }
            Gland(body, s, P(s * 0.88f, 0.26f, -0.17f), 0.17f);
            Gland(body, s, P(s * 0.74f, 0.1f, -0.74f), 0.13f);
        }
        body.Taper(Skin, P(0, 0, -0.95f), P(0, -0.35f, -1.8f), 0.27f, 0, P(0, 0.12f, 0));
        body.Soft(Bone, P(0, -0.35f, -1.78f), 0.32f, 0.3f, 0.36f);

        var head = New(body.t, "Head", P(0, 0, 1.02f));
        head.Soft(Skin, P(0, 0, 0.1f), 1.12f, 0.78f, 0.9f);
        head.Soft(Shell, P(0, 0.24f, 0f), 1.22f, 0.56f, 0.92f);
        head.Soft(Mouth, P(0, -0.22f, 0.34f), 0.86f, 0.22f, 0.42f);
        head.Tube(Ink, P(0, 0.44f, 0.24f), P(0, 0.56f, 0.28f), 0.225f, 0.21f);
        head.Taper(Bone, P(0, 0.5f, 0.26f), P(0, 1.06f, 0.62f), 0.17f, 0, P(0, -0.02f, 0.09f));
        foreach (int s in Sides) head.Soft(Plate, P(s * 0.27f, 0.35f, 0.49f), 0.52f, 0.18f, 0.46f, R(-3, 0, s * -13));
        var eyes = New(head.t, "Eyes", P(0, 0.12f, 0.58f));
        Eye(eyes, -0.25f, 0.02f, 0.2f, new Vector2(0.2f, 0.1f), 0.32f);
        Eye(eyes, 0.25f, 0f, 0.15f, new Vector2(0.15f, -0.2f), 0.4f);

        var jaw = New(head.t, "Jaw", P(0, -0.24f, 0.1f));
        jaw.Soft(Skin, P(0, -0.12f, 0.28f), 1.04f, 0.3f, 0.86f);
        foreach (int s in Sides)
        {
            jaw.Taper(Bone, P(s * 0.4f, -0.02f, 0.58f), P(s * 0.52f, 0.5f, 0.7f), 0.13f, 0, P(s * 0.05f, 0, 0.05f));
            jaw.Taper(Bone, P(s * 0.13f, -0.02f, 0.64f), P(s * 0.13f, 0.18f, 0.69f), 0.08f);
        }

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = New(body.t, "Arm" + i, P(s * 0.86f, -0.02f, 0.68f));
            arm.Soft(Shell, P(s * 0.05f, 0.06f, 0), 0.6f, 0.52f, 0.6f);
            arm.Taper(Skin, P(0, 0, 0), P(s * 0.3f, -0.5f, 0.42f), 0.22f, 0.2f);
            arm.Tube(Ink, P(s * 0.16f, -0.26f, 0.22f), P(s * 0.2f, -0.33f, 0.28f), 0.245f);
            arm.Tube(Bone, P(s * 0.2f, -0.33f, 0.28f), P(s * 0.26f, -0.43f, 0.36f), 0.275f);
            arm.Soft(Plate, P(s * 0.3f, -0.62f, 0.5f), 0.7f, 0.6f, 0.68f);
            for (int k = -1; k <= 1; k++) arm.Soft(Bone, P(s * 0.3f + k * 0.2f, -0.62f, 0.85f), 0.165f, 0.24f, 0.14f);
            rig.arms[i] = arm.t;
            arm.Save("StomperArm" + i);
        }
        var leg = New(rig.pivot, "Leg", Vector3.zero);
        leg.Taper(Shade, P(0, 0.14f, 0), P(0, 0.8f, 0), 0.26f, 0.33f);
        leg.Soft(Shade, P(0, 0.8f, 0), 0.64f, 0.56f, 0.68f);
        leg.Tube(Ink, P(0, 0.34f, 0), P(0, 0.42f, 0), 0.31f);
        leg.Soft(Shell, P(0, 0.17f, 0.04f), 0.68f, 0.34f, 0.74f);
        for (int k = -1; k <= 1; k++) leg.Soft(Bone, P(k * 0.2f, 0.11f, 0.41f), 0.16f, 0.18f, 0.12f);
        rig.legs = Legs(rig.pivot, leg, "StomperLeg", P(-0.5f, 0, 0.22f), P(0.5f, 0, 0.22f), P(-0.55f, 0, -0.72f), P(0.55f, 0, -0.72f));
        Finish(rig, body, head, jaw, eyes, P(0, -0.1f, 0.7f));
    }

    // 통통한 박쥐 용. 위에서 내려다보는 화면에서 알아보게 날개를 몸보다 훨씬 크게 편다
    static void Flapper(MonsterRig rig)
    {
        rig.height = 1.62f;
        var body = New(rig.pivot, "Body", P(0, 2f, 0));
        body.Soft(Skin, P(0, 0, 0), 0.74f, 0.66f, 0.92f);
        body.Soft(Belly, P(0, -0.2f, 0.06f), 0.52f, 0.3f, 0.7f);
        for (int i = 0; i < 3; i++)
        {
            body.Soft(i == 1 ? Plate : Shell, P(0, 0.17f - i * 0.03f, 0.2f - i * 0.25f), 0.72f - i * 0.07f, 0.42f, 0.32f, R(8));
            body.Taper(Bone, P(0, 0.33f - i * 0.04f, 0.14f - i * 0.25f), P(0, 0.56f - i * 0.07f, -0.04f - i * 0.27f), 0.07f);
        }
        // 꼬리는 아래로 말렸다가 앞을 겨눈다
        body.Taper(Skin, P(0, -0.02f, -0.36f), P(0, -0.3f, -0.98f), 0.2f, 0.13f, P(0, 0.08f, -0.04f));
        body.Taper(Skin, P(0, -0.28f, -0.96f), P(0, -0.6f, -0.62f), 0.135f, 0.08f, P(0, -0.09f, -0.09f));
        body.Tube(Ink, P(0, -0.57f, -0.68f), P(0, -0.6f, -0.61f), 0.105f);
        body.Taper(Bone, P(0, -0.6f, -0.62f), P(0, -0.6f, -0.24f), 0.1f, 0, P(0, -0.03f, 0));
        foreach (int s in Sides)
        {
            body.Taper(Shade, P(s * 0.17f, -0.22f, 0f), P(s * 0.2f, -0.42f, -0.1f), 0.08f, 0.07f);
            foreach (int f in Sides) body.Taper(Bone, P(s * 0.2f + f * 0.035f, -0.4f, -0.09f), P(s * 0.2f + f * 0.05f, -0.53f, -0.02f), 0.035f);
        }

        var head = New(body.t, "Head", P(0, 0.1f, 0.5f));
        head.Soft(Skin, P(0, 0, 0.06f), 0.66f, 0.46f, 0.54f);
        head.Soft(Shell, P(0, 0.15f, -0.02f), 0.72f, 0.34f, 0.56f);
        head.Soft(Mouth, P(0, -0.13f, 0.22f), 0.46f, 0.14f, 0.24f);
        foreach (int s in Sides)
        {
            head.Taper(Plate, P(s * 0.23f, 0.22f, -0.1f), P(s * 0.42f, 0.5f, -0.5f), 0.12f, 0, P(s * 0.05f, 0.05f, 0));
            head.Taper(Bone, P(s * 0.12f, -0.12f, 0.33f), P(s * 0.11f, -0.29f, 0.36f), 0.05f);
            head.Soft(Plate, P(s * 0.175f, 0.3f, 0.25f), 0.35f, 0.13f, 0.36f, R(-4, 0, s * 16));
        }
        var eyes = New(head.t, "Eyes", P(0, 0.14f, 0.3f));
        Eye(eyes, -0.165f, 0, 0.155f, new Vector2(0.2f, -0.16f));
        Eye(eyes, 0.165f, 0, 0.155f, new Vector2(-0.2f, -0.16f));

        var jaw = New(head.t, "Jaw", P(0, -0.14f, 0.04f));
        jaw.Soft(Skin, P(0, -0.06f, 0.15f), 0.48f, 0.13f, 0.42f);
        jaw.Soft(Tongue, P(0, 0.01f, 0.18f), 0.22f, 0.05f, 0.3f, R(-6));

        rig.arms = new Transform[2];
        rig.legs = new Transform[0];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var wing = New(body.t, "Wing" + i, P(s * 0.28f, 0.16f, 0.06f));
            var wrist = P(s * 0.62f, 0.2f, 0.2f);
            wing.Taper(Shell, P(0, 0, 0), wrist, 0.13f, 0.1f, P(0, 0.03f, 0.02f));
            wing.Tube(Ink, wrist * 0.8f, wrist * 0.94f, 0.125f);
            wing.Soft(Plate, wrist, 0.26f, 0.24f, 0.26f);
            wing.Taper(Bone, wrist, wrist + P(s * 0.05f, 0.1f, 0.34f), 0.07f);
            // 손가락뼈 사이마다 얇은 막을 한 장씩 겹친다
            var tips = new[] { P(s * 1.62f, 0.12f, -0.02f), P(s * 1.36f, 0f, -0.62f), P(s * 0.8f, -0.05f, -0.86f), P(s * 0.12f, -0.08f, -0.6f) };
            for (int k = 0; k < tips.Length; k++)
            {
                if (k < 3) wing.Taper(Shell, wrist, tips[k], 0.075f, 0.02f, P(0, 0.03f, 0));
                if (k == 0) continue;
                var end = (tips[k - 1] + tips[k]) / 2;
                var span = end - wrist;
                wing.Soft(k == 2 ? Plate : Skin, wrist + span * 0.47f, (tips[k] - tips[k - 1]).magnitude * 0.98f, 0.05f, span.magnitude * 1.02f, Quaternion.LookRotation(span));
            }
            rig.arms[i] = wing.t;
            wing.Save("FlapperWing" + i);
        }
        Finish(rig, body, head, jaw, eyes, P(0, -0.08f, 0.42f));
    }

    static void Finish(MonsterRig rig, Part body, Part head, Part jaw, Part eyes, Vector3 mouth)
    {
        body.Save(rig.kind + "Body");
        head.Save(rig.kind + "Head");
        jaw.Save(rig.kind + "Jaw");
        eyes.Save(rig.kind + "Eyes");
        (rig.body, rig.head, rig.jaw, rig.eyes) = (body.t, head.t, jaw.t, eyes.t);
        rig.mouth = new GameObject("Mouth").transform;
        rig.mouth.SetParent(rig.head, false);
        rig.mouth.localPosition = mouth;
    }

    static GameObject Make(MonsterType kind)
    {
        var root = new GameObject(kind.ToString());
        try
        {
            var rig = root.AddComponent<MonsterRig>();
            rig.kind = kind;
            rig.pivot = new GameObject("Pivot").transform;
            rig.pivot.SetParent(root.transform, false);
            if (kind == MonsterType.Nibbler) Nibbler(rig);
            else if (kind == MonsterType.Spitter) Spitter(rig);
            else if (kind == MonsterType.Stomper) Stomper(rig);
            else Flapper(rig);
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + kind + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void Palette()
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
        Palette();
        MakeScene(new[] { Make(MonsterType.Nibbler), Make(MonsterType.Spitter), Make(MonsterType.Stomper), Make(MonsterType.Flapper) });
        AssetDatabase.SaveAssets();
    }
}

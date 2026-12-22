using System.Collections.Generic;
using DeepColony.Core;
using DeepColony.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 몬스터 프리팹 생성기. 로컬 +Z가 정면이고 발바닥이 y=0이다.
// 외곽선은 면을 뒤집은 검은 껍질이라 새 셰이더가 필요 없다.
public static class MonsterBuilder
{
    public const string Folder = "Assets/03_Model/Monsters/";
    const string ScenePath = "Assets/00_Scene/MonsterDemo.unity";

    const int Ink = 0, Flesh = 1, Belly = 2, Shell = 3, Plate = 4, Bone = 5, White = 6, Mouth = 7, Tongue = 8, Acid = 9, Hide = 10, Moss = 11, Dust = 12;
    static readonly string[] Colors =
    {
        "150D1C", "B65C8E", "EDB59A", "56307D", "8450AE", "F6E7C4", "FFFDF4", "3D1026", "F0607A", "B8F03C", "8E4F86", "4C7F6D", "B86A42"
    };

    static Material paint;
    static readonly int[] Sides = { -1, 1 };

    static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

    // 가동부 하나 = 메시 하나
    sealed class Part
    {
        public readonly Transform t;
        readonly float line;
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public Part(Transform parent, string name, Vector3 at, float outline)
        {
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            line = outline;
        }

        // 격자(rows × cols, 열은 이어짐)를 면으로 잇는다. 감는 방향은 법선에 맞춰 고른다
        void Grid(int color, Vector3[] points, Vector3[] normals, int cols, bool outlined)
        {
            for (int shell = 0; shell < (outlined ? 2 : 1); shell++)
            {
                int start = v.Count;
                for (int i = 0; i < points.Length; i++)
                {
                    v.Add(points[i] + normals[i] * (shell * line));
                    n.Add(normals[i]);
                    uv.Add(new Vector2(((shell == 1 ? Ink : color) + 0.5f) / Colors.Length, 0.5f));
                }
                for (int i = 0; i + cols < points.Length; i += cols)
                for (int j = 0; j < cols; j++)
                {
                    int a = i + j, b = i + (j + 1) % cols;
                    Tri(start, points, normals, a, b, a + cols, shell == 1);
                    Tri(start, points, normals, b, b + cols, a + cols, shell == 1);
                }
            }
        }

        void Tri(int start, Vector3[] p, Vector3[] nor, int a, int b, int c, bool inside)
        {
            var cross = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
            if (cross.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(cross, nor[a] + nor[b] + nor[c]) > 0f == inside) (b, c) = (c, b);
            tris.Add(start + a); tris.Add(start + b); tris.Add(start + c);
        }

        public void Ball(int color, Vector3 at, Vector3 r, Vector3 euler = default, bool outlined = true, int cols = 12)
        {
            var q = Quaternion.Euler(euler);
            int rows = cols / 2 + 1;
            var p = new Vector3[rows * cols];
            var nor = new Vector3[p.Length];
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                float lat = Mathf.PI * i / (rows - 1), lon = 2f * Mathf.PI * j / cols;
                var d = P(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                p[i * cols + j] = at + q * Vector3.Scale(d, r);
                nor[i * cols + j] = q * P(d.x / r.x, d.y / r.y, d.z / r.z).normalized;
            }
            Grid(color, p, nor, cols, outlined);
        }

        /// <summary>a에서 b로 휘어 가는 뿔·팔·꼬리. bend는 가운데를 밀어내는 양이다.</summary>
        public void Horn(int color, Vector3 a, Vector3 b, float r0, float r1, Vector3 bend = default, bool outlined = true, int cols = 8)
        {
            const int rows = 6;
            var mid = (a + b) / 2f + bend * 2f;
            var p = new Vector3[rows * cols];
            var nor = new Vector3[p.Length];
            var side = Vector3.Cross(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            for (int i = 0; i < rows; i++)
            {
                float u = i / (rows - 1f);
                var c = Vector3.Lerp(Vector3.Lerp(a, mid, u), Vector3.Lerp(mid, b, u), u);
                var dir = Vector3.Lerp(mid - a, b - mid, u).normalized;
                var x = Vector3.ProjectOnPlane(side, dir).normalized;
                var y = Vector3.Cross(dir, x);
                float r = Mathf.Lerp(r0, r1, u);
                for (int j = 0; j < cols; j++)
                {
                    float w = 2f * Mathf.PI * j / cols;
                    var d = x * Mathf.Cos(w) + y * Mathf.Sin(w);
                    p[i * cols + j] = c + d * Mathf.Max(r, 0.002f);
                    nor[i * cols + j] = i == rows - 1 && r1 <= 0f ? dir : d;
                }
            }
            Grid(color, p, nor, cols, outlined);
        }

        public Transform Save(string name)
        {
            string path = Folder + name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = m == null;
            if (create) m = new Mesh { name = name };
            else m.Clear();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return t;
        }
    }

    static void Eye(Part eyes, float x, float y, float r, Vector2 look, float pupil = 0.42f)
    {
        eyes.Ball(White, P(x, y, 0f), P(r, r * 1.08f, r * 0.72f));
        var at = P(x + look.x * r, y + look.y * r, r * 0.52f);
        eyes.Ball(Ink, at, P(r * pupil, r * pupil * 1.15f, r * 0.3f), default, false, 10);
        eyes.Ball(White, at + P(-r * 0.14f, r * 0.2f, r * 0.24f), Vector3.one * (r * 0.13f), default, false, 6);
    }

    // 다리 메시는 하나만 만들고 나머지는 같은 메시를 놓는다
    static Transform[] Legs(Transform pivot, Part leg, string mesh, params Vector3[] feet)
    {
        var legs = new Transform[feet.Length];
        legs[0] = leg.Save(mesh);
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
        const float line = 0.024f;
        rig.height = 0.92f;
        var body = new Part(rig.pivot, "Body", P(0, 0.44f, -0.04f), line);
        body.Ball(Flesh, P(0, 0, -0.04f), P(0.28f, 0.24f, 0.38f));
        body.Ball(Belly, P(0, -0.06f, 0.03f), P(0.23f, 0.2f, 0.33f), default, false);
        body.Ball(Shell, P(0, 0.09f, -0.28f), P(0.24f, 0.18f, 0.2f), P(-20, 0, 0));
        body.Ball(Shell, P(0, 0.13f, -0.06f), P(0.27f, 0.19f, 0.2f));
        for (int i = 0; i < 2; i++) body.Horn(Bone, P(0, 0.26f, -0.02f - i * 0.22f), P(0, 0.48f - i * 0.08f, -0.18f - i * 0.24f), 0.06f, 0f);
        body.Horn(Flesh, P(0, 0.02f, -0.36f), P(0, 0.34f, -0.8f), 0.12f, 0f, P(0, -0.1f, -0.03f));
        foreach (int s in Sides) body.Ball(Acid, P(s * 0.2f, 0.2f, -0.12f), P(0.05f, 0.05f, 0.06f), default, false, 8);

        var head = new Part(body.t, "Head", P(0, 0.17f, 0.36f), line);
        head.Ball(Flesh, P(0, 0.06f, 0.05f), P(0.36f, 0.28f, 0.31f));
        head.Ball(Shell, P(0, 0.19f, -0.05f), P(0.37f, 0.22f, 0.3f), P(-14, 0, 0));
        head.Ball(Mouth, P(0, -0.09f, 0.17f), P(0.27f, 0.12f, 0.2f), default, false);
        foreach (int s in Sides)
        {
            head.Horn(Plate, P(s * 0.22f, 0.27f, -0.12f), P(s * 0.46f, 0.56f, -0.42f), 0.1f, 0f, P(s * 0.05f, 0.04f, 0));
            head.Horn(Bone, P(s * 0.13f, -0.06f, 0.32f), P(s * 0.12f, -0.24f, 0.37f), 0.045f, 0f, P(0, 0, 0.02f));
            head.Ball(Shell, P(s * 0.17f, 0.36f, 0.24f), P(0.18f, 0.06f, 0.1f), P(0, 0, s * 24));
        }
        var eyes = new Part(head.t, "Eyes", P(0, 0.19f, 0.25f), line);
        Eye(eyes, -0.155f, 0, 0.155f, new Vector2(0.28f, -0.05f));
        Eye(eyes, 0.155f, 0, 0.155f, new Vector2(-0.28f, -0.05f));

        var jaw = new Part(head.t, "Jaw", P(0, -0.11f, 0.02f), line);
        jaw.Ball(Flesh, P(0, -0.06f, 0.15f), P(0.27f, 0.09f, 0.24f));
        jaw.Ball(Tongue, P(0, 0.015f, 0.2f), P(0.13f, 0.04f, 0.19f), P(-6, 0, 0), false, 10);
        foreach (int s in Sides) jaw.Horn(Bone, P(s * 0.17f, -0.02f, 0.3f), P(s * 0.19f, 0.16f, 0.35f), 0.05f, 0f);

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = new Part(body.t, "Arm" + i, P(s * 0.24f, 0.02f, 0.18f), line);
            arm.Horn(Flesh, P(0, 0, 0), P(s * 0.16f, 0.15f, 0.1f), 0.07f, 0.055f);
            arm.Horn(Bone, P(s * 0.16f, 0.17f, 0.08f), P(s * 0.17f, -0.12f, 0.46f), 0.065f, 0f, P(0, 0.09f, 0.05f));
            rig.arms[i] = arm.Save("NibblerArm" + i);
        }
        var leg = new Part(rig.pivot, "Leg", Vector3.zero, line);
        leg.Horn(Flesh, P(0, 0.05f, 0), P(0, 0.4f, 0), 0.07f, 0.09f);
        leg.Ball(Shell, P(0, 0.06f, 0.04f), P(0.1f, 0.06f, 0.14f), default, true, 10);
        rig.legs = Legs(rig.pivot, leg, "NibblerLeg", P(-0.21f, 0, 0.16f), P(0.21f, 0, 0.16f), P(-0.23f, 0, -0.26f), P(0.23f, 0, -0.26f));
        Finish(rig, body, head, jaw, eyes, P(0, -0.04f, 0.42f));
    }

    // 볼에 산을 머금은 저격수. 늘 졸린 눈이다
    static void Spitter(MonsterRig rig)
    {
        const float line = 0.028f;
        rig.height = 1.62f;
        var body = new Part(rig.pivot, "Body", P(0, 0.62f, 0), line);
        body.Ball(Moss, P(0, 0, 0), P(0.38f, 0.46f, 0.38f));
        body.Ball(Belly, P(0, -0.03f, 0.08f), P(0.3f, 0.39f, 0.34f), default, false);
        body.Ball(Shell, P(0, 0.06f, -0.13f), P(0.37f, 0.44f, 0.31f));
        for (int i = 0; i < 3; i++) body.Horn(Bone, P(0, 0.36f - i * 0.24f, -0.34f - (i == 1 ? 0.06f : 0)), P(0, 0.52f - i * 0.3f, -0.68f - (i == 1 ? 0.08f : 0)), 0.075f, 0f);
        body.Horn(Moss, P(0, 0.3f, -0.02f), P(0, 0.7f, 0.08f), 0.24f, 0.2f);
        body.Horn(Moss, P(0, -0.26f, -0.2f), P(0, -0.28f, -1.05f), 0.22f, 0f, P(0, -0.08f, 0));
        foreach (int s in Sides) body.Ball(Acid, P(s * 0.33f, 0.14f, 0.04f), P(0.1f, 0.14f, 0.12f), default, true, 10);

        var head = new Part(body.t, "Head", P(0, 0.72f, 0.1f), line);
        for (int i = -2; i <= 2; i++)
        {
            float a = i * 34f * Mathf.Deg2Rad;
            head.Horn(i % 2 == 0 ? Plate : Shell, P(Mathf.Sin(a) * 0.2f, 0.16f + Mathf.Cos(a) * 0.1f, -0.16f),
                P(Mathf.Sin(a) * 0.68f, 0.14f + Mathf.Cos(a) * 0.62f, -0.5f), 0.14f, 0f, P(0, 0.03f, 0.05f));
        }
        head.Ball(Moss, P(0, 0.06f, 0.02f), P(0.36f, 0.3f, 0.33f));
        head.Ball(Shell, P(0, 0.2f, -0.1f), P(0.38f, 0.23f, 0.32f), P(-16, 0, 0));
        foreach (int s in Sides)
        {
            head.Ball(Acid, P(s * 0.26f, -0.07f, 0.17f), P(0.15f, 0.13f, 0.15f), default, true, 10);
            head.Ball(Plate, P(s * 0.17f, 0.31f, 0.26f), P(0.18f, 0.1f, 0.14f), P(0, 0, s * -10));
        }
        var eyes = new Part(head.t, "Eyes", P(0, 0.2f, 0.27f), line);
        Eye(eyes, -0.165f, 0, 0.15f, new Vector2(0.12f, -0.22f));
        Eye(eyes, 0.165f, 0, 0.15f, new Vector2(-0.12f, -0.22f));

        var snout = new Part(head.t, "Jaw", P(0, -0.04f, 0.26f), line);
        snout.Horn(Moss, P(0, 0, -0.06f), P(0, -0.01f, 0.26f), 0.17f, 0.11f);
        snout.Ball(Plate, P(0, -0.01f, 0.27f), P(0.15f, 0.15f, 0.07f));
        snout.Ball(Mouth, P(0, -0.01f, 0.31f), P(0.1f, 0.1f, 0.05f), default, false, 10);
        snout.Ball(Acid, P(0.03f, -0.15f, 0.31f), P(0.035f, 0.08f, 0.035f), default, false, 8);

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = new Part(body.t, "Arm" + i, P(s * 0.33f, 0.28f, 0.08f), line);
            arm.Horn(Moss, P(0, 0, 0), P(s * 0.2f, -0.18f, 0.16f), 0.08f, 0.06f, P(s * 0.05f, 0.03f, 0));
            foreach (int f in Sides) arm.Horn(Bone, P(s * 0.2f, -0.18f, 0.16f), P(s * 0.2f + f * 0.07f, -0.3f, 0.36f), 0.045f, 0f, P(0, 0.03f, 0.03f));
            rig.arms[i] = arm.Save("SpitterArm" + i);
        }
        var leg = new Part(rig.pivot, "Leg", Vector3.zero, line);
        leg.Horn(Moss, P(0, 0.08f, 0), P(0, 0.45f, -0.02f), 0.13f, 0.15f);
        leg.Ball(Shell, P(0, 0.08f, 0.07f), P(0.15f, 0.085f, 0.21f), default, true, 10);
        foreach (int s in Sides) leg.Horn(Bone, P(s * 0.06f, 0.07f, 0.23f), P(s * 0.08f, 0.02f, 0.36f), 0.035f, 0f, default, false, 6);
        rig.legs = Legs(rig.pivot, leg, "SpitterLeg", P(-0.24f, 0, 0.04f), P(0.24f, 0, 0.04f));
        Finish(rig, body, head, snout, eyes, P(0, -0.05f, 0.62f));
    }

    // 걸어 다니는 바위. 눈 크기가 짝짝이고 주먹이 머리만 하다
    static void Stomper(MonsterRig rig)
    {
        const float line = 0.045f;
        rig.height = 2.25f;
        var body = new Part(rig.pivot, "Body", P(0, 1.15f, -0.1f), line);
        body.Ball(Hide, P(0, 0, 0), P(0.88f, 0.72f, 1.12f), default, true, 16);
        body.Ball(Belly, P(0, -0.2f, 0.1f), P(0.74f, 0.55f, 0.95f), default, false);
        body.Ball(Shell, P(0, 0.2f, -0.68f), P(0.78f, 0.62f, 0.55f), P(-18, 0, 0), true, 16);
        body.Ball(Shell, P(0, 0.33f, -0.16f), P(0.93f, 0.64f, 0.56f), default, true, 16);
        body.Ball(Plate, P(0, 0.33f, 0.4f), P(0.88f, 0.56f, 0.5f), P(12, 0, 0), true, 16);
        foreach (int s in Sides)
        {
            for (int i = 0; i < 3; i++)
                body.Horn(Bone, P(s * 0.42f, 0.68f + (i == 1 ? 0.1f : 0), 0.4f - i * 0.56f), P(s * 0.66f, 1.2f + (i == 1 ? 0.14f : 0), 0.12f - i * 0.62f), 0.15f, 0f, P(s * 0.05f, 0, 0.04f));
            for (int i = 0; i < 2; i++)
                body.Ball(Acid, P(s * (0.86f - i * 0.05f), 0.3f, -0.05f - i * 0.5f), P(0.09f, 0.12f, 0.13f), default, false, 8);
        }
        body.Horn(Hide, P(0, 0, -0.95f), P(0, -0.35f, -1.75f), 0.26f, 0.06f, P(0, 0.12f, 0));
        body.Ball(Bone, P(0, -0.36f, -1.78f), P(0.17f, 0.15f, 0.19f), default, true, 10);

        var head = new Part(body.t, "Head", P(0, 0.0f, 1.02f), line);
        head.Ball(Hide, P(0, 0.02f, 0.12f), P(0.6f, 0.46f, 0.48f), default, true, 16);
        head.Ball(Shell, P(0, 0.22f, 0.0f), P(0.64f, 0.36f, 0.46f), P(-10, 0, 0), true, 16);
        head.Ball(Mouth, P(0, -0.18f, 0.32f), P(0.45f, 0.16f, 0.3f), default, false);
        head.Horn(Bone, P(0, 0.42f, 0.32f), P(0, 1.02f, 0.66f), 0.17f, 0f, P(0, -0.02f, 0.09f));
        foreach (int s in Sides) head.Ball(Shell, P(s * 0.27f, 0.34f, 0.46f), P(0.25f, 0.075f, 0.13f), P(0, 0, s * -14));
        var eyes = new Part(head.t, "Eyes", P(0, 0.12f, 0.52f), line * 0.8f);
        Eye(eyes, -0.25f, 0.02f, 0.2f, new Vector2(0.2f, 0.1f), 0.3f);
        Eye(eyes, 0.25f, 0f, 0.145f, new Vector2(0.15f, -0.25f), 0.38f);

        var jaw = new Part(head.t, "Jaw", P(0, -0.2f, 0.1f), line);
        jaw.Ball(Hide, P(0, -0.12f, 0.28f), P(0.55f, 0.19f, 0.42f), default, true, 16);
        foreach (int s in Sides)
        {
            jaw.Horn(Bone, P(s * 0.36f, -0.02f, 0.5f), P(s * 0.5f, 0.48f, 0.62f), 0.13f, 0f, P(s * 0.05f, 0, 0.05f));
            jaw.Horn(Bone, P(s * 0.12f, -0.02f, 0.62f), P(s * 0.12f, 0.17f, 0.68f), 0.075f, 0f, default, false);
        }

        rig.arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            int s = Sides[i];
            var arm = new Part(body.t, "Arm" + i, P(s * 0.78f, -0.02f, 0.62f), line);
            arm.Ball(Plate, P(s * 0.05f, 0.05f, 0), P(0.3f, 0.3f, 0.3f), default, true, 12);
            arm.Horn(Hide, P(0, 0, 0), P(s * 0.3f, -0.5f, 0.42f), 0.22f, 0.2f, P(s * 0.08f, 0.02f, 0.02f));
            arm.Ball(Shell, P(s * 0.3f, -0.62f, 0.5f), P(0.36f, 0.34f, 0.37f), default, true, 12);
            for (int k = -1; k <= 1; k++) arm.Ball(Bone, P(s * 0.3f + k * 0.19f, -0.6f, 0.83f - Mathf.Abs(k) * 0.05f), P(0.095f, 0.11f, 0.1f), default, true, 8);
            rig.arms[i] = arm.Save("StomperArm" + i);
        }
        var leg = new Part(rig.pivot, "Leg", Vector3.zero, line);
        leg.Horn(Hide, P(0, 0.14f, 0), P(0, 0.8f, 0), 0.26f, 0.33f, default, true, 12);
        leg.Ball(Hide, P(0, 0.8f, 0), P(0.34f, 0.32f, 0.36f));
        leg.Ball(Shell, P(0, 0.16f, 0.05f), P(0.34f, 0.18f, 0.38f), default, true, 12);
        for (int k = -1; k <= 1; k++) leg.Ball(Bone, P(k * 0.19f, 0.1f, 0.38f - Mathf.Abs(k) * 0.06f), P(0.09f, 0.09f, 0.1f), default, false, 8);
        rig.legs = Legs(rig.pivot, leg, "StomperLeg", P(-0.55f, 0, 0.4f), P(0.55f, 0, 0.4f), P(-0.55f, 0, -0.68f), P(0.55f, 0, -0.68f));
        Finish(rig, body, head, jaw, eyes, P(0, -0.1f, 0.7f));
    }

    static void Finish(MonsterRig rig, Part body, Part head, Part jaw, Part eyes, Vector3 mouth)
    {
        rig.body = body.Save(rig.kind + "Body");
        rig.head = head.Save(rig.kind + "Head");
        rig.jaw = jaw.Save(rig.kind + "Jaw");
        rig.eyes = eyes.Save(rig.kind + "Eyes");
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
            else Stomper(rig);
            return PrefabUtility.SaveAsPrefabAsset(root, Folder + kind + ".prefab");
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
        paint.SetFloat("_Smoothness", 0.25f);
        paint.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(paint);
    }

    static void MakeScene(GameObject[] prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("MonsterDemo");
        var demo = root.AddComponent<MonsterDemo>();
        demo.monsters = new MonsterRig[prefabs.Length];
        float[] x = { -2.9f, -0.75f, 2.5f };
        for (int i = 0; i < prefabs.Length; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.transform);
            go.transform.localPosition = P(x[i], 0, 0);
            go.transform.localRotation = Quaternion.Euler(0, 155, 0);
            demo.monsters[i] = go.GetComponent<MonsterRig>();
        }
        var ground = new Part(root.transform, "Ground", Vector3.zero, 0f);
        ground.Ball(Dust, P(0, -0.5f, 0), P(40, 0.5f, 40), default, false, 24);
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
        cam.transform.position = P(0.1f, 1f, 0) - cam.transform.forward * 11f;
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    [MenuItem("Tools/DeepColony/Rebuild Monster Assets")]
    public static void Generate()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Play Mode를 끝낸 뒤 실행하세요.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/03_Model", "Monsters");
        Palette();
        MakeScene(new[] { Make(MonsterType.Nibbler), Make(MonsterType.Spitter), Make(MonsterType.Stomper) });
        AssetDatabase.SaveAssets();
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 언덕의 절벽과 맵 바깥의 바위기둥. 모두 메시 하나로 묶는다
    public class CliffView
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly SoilView soil;

        Mesh cliffMesh;
        Material cliffSurface;
        Texture2D strata;
        readonly List<Vector3> cliffVertices = new List<Vector3>();
        readonly List<Vector2> cliffUV = new List<Vector2>();
        readonly List<int> cliffIndices = new List<int>();

        public CliffView(ViewStage stage, SoilView soil)
        {
            this.stage = stage;
            s = stage.Session;
            this.soil = soil;
        }

        // 외곽 암석은 길을 비워 두고, 크기와 기울기가 다른 작은 사암 기둥으로 만든다.
        public void BuildRim()
        {
            int n = s.Map.BlocksPerSide;
            float half = s.Config.cellSize;
            for (int y = -SoilView.RimRings; y < n + SoilView.RimRings; y++)
                for (int x = -SoilView.RimRings; x < n + SoilView.RimRings; x++)
                {
                    if (x >= -1 && y >= -1 && x <= n && y <= n) continue;
                    var p = stage.BlockCenter(x, y);
                    if (Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.z)) <= s.Config.spawnSpread + half * 2) continue;
                    float noise = TerrainGen.Soil(s.State.mapSeed ^ 901u, x * 0.45f, y * 0.45f);
                    if (noise < 0.58f || CliffNoise(p, 364) < 0.34f) continue;
                    float radius = half * (0.74f + CliffNoise(p, 51) * 0.65f);
                    float height = radius * (0.32f + (noise - 0.58f) * 2.1f + CliffNoise(p, 44) * 0.46f);
                    p += V(CliffNoise(p, 16) - 0.5f, CliffNoise(p, 91) - 0.5f) * half;
                    float yaw = CliffNoise(p, 981) * Mathf.PI;
                    float aspect = 0.54f + CliffNoise(p, 323) * 0.36f;
                    var summit = p + Vector3.up * height;
                    RimPoint prev = default;
                    const int sides = 14;
                    for (int k = 0; k <= sides; k++)
                    {
                        float angle = (k % sides) * 2f * Mathf.PI / sides;
                        var dir = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * V(Mathf.Cos(angle), -Mathf.Sin(angle) * aspect);
                        float r = radius * (0.72f + CliffNoise(p + dir, 43) * 0.29f);
                        var point = new RimPoint
                        {
                            foot = p + dir * r,
                            top = summit + dir * (r * 0.61f) + Vector3.up * (dir.z * height * 0.09f),
                            fold = CliffNoise(p + dir, 32)
                        };
                        if (k > 0)
                        {
                            SandstoneFace(prev, point);
                            int j = cliffVertices.Count;
                            cliffVertices.Add(summit); cliffVertices.Add(prev.top); cliffVertices.Add(point.top);
                            for (int v = 0; v < 3; v++)
                            {
                                cliffUV.Add(new Vector2(0.35f, 0.95f));
                                cliffIndices.Add(j + v);
                            }
                        }
                        prev = point;
                    }
                    for (int j = 0; j < 5; j++)
                    {
                        float a = yaw + j * 1.32f;
                        Talus(p + V(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.8f, radius * (0.18f + 0.30f * CliffNoise(p, j)));
                    }
                }
            FinishCliffs();
        }

        // 윗면과 절벽은 같은 경계점을 사용한다. 블록 모서리에서는 이웃 네 칸을 함께 본다.
        struct RimPoint
        {
            public Vector3 top, foot;
            public float fold;
        }

        float CliffNoise(Vector3 p, int salt)
        {
            return Hash(Mathf.RoundToInt(p.x * 80) + salt, Mathf.RoundToInt(p.z * 80) ^ (int)s.State.mapSeed) * 0.001f;
        }

        float HeightAt(int index, Vector3 point)
        {
            if (s.Map.Terrain[index] == 0) return 0;
            int down = s.Map.RampDirs[index];
            if (down < 0) return s.Config.cellSize;
            var center = stage.BlockCenter(index % s.Map.BlocksPerSide, index / s.Map.BlocksPerSide);
            return Mathf.Clamp((s.Config.cellSize - Vector3.Dot(point - center, Normal(down))) * 0.5f, 0, s.Config.cellSize);
        }

        RimPoint Corner(int bx, int by, int d)
        {
            int n = s.Map.BlocksPerSide;
            float half = s.Config.cellSize;
            var diagonal = Normal(d) + Normal((d + 3) % 4);
            var pos = stage.BlockCenter(bx, by) + diagonal * half;
            int count = 0;
            float height = 0;
            var outward = Vector3.zero;
            for (int x = 0; x <= 1; x++)
                for (int z = 0; z <= 1; z++)
                {
                    int index = (by + z * (int)diagonal.z) * n + bx + x * (int)diagonal.x;
                    if (s.Map.Terrain[index] == 0) continue;
                    count++;
                    height = Mathf.Max(height, HeightAt(index, pos));
                    outward += V(diagonal.x * (1 - 2 * x), diagonal.z * (1 - 2 * z));
                }
            // 대각선으로만 맞닿는 두 언덕은 각자의 끝을 깎는다.
            bool tip = count == 1 || (count == 2 && outward == Vector3.zero);
            if (tip) outward = diagonal;
            outward.Normalize();
            float noise = CliffNoise(pos, 257);
            float inset = tip ? 0.64f + noise * 0.22f : count == 3 ? -0.26f : 0.06f + noise * 0.26f;
            var top = pos - outward * (half * inset) + Vector3.up * height;
            return new RimPoint
            {
                top = top,
                fold = noise,
                foot = pos + outward * (half * (tip ? -0.24f : count == 3 ? 0.43f : 0.15f))
            };
        }

        // 연결된 구간은 양쪽에서 동일한 선을 만들고, 노출된 구간에만 침식과 지층을 넣는다.
        public void HillTop(int bx, int by, System.Action<Vector3, Vector3, Vector3> triangle)
        {
            const int steps = 8;
            int n = s.Map.BlocksPerSide, index = by * n + bx;
            float half = s.Config.cellSize;
            var center = stage.BlockCenter(bx, by);
            var peak = center + Vector3.up * HeightAt(index, center);
            for (int d = 0; d < 4; d++)
            {
                int other = TerrainGen.Neighbor(index, d, n);
                bool exposed = s.Map.Terrain[other] == 0;
                var normal = Normal(d);
                var tangent = Normal((d + 1) % 4);
                var a = Corner(bx, by, d);
                var b = Corner(bx, by, (d + 1) % 4);
                var prev = a;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    var raw = center + (normal + tangent * (2 * t - 1)) * half;
                    var cur = b;
                    if (k < steps)
                    {
                        float h = HeightAt(index, raw);
                        if (!exposed) h = Mathf.Max(h, HeightAt(other, raw));
                        cur.top = Vector3.Lerp(a.top, b.top, t);
                        cur.top.y = h;
                        // 공유 경계 중앙은 격자에 고정해 경사로와 정상의 접점이 이동 판정과 일치하게 한다.
                        if (!exposed)
                            cur.top = Vector3.Lerp(cur.top, raw + Vector3.up * h, Mathf.Clamp01(Mathf.Min(t, 1 - t) * 4));
                        if (exposed)
                        {
                            float noise = CliffNoise(raw, 171);
                            float wave = Mathf.Sin(raw.x * 0.86f + raw.z * 1.17f);
                            float inset = (0.04f + 0.28f * noise + 0.11f * wave) * half;
                            float blend = Mathf.SmoothStep(0, 1, Mathf.Min(t, 1 - t) * 2.4f);
                            cur.top = Vector3.Lerp(cur.top, raw - normal * inset + Vector3.up * h, blend);
                            cur.foot = Vector3.Lerp(Vector3.Lerp(a.foot, b.foot, t),
                                raw + normal * (half * (0.13f + 0.16f * noise - 0.06f * wave)), blend);
                            cur.fold = CliffNoise(raw, 1033);
                            if (s.Map.RampDirs[index] == d) cur.top = raw;
                            else if (h > half * 0.5f && CliffNoise(raw, 623) > 0.76f)
                            {
                                float r = half * (0.12f + 0.24f * cur.fold);
                                Talus(cur.foot - normal * (0.5f * r), r);
                                Talus(cur.foot + tangent * r, r * 0.44f);
                                if (noise > 0.65f) Talus(cur.top - normal * (0.48f * r), r * 0.52f);
                            }
                        }
                    }
                    if (s.Map.RampDirs[index] >= 0)
                    {
                        // 경사로 중앙의 경사는 이동 높이와 일치시키고 양옆에서만 이웃 언덕과 연결한다.
                        Vector3 Inner(Vector3 p)
                        {
                            var q = center + (p - center) * 0.70f;
                            q.y = HeightAt(index, q);
                            return q;
                        }
                        var left = Inner(prev.top);
                        var right = Inner(cur.top);
                        triangle(peak, left, right);
                        triangle(left, prev.top, cur.top);
                        triangle(left, cur.top, right);
                    }
                    else triangle(peak, prev.top, cur.top);
                    if (exposed && (cur.top.y > 0 || prev.top.y > 0))
                        SandstoneFace(prev, cur);
                    prev = cur;
                }
            }
        }

        // 사면에 붙은 각진 낙석도 절벽과 같은 메시와 색상표를 쓴다.
        void Talus(Vector3 center, float radius)
        {
            float angle = CliffNoise(center, 319) * Mathf.PI;
            var peak = center + Vector3.up * radius * (0.46f + CliffNoise(center, 443) * 0.80f);
            void Tri(Vector3 a, Vector3 b, Vector3 c, float band)
            {
                int j = cliffVertices.Count;
                cliffVertices.Add(a); cliffVertices.Add(b); cliffVertices.Add(c);
                var uv = new Vector2(CliffNoise(a, 71), band);
                for (int i = 0; i < 3; i++)
                {
                    cliffUV.Add(uv);
                    cliffIndices.Add(j + i);
                }
            }
            Vector3 lastBase = default, lastTop = default;
            for (int i = 0; i <= 6; i++)
            {
                float a = angle - (i % 6) * Mathf.PI / 3;
                var dir = V(Mathf.Cos(a), Mathf.Sin(a));
                float scale = 0.64f + 0.35f * CliffNoise(center + dir, 122);
                var foot = center + (dir * scale - Vector3.up * 0.28f) * radius;
                var top = peak + (dir * scale * 0.68f - Vector3.up * (1 - scale) * 0.6f) * radius;
                if (i > 0)
                {
                    Tri(peak, lastTop, top, 0.94f);
                    Tri(lastBase, foot, top, 0.31f);
                    Tri(lastBase, top, lastTop, 0.31f);
                }
                lastBase = foot;
                lastTop = top;
            }
        }

        // 발치의 흙더미, 단단한 퇴적층, 움푹 들어간 얇은 층과 침식된 윗단.
        static readonly float[] BandHeight = { 0, 0.19f, 0.34f, 0.52f, 0.57f, 0.63f, 0.87f, 0.93f, 1 };
        static readonly float[] BandWidth = { 1, 0.51f, 0.34f, 0.32f, 0.20f, 0.39f, 0.27f, 0.32f, 0 };
        static readonly Color32[] SandstoneColors = {
            new Color32(178, 93, 59, 255), new Color32(149, 68, 45, 255),
            new Color32(173, 83, 53, 255), new Color32(130, 56, 39, 255),
            new Color32(152, 68, 45, 255), new Color32(186, 92, 57, 255),
            new Color32(199, 111, 69, 255), new Color32(187, 99, 62, 255)
        };

        static Vector3 BandPoint(RimPoint p, int band)
        {
            float t = BandHeight[band];
            float warp = Mathf.Sin(p.top.x * 1.12f + p.top.z * 0.64f);
            float weathering = Mathf.Sin(band * 1.7f + p.fold * 5) * 0.34f * t * (1 - t);
            var v = Vector3.Lerp(p.top, p.foot, BandWidth[band] + weathering);
            v.y = p.top.y * (t + (warp * 0.37f + (p.fold - 0.5f) * 0.65f) * t * (1 - t));
            return v;
        }

        void SandstoneFace(RimPoint a, RimPoint b)
        {
            if (a.top.y == 0) a.foot = a.top;
            if (b.top.y == 0) b.foot = b.top;
            var left = a.foot;
            var right = b.foot;
            for (int i = 0; i < SandstoneColors.Length; i++)
            {
                var nextLeft = BandPoint(a, i + 1);
                var nextRight = BandPoint(b, i + 1);
                int j = cliffVertices.Count;
                cliffVertices.Add(left); cliffVertices.Add(right);
                cliffVertices.Add(nextRight); cliffVertices.Add(nextLeft);
                var uv = new Vector2((a.fold + b.fold) / 2, (i + 0.5f) / SandstoneColors.Length);
                for (int k = 0; k < 4; k++) cliffUV.Add(uv);
                if (b.top.y > 0) { cliffIndices.Add(j); cliffIndices.Add(j + 1); cliffIndices.Add(j + 2); }
                if (a.top.y > 0) { cliffIndices.Add(j); cliffIndices.Add(j + 2); cliffIndices.Add(j + 3); }
                left = nextLeft;
                right = nextRight;
            }
        }

        void FinishCliffs()
        {
            if (cliffVertices.Count == 0) return;
            cliffMesh = new Mesh { name = "Sandstone", hideFlags = HideFlags.DontSave };
            if (cliffVertices.Count > 65535) cliffMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            cliffMesh.SetVertices(cliffVertices);
            cliffMesh.SetUVs(0, cliffUV);
            cliffMesh.SetTriangles(cliffIndices, 0);
            cliffMesh.RecalculateNormals();
            cliffVertices.Clear(); cliffIndices.Clear(); cliffUV.Clear();
            cliffVertices.TrimExcess(); cliffIndices.TrimExcess(); cliffUV.TrimExcess();
            strata = new Texture2D(8, SandstoneColors.Length, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < SandstoneColors.Length; y++)
                for (int x = 0; x < 8; x++)
                {
                    Color c = SandstoneColors[y];
                    strata.SetPixel(x, y, c * (0.82f + x * 0.048f));
                }
            strata.Apply(false, true);
            cliffSurface = new Material(soil.Material) { hideFlags = HideFlags.DontSave };
            cliffSurface.SetTexture("_BaseMap", strata);
            var go = new GameObject("Sandstone");
            go.transform.SetParent(stage.Surface, false);
            go.AddComponent<MeshFilter>().sharedMesh = cliffMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = cliffSurface;
        }

        public void Destroy()
        {
            if (cliffMesh != null) Kill(cliffMesh);
            if (strata != null) Kill(strata);
            if (cliffSurface != null) Kill(cliffSurface);
        }
    }
}

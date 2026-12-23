using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 평지에 패인 운석 구덩이. 그 위에 시설이 서면 평평하게 편다
    public class CraterField
    {
        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly RockBeds beds;

        sealed class Crater
        {
            public int bx, by, region, start;
            public float[] heights;
            public bool flattened;
            public readonly List<GameObject> fragments = new List<GameObject>();
        }

        readonly List<Crater> craters = new List<Crater>();

        public CraterField(ViewStage stage, RockBeds beds)
        {
            this.stage = stage;
            this.beds = beds;
            s = stage.Session;
            art = stage.Art;
        }

        public bool CanPlace(int bx, int by, int per, int h)
        {
            int lx = bx % per, ly = by % per;
            if (h % 9 != 4 || (lx >= 1 && lx <= per - 2 && ly >= 1 && ly <= per - 2)) return false;
            foreach (var mark in craters)
                if (Mathf.Abs(mark.bx - bx) <= 1 && Mathf.Abs(mark.by - by) <= 1) return false;
            for (int k = 0; k < 4; k++)
                if (s.Ore.DepositAt(bx * 2 + k % 2, by * 2 + k / 2) != Deposit.None) return false;
            return true;
        }

        // 블록 안쪽은 불규칙한 그릇 모양으로 파고 바깥 두 고리는 같은 흙 표면에 수평으로 잇는다.
        public void Add(int bx, int by, int region, Vector3 center, int h, int start,
            System.Action<Vector3> vertex, List<int> triangles)
        {
            const int segments = 32, rings = 8;
            float half = s.Config.cellSize;
            float radius = half * (0.42f + 0.22f * (h % 17) / 16f);
            float phase = h * 0.37f;
            var mark = new Crater
            {
                bx = bx,
                by = by,
                region = region,
                start = start,
                heights = new float[1 + segments * rings]
            };
            craters.Add(mark);
            int count = 0;
            void Point(Vector3 p)
            {
                mark.heights[count++] = p.y;
                vertex(p);
            }
            Point(center + Vector3.down * (radius * 0.24f));
            for (int k = 0; k < segments; k++)
            {
                float a = k * (2 * Mathf.PI / segments);
                var dir = V(Mathf.Cos(a), Mathf.Sin(a));
                float shape = 1 + 0.085f * Mathf.Sin(2 * a + phase) + 0.055f * Mathf.Sin(5 * a - phase)
                    + 0.04f * Mathf.Sin(9 * a + phase);
                float r = radius * shape;
                float rim = radius * (0.092f + 0.046f * Mathf.Sin(3 * a + phase) + 0.024f * Mathf.Sin(7 * a - phase));
                float edge = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                void Ring(float distance, float height) => Point(center + dir * distance + Vector3.up * height);
                Ring(r * 0.35f, -radius * 0.23f);
                Ring(r * 0.61f, -radius * 0.19f);
                Ring(r * 0.86f, -radius * 0.028f);
                Ring(r, rim);
                Ring(r * 1.11f, rim * 0.69f);
                Ring(r * 1.23f, rim * 0.16f);
                Ring(Mathf.Lerp(r * 1.23f, edge, 0.55f), 0);
                Ring(edge, 0);

                // 부서진 가장자리 한쪽에만 크기가 다른 파편을 남긴다.
                int chip = (k + h) % segments;
                if (chip == 0 || chip == 2 || chip == 3 || chip == 7 || chip == 20)
                {
                    float width = radius * (chip == 0 ? 0.43f : chip == 2 ? 0.31f : 0.21f);
                    float distance = Mathf.Min(edge - width, r * (chip == 3 ? 1.39f : 1.15f));
                    float lift = Mathf.Lerp(rim * 0.6f, 0, Mathf.InverseLerp(1.11f, 1.32f, distance / r));
                    var stone = stage.Rock(art.rocksSmall, center + dir * distance + Vector3.up * lift, width, h + k * 37);
                    if (stone != null) mark.fragments.Add(stone);
                    beds.Add(stone);
                }

                int i = start + 1 + k * rings, j = start + 1 + (k + 1) % segments * rings;
                triangles.Add(start); triangles.Add(j); triangles.Add(i);
                for (int t = 0; t < rings - 1; t++, i++, j++)
                {
                    triangles.Add(i); triangles.Add(j); triangles.Add(j + 1);
                    triangles.Add(i); triangles.Add(j + 1); triangles.Add(i + 1);
                }
            }
        }

        public void Sync(Mesh[] groundMeshes)
        {
            foreach (var crater in craters)
            {
                int x = crater.bx * 2, y = crater.by * 2;
                bool built = stage.Occupied(x, y) || stage.Occupied(x + 1, y) || stage.Occupied(x, y + 1) || stage.Occupied(x + 1, y + 1);
                if (built == crater.flattened) continue;
                crater.flattened = built;
                foreach (var stone in crater.fragments) stone.SetActive(!built);
                var mesh = groundMeshes[crater.region];
                var vertices = mesh.vertices;
                for (int k = 0; k < crater.heights.Length; k++)
                    vertices[crater.start + k].y = built ? 0 : crater.heights[k];
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }
    }
}

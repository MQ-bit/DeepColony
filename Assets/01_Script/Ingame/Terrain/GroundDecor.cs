using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 땅 위의 장식. 추락선, 대지 위 바위, 절벽 발치의 잔돌
    public class GroundDecor
    {
        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;

        readonly List<GameObject>[] regionDecor;
        readonly List<(int gx, int gy, GameObject go)> cellRocks = new List<(int, int, GameObject)>();
        bool[] covered;
        int standingKey;

        public GroundDecor(ViewStage stage)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            regionDecor = new List<GameObject>[s.State.regions.Count];
            Build();
        }

        void Build()
        {
            var cfg = s.Config;
            int per = cfg.cellsPerRegion / 2;
            for (int i = 0; i < s.State.regions.Count; i++)
            {
                var c = stage.RegionCenter(i);
                var reg = s.State.regions[i];
                regionDecor[i] = new List<GameObject>();
                if (s.Map.LandscapeOf(i) == Landscape.Wreck)
                {
                    regionDecor[i].Add(BuildWreck(c, Hash(i, (int)s.State.mapSeed)));
                    continue;
                }
                for (int k = 0; k < 2 && art.decor.Length > 0; k++)
                {
                    int h = Hash(i * 17 + k, (int)s.State.mapSeed);
                    int gx = reg.x * cfg.cellsPerRegion + h % per + k * per;
                    int gy = reg.y * cfg.cellsPerRegion + h / per % cfg.cellsPerRegion;
                    if (s.Ore.DepositAt(gx, gy) != Deposit.None || s.Map.LevelAt(gx, gy) != 0) continue;
                    var go = Model(art.decor[h % art.decor.Length], stage.Surface, stage.Cell(gx, gy),
                        cfg.cellSize * (0.55f + 0.12f * (h % 4)), h % 360);
                    if (go != null) regionDecor[i].Add(go);
                }
            }
        }

        GameObject BuildWreck(Vector3 center, int hash)
        {
            var hull = new GameObject("Shipwreck").transform;
            hull.SetParent(stage.Surface, false);
            hull.position = center;
            var metal = new Color(0.29f, 0.34f, 0.39f);
            var paint = new Color(0.9f, 0.83f, 0.67f);
            var stripe = new Color(1f, 0.48f, 0.06f);
            void Part(Vector3 offset, Vector3 size, Color color, float yaw = 0f)
            {
                var part = Prim(PrimitiveType.Cube, hull, center + offset, size, color);
                Kill(part.GetComponent<Collider>());
                part.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            }
            Part(new Vector3(0, 0.28f, 0), new Vector3(1.65f, 1.25f, 4.4f), paint);
            Part(new Vector3(0, 0.84f, 1), new Vector3(1.28f, 0.68f, 1.5f), metal);
            Part(new Vector3(0, 0.36f, -0.56f), new Vector3(1.72f, 1.2f, 0.48f), stripe);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(new Vector3(side * 1.6f, 0.3f, -0.7f), new Vector3(2.6f, 0.28f, 1.2f), metal, side * 26);
                Part(new Vector3(side * 1.12f, 0.55f, -1.6f), new Vector3(0.62f, 0.7f, 2.1f), paint);
                Part(new Vector3(side * 1.12f, 0.55f, -2.7f), new Vector3(0.5f, 0.5f, 0.45f), stripe);
            }
            hull.rotation = Quaternion.Euler(11, hash % 360, -9);
            hull.localScale = Vector3.one * (s.Config.cellSize / 2.5f);
            return hull.gameObject;
        }

        // 대지 윗면: 높은 대지엔 큰 바위나 첨탑, 낮은 대지엔 가끔 중간 바위
        public void PlateauRocks(Vector3 top, int level, int h)
        {
            var off = new Vector3((h % 5 - 2) * 0.5f, 0f, (h / 5 % 5 - 2) * 0.5f);
            if (level == 2) stage.Rock(h % 2 == 0 ? art.rockSpires : art.rocksLarge, top + off, 2.2f + h % 3 * 0.6f, h);
            else if (h % 3 == 1) stage.Rock(art.rocksLarge, top + off, 1.6f + h % 2 * 0.6f, h);
        }

        // 절벽 발치 평지에 조약돌을 칸 단위로 둔다. 그 칸에 건물이 서면 숨긴다
        public void FootRocks(int bx, int by, Vector3 blockCenter)
        {
            bool nearCliff = false;
            for (int d = 0; d < Dirs.Count && !nearCliff; d++)
            {
                int x = bx + (int)Dirs.X[d], y = by + (int)Dirs.Z[d];
                nearCliff = x >= 0 && y >= 0 && x < s.Map.BlocksPerSide && y < s.Map.BlocksPerSide && s.Map.BlockLevel(x, y) > 0;
            }
            // 일부 블록은 잔돌이 흩어진 돌밭으로 만들어 평지를 덜 단조롭게 한다
            bool field = Hash(bx * 3 + 11, by * 5 + 7) % 6 == 2;
            for (int k = 0; k < 4; k++)
            {
                int gx = bx * 2 + k % 2, gy = by * 2 + k / 2, h = Hash(gx * 7 + 1, gy * 13 + 5);
                if (s.Map.IsReservedCell(gx, gy) || s.Ore.DepositAt(gx, gy) != Deposit.None) continue;
                int count = field ? 1 + h % 3 : h % (nearCliff ? 3 : 29) == 0 ? 1 : 0;
                for (int j = 0; j < count; j++)
                {
                    int hj = Hash(gx * 7 + j * 31 + 1, gy * 13 + j * 17 + 5);
                    var c = stage.Cell(gx, gy) + new Vector3((hj % 7 - 3) * 0.3f, 0f, (hj / 7 % 7 - 3) * 0.3f);
                    var go = stage.Rock(art.rocksSmall, c, (field ? 0.35f : 0.5f) + hj % 4 * 0.2f, hj);
                    if (go != null) cellRocks.Add((gx, gy, go));
                }
            }
        }

        public void Sync()
        {
            var st = s.State;
            // Occupied는 시설을 모두 훑으므로 시설이 늘거나 줄 때만 다시 본다
            int key = 17;
            foreach (var b in st.buildings) key = key * 31 + b.id;
            foreach (var m in st.miners) key = key * 31 + m.id;
            if (covered == null || key != standingKey)
            {
                standingKey = key;
                covered ??= new bool[cellRocks.Count];
                for (int i = 0; i < covered.Length; i++) covered[i] = stage.Occupied(cellRocks[i].gx, cellRocks[i].gy);
            }
            for (int i = 0; i < covered.Length; i++)
            {
                var (gx, gy, go) = cellRocks[i];
                go.SetActive(!covered[i] && st.ground[gy * s.Map.GridSide + gx] > 0f);
            }
            for (int i = 0; i < regionDecor.Length; i++)
                foreach (var d in regionDecor[i]) d.SetActive(!st.regions[i].claimed);
        }
    }
}

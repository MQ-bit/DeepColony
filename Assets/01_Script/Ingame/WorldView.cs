using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시뮬레이션 상태를 그린다. 상태는 읽기만 한다.
    // 클릭 판정은 기본 도형 콜라이더가 맡고, ArtSet 모델은 그 위에 얹는 표시용이다.
    public class WorldView
    {
        const float TileStep = 2f;
        const float RockHeight = 1.6f;
        const float RegionGap = 0.3f;

        static readonly Color ClaimedColor = new Color(0.78f, 0.42f, 0.26f);
        static readonly Color ClaimableColor = new Color(0.6f, 0.31f, 0.2f);
        static readonly Color LockedColor = new Color(0.5f, 0.26f, 0.17f);
        static readonly Color RegionPicked = new Color(0.55f, 0.75f, 0.45f);
        static readonly Color GridLine = new Color(0.66f, 0.34f, 0.2f);
        static readonly Color ThreatColor = new Color(0.95f, 0.25f, 0.15f);
        static readonly Color Selected = new Color(0.45f, 1f, 0.55f);
        static readonly Color HoverOk = new Color(0.6f, 1f, 0.6f);
        static readonly Color HoverBad = new Color(1f, 0.45f, 0.35f);
        static readonly Color HqColor = new Color(0.95f, 0.95f, 0.95f);
        static readonly Color GunColor = new Color(0.5f, 0.55f, 0.6f);
        static readonly Color GunUpColor = new Color(0.3f, 0.45f, 0.75f);
        static readonly Color GenColor = new Color(1f, 0.8f, 0.2f);
        static readonly Color OffColor = new Color(0.25f, 0.25f, 0.25f);
        static readonly Color ScoutColor = new Color(0.2f, 0.9f, 0.8f);
        static readonly Color RockColor = new Color(0.12f, 0.14f, 0.3f);
        static readonly Color RockDiggable = new Color(0.25f, 0.3f, 0.55f);
        static readonly Color VeinColor = new Color(0.2f, 0.85f, 1f);
        static readonly Color CrystalColor = new Color(0.7f, 0.3f, 1f);
        static readonly Color FloorColor = new Color(0.3f, 0.32f, 0.38f);
        static readonly Color DugColor = new Color(0.42f, 0.44f, 0.5f);
        static readonly Color ElevatorColor = new Color(1f, 0.85f, 0.2f);
        static readonly Color MinerColor = new Color(1f, 0.55f, 0.15f);

        class MineView
        {
            public Transform root;
            public GameObject[] tiles;
            public Transform[] models;
        }

        readonly GameSession s;
        readonly ArtSet art;
        readonly Transform root;
        public readonly Transform SurfaceRoot;

        readonly Renderer[] regionPlates;
        readonly List<GameObject>[] regionTiles;
        readonly int[] regionLook;
        readonly GameObject[] regionGrids;
        readonly List<GameObject>[] regionDecor;
        readonly GameObject[] shafts;
        readonly Renderer[] threatStrips = new Renderer[Dirs.Count];
        readonly Renderer hoverMarker;
        readonly Renderer selectMarker;
        readonly LineRenderer rangeRing;
        readonly Dictionary<int, MineView> mines = new Dictionary<int, MineView>();
        readonly Dictionary<Building, GameObject> buildingObjs = new Dictionary<Building, GameObject>();
        readonly Dictionary<Building, LineRenderer> beams = new Dictionary<Building, LineRenderer>();
        readonly Dictionary<Building, Transform> gunHeads = new Dictionary<Building, Transform>();
        readonly Dictionary<Building, Transform> landers = new Dictionary<Building, Transform>();
        readonly List<(int region, Transform t)> trucks = new List<(int, Transform)>();
        readonly List<(int gx, int gy, GameObject go)> cellRocks = new List<(int, int, GameObject)>();
        readonly Dictionary<Enemy, GameObject> enemyObjs = new Dictionary<Enemy, GameObject>();
        readonly Dictionary<Miner, GameObject> minerObjs = new Dictionary<Miner, GameObject>();
        static MaterialPropertyBlock mpb;
        static MaterialPropertyBlock mpbFlat;

        public WorldView(GameSession session, Transform parent, ArtSet artSet)
        {
            s = session;
            art = artSet ?? new ArtSet();
            root = new GameObject("World").transform;
            root.SetParent(parent, false);

            SurfaceRoot = new GameObject("Surface").transform;
            SurfaceRoot.SetParent(root, false);
            int n = s.State.regions.Count;
            regionPlates = new Renderer[n];
            regionTiles = new List<GameObject>[n];
            regionLook = new int[n];
            regionGrids = new GameObject[n];
            regionDecor = new List<GameObject>[n];
            shafts = new GameObject[n];
            BuildSurface();

            hoverMarker = Flat(SurfaceRoot, "Hover", 0.06f, HoverOk);
            selectMarker = Flat(SurfaceRoot, "Selected", 0.07f, Selected);
            rangeRing = CreateRing(SurfaceRoot);
        }

        public void Destroy() => Kill(root.gameObject);

        // 편집 모드 미리보기에서는 Destroy를 쓸 수 없다
        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public void MarkPreview()
        {
            root.name = "World (미리보기, 저장 안 됨)";
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
        }

        public static Vector3 MineOrigin(int region) => new Vector3(400f + region * 40f, 0f, 0f);

        public static Vector3 TilePos(int region, int x, int y) =>
            MineOrigin(region) + new Vector3((x - 3) * TileStep, 0f, (3 - y) * TileStep);

        public static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

        public Vector3 Cell(int gx, int gy)
        {
            var c = s.CellCenter(gx, gy);
            return V(c.x, c.z);
        }

        public Vector3 RegionCenter(int region)
        {
            var c = s.RegionCenter(region);
            return V(c.x, c.z);
        }

        public Vector3 Hq => RegionCenter(s.State.startRegion);

        public Vector3 SpawnCenter(int dir)
        {
            var p = s.SpawnPoint(dir, 0f);
            return V(p.x, p.z);
        }

        public bool PointToCell(Vector3 p, out int gx, out int gy)
        {
            gx = Mathf.FloorToInt((p.x + s.HalfWorld) / s.Config.cellSize);
            gy = Mathf.FloorToInt((p.z + s.HalfWorld) / s.Config.cellSize);
            return s.InGrid(gx, gy);
        }

        void BuildSurface()
        {
            var cfg = s.Config;
            float regionSize = cfg.cellsPerRegion * cfg.cellSize;
            float block = cfg.cellSize * 2f;
            int per = cfg.cellsPerRegion / 2;
            for (int i = 0; i < s.State.regions.Count; i++)
            {
                var c = RegionCenter(i);
                // 클릭 판정용 판. 바닥 모양은 지형 블록이 맡는다
                var plate = Prim(PrimitiveType.Cube, SurfaceRoot, c + Vector3.down * 0.05f,
                    new Vector3(regionSize, 0.1f, regionSize), LockedColor);
                AddClick(plate, ClickKind.Ground);
                regionPlates[i] = plate.GetComponent<Renderer>();
                regionLook[i] = -1;
                regionTiles[i] = new List<GameObject>();
                var reg = s.State.regions[i];
                for (int by = 0; by < per; by++)
                for (int bx = 0; bx < per; bx++)
                {
                    var pos = c + new Vector3((bx - per / 2f + 0.5f) * block, 0f, (by - per / 2f + 0.5f) * block);
                    var tile = TerrainBlock(reg.x * per + bx, reg.y * per + by, pos);
                    if (tile != null) regionTiles[i].Add(tile);
                }
                if (regionTiles[i].Count > 0) regionPlates[i].enabled = false;

                var grid = new GameObject("Grid").transform;
                grid.SetParent(SurfaceRoot, false);
                for (int k = 1; k < cfg.cellsPerRegion; k++)
                {
                    float off = (k - cfg.cellsPerRegion / 2f) * cfg.cellSize;
                    Line(grid, c + new Vector3(off, 0.01f, 0f), new Vector3(0.06f, 0.02f, regionSize - RegionGap));
                    Line(grid, c + new Vector3(0f, 0.01f, off), new Vector3(regionSize - RegionGap, 0.02f, 0.06f));
                }
                regionGrids[i] = grid.gameObject;

                regionDecor[i] = new List<GameObject>();
                for (int k = 0; k < 2 && art.decor.Length > 0; k++)
                {
                    int pick = (i * 3 + k * 5) % art.decor.Length;
                    var off = new Vector3(k == 0 ? -1f : 1.2f, 0f, k == 0 ? 1.4f : -0.9f) * cfg.cellSize * 2f;
                    var go = Model(art.decor[pick], SurfaceRoot, c + off + Vector3.up * TopAt(c + off), 1.8f + (i + k) % 3 * 0.7f, (i * 47 + k * 90) % 360);
                    if (go != null) regionDecor[i].Add(go);
                }
            }

            var hq = Prim(PrimitiveType.Cube, SurfaceRoot, Hq + Vector3.up, new Vector3(cfg.cellSize * 2f, 2f, cfg.cellSize * 2f), HqColor);
            AddClick(hq, ClickKind.Hq);
            var hqModel = Model(art.hq, SurfaceRoot, Hq, cfg.cellSize * 2f);
            if (hqModel != null)
            {
                hq.GetComponent<Renderer>().enabled = false;
                Model(art.hqRoof, SurfaceRoot, new Vector3(Hq.x, WorldBounds(hqModel).max.y - 0.05f, Hq.z), cfg.cellSize * 1.7f);
            }
            BuildTerrace();

            for (int d = 0; d < Dirs.Count; d++)
            {
                var strip = Prim(PrimitiveType.Cube, SurfaceRoot, SpawnCenter(d) + Vector3.up * 0.03f,
                    d % 2 == 0 ? new Vector3(cfg.spawnSpread * 2f, 0.04f, 1.2f) : new Vector3(1.2f, 0.04f, cfg.spawnSpread * 2f), ThreatColor);
                Kill(strip.GetComponent<Collider>());
                threatStrips[d] = strip.GetComponent<Renderer>();
            }
        }

        // 정수 하나로 칸마다 다르지만 매번 같은 배치를 만든다
        static int Hash(int a, int b) => (int)((uint)(a * 73856093 ^ b * 19349663) % 1000u);

        // 원본 지형 조각은 한 변 2라서, 격자 2×2칸(block)에 맞게 키운다. originY는 조각 원점 높이.
        GameObject Terrain(GameObject prefab, Vector3 pos, float originY, float yaw)
        {
            if (prefab == null) return null;
            float k = s.Config.cellSize;
            var go = Object.Instantiate(prefab, SurfaceRoot);
            go.transform.position = new Vector3(pos.x, originY, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(k, k, k);
            return go;
        }

        // 대지 둘레를 한 단 낮은 테라스와 경사로로 두르고, 바깥은 들쭉날쭉하게 끊는다
        void BuildTerrace()
        {
            if (art.terrainLow == null) return;
            float half = s.HalfWorld, block = s.Config.cellSize * 2f;
            int n = Mathf.RoundToInt(half * 2f / block);
            for (int side = 0; side < 4; side++)
            for (int k = -1; k <= n; k++)
            {
                float along = -half + (k + 0.5f) * block;
                for (int ring = 0; ring < 3; ring++)
                {
                    float out_ = half + (ring + 0.5f) * block;
                    var pos = side == 0 ? V(along, out_) : side == 1 ? V(out_, -along) : side == 2 ? V(-along, -out_) : V(-out_, along);
                    int h = Hash(k + side * 100, ring);
                    bool corner = k < 0 || k >= n;
                    if (ring == 0)
                    {
                        if (!corner && h % 6 == 0 && art.terrainSlope != null)
                            Terrain(art.terrainSlope, pos, -block / 2f, HighYaw[side]);
                        else
                            Terrain(art.terrainLow, pos, -block, (h % 4) * 90f);
                    }
                    else if (ring == 1 && h % 3 != 0)
                        Terrain(art.terrainLow, pos, -block * 1.5f, (h % 4) * 90f);
                    else if (ring == 2 && h % 4 == 0)
                        Terrain(art.terrainLow, pos, -block * 2f, (h % 4) * 90f);
                    // ring 0 윗면은 -block, ring 1은 -1.5block. 홀수 h만 써서 경사로(h%6==0)와 겹치지 않는다
                    if (ring < 2 && h % 4 == 1 && (ring == 0 || h % 3 != 0))
                        Rock(h % 8 == 1 ? art.rockSpires : art.rocksLarge, pos + Vector3.down * block * (1f + ring * 0.5f), 2.4f + h % 3 * 0.8f, h);
                }
            }
        }

        // 경사 조각은 -X쪽이 높다. 낮은 이웃 방향(북, 동, 남, 서)마다 높은 쪽이 반대로 가게 돌린다
        static readonly float[] HighYaw = { 270f, 0f, 90f, 180f };

        // 높이 0은 땅 아래로 묻힌 블록, 1은 반 단 블록, 2는 한 단 블록. 평지와 닿은 낮은 대지는 가끔 경사로로 바꾼다
        GameObject TerrainBlock(int bx, int by, Vector3 pos)
        {
            float block = s.Config.cellSize * 2f;
            int level = s.BlockLevel(bx, by), h = Hash(bx, by * 31 + 3);
            float yaw = h % 4 * 90f;
            if (level == 0)
            {
                FootRocks(bx, by, pos);
                return Terrain(art.terrainTall, pos, -block / 2f, yaw);
            }
            if (level == 2 || h % 3 != 0) PlateauRocks(pos + Vector3.up * level * s.Config.cellSize, level, h);
            if (level == 2) return Terrain(art.terrainTall, pos, block / 2f, yaw);
            if (art.terrainSlope != null && h % 3 == 0)
                for (int d = 0; d < Dirs.Count; d++)
                {
                    int x = bx + (int)Dirs.X[d], y = by + (int)Dirs.Z[d];
                    if (x < 0 || y < 0 || x >= s.BlocksPerSide || y >= s.BlocksPerSide || s.BlockLevel(x, y) != 0) continue;
                    var ramp = Terrain(art.terrainSlope, pos, block / 4f, HighYaw[d]);
                    ramp.transform.localScale = Vector3.Scale(ramp.transform.localScale, new Vector3(1f, 0.5f, 1f));
                    return ramp;
                }
            return Terrain(art.terrainLow, pos, block / 2f, yaw);
        }

        // 숲 팩 돌은 회색이라 화성 흙빛으로 물들인다
        static readonly Color RockTint = new Color(1.35f, 0.82f, 0.6f);

        GameObject Rock(GameObject[] set, Vector3 pos, float footprint, int h)
        {
            if (set == null || set.Length == 0) return null;
            var go = Model(set[h % set.Length], SurfaceRoot, pos, footprint, h % 360);
            if (go != null) Tint(go, RockTint);
            return go;
        }

        // 대지 윗면: 높은 대지엔 큰 바위나 첨탑, 낮은 대지엔 가끔 중간 바위
        void PlateauRocks(Vector3 top, int level, int h)
        {
            var off = new Vector3((h % 5 - 2) * 0.5f, 0f, (h / 5 % 5 - 2) * 0.5f);
            if (level == 2) Rock(h % 2 == 0 ? art.rockSpires : art.rocksLarge, top + off, 2.2f + h % 3 * 0.6f, h);
            else if (h % 3 == 1) Rock(art.rocksLarge, top + off, 1.6f + h % 2 * 0.6f, h);
        }

        // 절벽 발치 평지에 조약돌을 칸 단위로 둔다. 그 칸에 건물이 서면 숨긴다
        void FootRocks(int bx, int by, Vector3 blockCenter)
        {
            bool nearCliff = false;
            for (int d = 0; d < Dirs.Count && !nearCliff; d++)
            {
                int x = bx + (int)Dirs.X[d], y = by + (int)Dirs.Z[d];
                nearCliff = x >= 0 && y >= 0 && x < s.BlocksPerSide && y < s.BlocksPerSide && s.BlockLevel(x, y) > 0;
            }
            for (int k = 0; k < 4; k++)
            {
                int gx = bx * 2 + k % 2, gy = by * 2 + k / 2, h = Hash(gx * 7 + 1, gy * 13 + 5);
                if (s.IsReservedCell(gx, gy) || h % (nearCliff ? 3 : 29) != 0) continue;
                var c = Cell(gx, gy) + new Vector3((h % 5 - 2) * 0.25f, 0f, (h / 5 % 5 - 2) * 0.25f);
                var go = Rock(art.rocksSmall, c, 0.5f + h % 4 * 0.25f, h);
                if (go != null) cellRocks.Add((gx, gy, go));
            }
        }

        /// <summary>그 지점 지형 윗면 높이.</summary>
        public float TopAt(Vector3 p) =>
            PointToCell(p, out int gx, out int gy) ? s.LevelAt(gx, gy) * s.Config.cellSize : 0f;

        void Line(Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = Prim(PrimitiveType.Cube, parent, pos, scale, GridLine);
            Kill(go.GetComponent<Collider>());
        }

        Renderer Flat(Transform parent, string name, float y, Color c)
        {
            var go = Prim(PrimitiveType.Cube, parent, Vector3.up * y, new Vector3(s.Config.cellSize * 0.92f, 0.04f, s.Config.cellSize * 0.92f), c);
            go.name = name;
            Kill(go.GetComponent<Collider>());
            return go.GetComponent<Renderer>();
        }

        static LineRenderer CreateRing(Transform parent)
        {
            var go = Prim(PrimitiveType.Cube, parent, Vector3.zero, Vector3.zero, Color.white);
            go.name = "RangeRing";
            Kill(go.GetComponent<Collider>());
            var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
            go.GetComponent<MeshRenderer>().enabled = false;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.loop = true;
            lr.positionCount = 48;
            lr.startWidth = lr.endWidth = 0.12f;
            SetColor(lr, new Color(1f, 0.95f, 0.5f));
            lr.enabled = false;
            return lr;
        }

        void ShowRing(Vector3 center, float radius)
        {
            rangeRing.enabled = true;
            for (int i = 0; i < rangeRing.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / rangeRing.positionCount;
                rangeRing.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0.15f, Mathf.Sin(a) * radius));
            }
        }

        MineView GetMine(int region)
        {
            if (mines.TryGetValue(region, out var mv)) return mv;
            mv = new MineView { root = new GameObject($"Mine {region}").transform };
            mv.root.SetParent(root, false);
            int n = DepthState.Size * DepthState.Size;
            mv.tiles = new GameObject[n];
            mv.models = new Transform[n];
            var bed = Prim(PrimitiveType.Cube, mv.root, MineOrigin(region) + new Vector3(0f, -0.6f, 0f), new Vector3(16f, 1f, 16f), new Color(0.06f, 0.07f, 0.15f));
            Kill(bed.GetComponent<Collider>());
            var layout = s.State.regions[region].mine;
            for (int y = 0; y < DepthState.Size; y++)
            for (int x = 0; x < DepthState.Size; x++)
            {
                int i = y * DepthState.Size + x;
                var t = Prim(PrimitiveType.Cube, mv.root, TilePos(region, x, y), Vector3.one, RockColor);
                AddClick(t, ClickKind.Tile, region, x, y);
                mv.tiles[i] = t;
                var tile = layout.At(x, y);
                if (tile.kind == TileKind.Elevator && art.elevator != null)
                {
                    var lift = new GameObject("Elevator").transform;
                    lift.SetParent(mv.root, false);
                    lift.position = TilePos(region, x, y);
                    Model(art.elevator, lift, lift.position + Vector3.up * 0.2f, TileStep * 0.95f);
                    mv.models[i] = lift;
                    continue;
                }
                if (tile.initialOpen) continue;
                var prefab = tile.kind != TileKind.Rock && art.veinTile != null ? art.veinTile : art.rockTile;
                if (prefab == null) continue;
                // 바닥을 기준점으로 둔 받침에 모델을 얹어, 받침 높이만 줄이면 남은 타격 수가 보이게 한다
                var anchor = new GameObject("TileModel").transform;
                anchor.SetParent(mv.root, false);
                anchor.position = TilePos(region, x, y);
                Model(prefab, anchor, anchor.position, TileStep * 0.98f);
                mv.models[i] = anchor;
            }
            mines[region] = mv;
            return mv;
        }

        // viewMine < 0이면 지상. hover는 마우스 아래 격자 칸(없으면 null).
        public void Sync(int viewMine, Selection sel, Vector2Int? hover)
        {
            SurfaceRoot.gameObject.SetActive(viewMine < 0);
            if (viewMine >= 0) GetMine(viewMine);
            foreach (var kv in mines) kv.Value.root.gameObject.SetActive(kv.Key == viewMine);

            SyncSurface(sel, hover);
            if (viewMine >= 0) SyncMine(sel, viewMine);
        }

        void SyncSurface(Selection sel, Vector2Int? hover)
        {
            var st = s.State;
            foreach (var (gx, gy, go) in cellRocks) go.SetActive(s.BuildingAt(gx, gy) == null);
            for (int i = 0; i < st.regions.Count; i++)
            {
                var r = st.regions[i];
                bool picked = sel.kind == SelKind.Region && sel.a == i;
                bool hovered = hover.HasValue && s.RegionOfCell(hover.Value.x, hover.Value.y) == i;
                // 칸 경계가 늘 직선으로 보이지 않게, 개척 상태 색은 마우스를 올린 칸에만 입힌다
                int look = picked ? 3 : r.claimed || !hovered ? 0 : s.IsClaimable(i) ? 1 : 2;
                if (look != regionLook[i])
                {
                    regionLook[i] = look;
                    SetColor(regionPlates[i], new[] { ClaimedColor, ClaimableColor, LockedColor, RegionPicked }[look]);
                    var tint = new[] { Color.white, new Color(0.82f, 0.78f, 0.78f), new Color(0.62f, 0.56f, 0.56f), new Color(0.7f, 1f, 0.7f) }[look];
                    foreach (var t in regionTiles[i]) Tint(t, tint);
                }
                regionGrids[i].SetActive(r.claimed && sel.kind == SelKind.Cell);
                foreach (var d in regionDecor[i]) d.SetActive(!r.claimed);
                if (r.claimed && i != st.startRegion && shafts[i] == null) shafts[i] = CreateShaft(i);
            }

            bool threat = st.phase == Phase.Alarm || st.phase == Phase.Combat;
            for (int d = 0; d < Dirs.Count; d++)
                threatStrips[d].enabled = st.phase == Phase.Final || (threat && System.Array.IndexOf(st.waveDirs, d) >= 0);

            hoverMarker.enabled = hover.HasValue;
            if (hover.HasValue)
            {
                var h = hover.Value;
                hoverMarker.transform.position = Cell(h.x, h.y) + Vector3.up * 0.06f;
                bool ok = s.CanBuildAt(h.x, h.y) || s.BuildingAt(h.x, h.y) != null;
                SetColor(hoverMarker, ok ? HoverOk : HoverBad);
            }
            selectMarker.enabled = sel.kind == SelKind.Cell;
            rangeRing.enabled = false;
            if (sel.kind == SelKind.Cell)
            {
                selectMarker.transform.position = Cell(sel.a, sel.b) + Vector3.up * 0.07f;
                var b = s.BuildingAt(sel.a, sel.b);
                if (b == null || b.type == BuildingType.Gun) ShowRing(Cell(sel.a, sel.b), s.Config.gunRange);
            }
            else if (sel.kind == SelKind.Hq) ShowRing(Hq, s.Config.hqCannonRange);

            // 강화하면 모델이 바뀌므로 단계가 달라진 시설은 다시 만든다
            foreach (var kv in new List<KeyValuePair<Building, GameObject>>(buildingObjs))
                if (kv.Value.name != BuildingName(kv.Key))
                {
                    Kill(kv.Value);
                    buildingObjs.Remove(kv.Key);
                    beams.Remove(kv.Key);
                    gunHeads.Remove(kv.Key);
                    landers.Remove(kv.Key);
                }
            SyncSet(buildingObjs, st.buildings, CreateBuilding, (b, go) =>
            {
                float k = b.Built ? 1f : Mathf.Lerp(1f, 0.3f, b.build / s.Config.buildTime);
                go.transform.localScale = Vector3.one * k;
                bool running = b.Active || (b.Built && b.type == BuildingType.Generator);
                if (gunHeads.TryGetValue(b, out var head))
                {
                    Tint(go, running ? Color.white : OffColor);
                    Tint(head.gameObject, running ? (b.level > 1 ? GunUpColor : GunColor) : OffColor);
                }
                else
                    Tint(go, running ? Color.white : OffColor);
                if (landers.TryGetValue(b, out var lander))
                {
                    // 인원이 도착하기 직전 몇 초 동안 착륙선이 하늘에서 내려온다
                    float eta = s.CrewEta;
                    bool show = eta <= 4f;
                    lander.gameObject.SetActive(show);
                    if (show) lander.localPosition = Vector3.up * Mathf.Lerp(0.2f, 14f, eta / 4f);
                }
                if (beams.TryGetValue(b, out var beam))
                {
                    var target = s.TargetOf(b);
                    beam.enabled = target != null;
                    if (target != null)
                    {
                        var to = V(target.x, target.z) + Vector3.up * 0.6f;
                        var flat = to - head.position;
                        flat.y = 0f;
                        if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.LookRotation(flat);
                        beam.SetPosition(0, head.position + head.forward * 0.9f);
                        beam.SetPosition(1, to);
                    }
                }
            });
            foreach (var b in new List<Building>(beams.Keys))
                if (!buildingObjs.ContainsKey(b)) { beams.Remove(b); gunHeads.Remove(b); }
            foreach (var b in new List<Building>(landers.Keys))
                if (!buildingObjs.ContainsKey(b)) landers.Remove(b);

            var hqPos = Hq;
            foreach (var (region, t) in trucks)
            {
                var from = RegionCenter(region) + new Vector3(s.Config.cellSize * 1.4f, 0f, 0f);
                var to = hqPos + new Vector3(s.Config.cellSize * 1.4f, 0f, 0f);
                float dist = Vector3.Distance(from, to);
                float k = Mathf.PingPong(Time.time * 3f / Mathf.Max(dist, 1f) + region * 0.37f, 1f);
                var pos = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                var dir = (Mathf.Repeat(Time.time * 3f / Mathf.Max(dist, 1f) + region * 0.37f, 2f) < 1f ? to - from : from - to);
                t.position = pos;
                if (dir.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(dir);
            }

            SyncSet(enemyObjs, st.enemies, e =>
            {
                var go = Prim(PrimitiveType.Capsule, SurfaceRoot, Vector3.zero, new Vector3(0.7f, 0.5f, 0.7f), ScoutColor);
                Kill(go.GetComponent<Collider>());
                return go;
            }, (e, go) =>
            {
                // 대지를 넘을 때 순간이동하지 않고 기어오르듯 높이를 따라간다
                float y = Mathf.MoveTowards(go.transform.position.y, TopAt(V(e.x, e.z)) + 0.5f, 6f * Time.deltaTime);
                go.transform.position = new Vector3(e.x, y, e.z);
                float k = Mathf.Lerp(0.45f, 1f, e.hp / e.maxHp);
                go.transform.localScale = new Vector3(0.7f, 0.5f * k + 0.15f, 0.7f);
            });
        }

        GameObject CreateShaft(int region)
        {
            var c = RegionCenter(region);
            var holder = new GameObject("Shaft").transform;
            holder.SetParent(SurfaceRoot, false);
            holder.position = c;
            if (Model(art.pad, holder, c, s.Config.cellSize * 1.9f) == null)
            {
                var pad = Prim(PrimitiveType.Cylinder, holder, c + Vector3.up * 0.05f, new Vector3(4.2f, 0.08f, 4.2f), new Color(0.75f, 0.75f, 0.7f));
                Kill(pad.GetComponent<Collider>());
            }
            if (Model(art.shaft, holder, c + Vector3.up * 0.15f, s.Config.cellSize * 1.3f) == null)
            {
                var lift = Prim(PrimitiveType.Cube, holder, c + Vector3.up * 0.5f, new Vector3(1f, 1f, 1f), ElevatorColor);
                Kill(lift.GetComponent<Collider>());
            }
            var truck = Model(art.truck, SurfaceRoot, c, s.Config.cellSize * 0.7f);
            if (truck != null) trucks.Add((region, truck.transform));
            return holder.gameObject;
        }

        GameObject CreateBuilding(Building b)
        {
            var holder = new GameObject(BuildingName(b));
            holder.transform.SetParent(SurfaceRoot, false);
            var basePos = Cell(b.gx, b.gy) + Vector3.up * 0.05f;
            holder.transform.position = basePos;
            float cell = s.Config.cellSize;
            if (b.type != BuildingType.Gun)
            {
                GameObject main;
                switch (b.type)
                {
                    case BuildingType.Generator: main = Model(b.level > 1 ? art.generatorUp : art.generator, holder.transform, basePos, cell * 0.95f, 45f); break;
                    case BuildingType.Cooler: main = Model(art.cooler, holder.transform, basePos, cell * 0.9f); break;
                    case BuildingType.Radar: main = Model(art.radar, holder.transform, basePos, cell * 0.7f); break;
                    case BuildingType.RepairBay: main = Model(art.repairBay, holder.transform, basePos, cell * 0.95f); break;
                    case BuildingType.Depot: main = Model(art.depot, holder.transform, basePos, cell * 0.95f); break;
                    default: main = Model(art.landingPad, holder.transform, basePos, cell * 0.98f); break;
                }
                if (main == null)
                {
                    var body = Prim(PrimitiveType.Cube, holder.transform, basePos + Vector3.up * 0.8f, new Vector3(1.4f, 1.6f, 1.4f), GenColor);
                    Kill(body.GetComponent<Collider>());
                }
                else if (b.type == BuildingType.RepairBay)
                    Model(art.repairRoof, holder.transform, new Vector3(basePos.x, WorldBounds(main).max.y - 0.05f, basePos.z), cell * 0.8f);
                if (b.type == BuildingType.LandingPad)
                {
                    var anchor = new GameObject("Lander").transform;
                    anchor.SetParent(holder.transform, false);
                    if (Model(art.lander, anchor, basePos, cell * 0.6f) != null) landers[b] = anchor;
                    anchor.gameObject.SetActive(false);
                }
            }
            else
            {
                // KayKit 팩에 포탑이 없어 받침대 모델 위에 기본 도형 포신을 얹는다
                var stand = Model(b.level > 1 && art.gunBaseUp != null ? art.gunBaseUp : art.gunBase, holder.transform, basePos, cell * 0.8f);
                float top = stand != null ? WorldBounds(stand).max.y : basePos.y + 1.2f;
                if (stand == null)
                {
                    var body = Prim(PrimitiveType.Cylinder, holder.transform, basePos + Vector3.up * 0.6f, new Vector3(1.4f, 0.6f, 1.4f), GunColor);
                    Kill(body.GetComponent<Collider>());
                }
                var head = new GameObject("Head").transform;
                head.SetParent(holder.transform, false);
                head.position = new Vector3(basePos.x, top, basePos.z);
                var dome = Prim(PrimitiveType.Cube, head, head.position + Vector3.up * 0.25f, new Vector3(0.9f, 0.5f, 0.9f), GunColor);
                Kill(dome.GetComponent<Collider>());
                var barrel = Prim(PrimitiveType.Cube, head, head.position + new Vector3(0f, 0.3f, 0.6f), new Vector3(0.3f, 0.3f, 1.2f), GunColor);
                Kill(barrel.GetComponent<Collider>());
                gunHeads[b] = head;
                beams[b] = CreateBeam(head);
            }
            return holder;
        }

        static string BuildingName(Building b) => $"{b.type}{b.level}";

        static LineRenderer CreateBeam(Transform parent)
        {
            // 기본 도형의 URP Lit 재질을 재사용해야 Web 빌드에서 셰이더가 빠지지 않는다
            var go = new GameObject("Beam");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = parent.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            lr.startWidth = lr.endWidth = 0.12f;
            SetColor(lr, new Color(1f, 0.9f, 0.3f));
            lr.positionCount = 2;
            lr.enabled = false;
            return lr;
        }

        void SyncMine(Selection sel, int region)
        {
            var mv = GetMine(region);
            var d = s.State.regions[region].mine;
            for (int y = 0; y < DepthState.Size; y++)
            for (int x = 0; x < DepthState.Size; x++)
            {
                int i = y * DepthState.Size + x;
                var t = d.At(x, y);
                var go = mv.tiles[i];
                var model = mv.models[i];
                bool selected = sel.kind == SelKind.Tile && sel.a == region && sel.b == x && sel.c == y;
                Color c;
                float h;
                if (t.open)
                {
                    h = 0.2f;
                    c = t.kind == TileKind.Elevator ? ElevatorColor
                        : t.kind == TileKind.Vein ? Color.Lerp(DugColor, VeinColor, 0.5f)
                        : t.kind == TileKind.Crystal ? Color.Lerp(DugColor, CrystalColor, 0.5f)
                        : t.initialOpen ? FloorColor : DugColor;
                }
                else
                {
                    // 남은 타격 수만큼 높이가 줄어 진행도가 보이게 한다
                    h = Mathf.Lerp(RockHeight, 0.6f, (float)t.hits / s.HitsRequired(t));
                    bool diggable = s.CanDig(region, x, y);
                    c = t.kind == TileKind.Vein ? VeinColor
                        : t.kind == TileKind.Crystal ? CrystalColor
                        : diggable ? RockDiggable : RockColor;
                    if (!diggable && t.kind != TileKind.Rock) c *= 0.55f;
                }
                if (selected) c = Selected;
                go.transform.localScale = new Vector3(TileStep * 0.95f, h, TileStep * 0.95f);
                go.transform.position = TilePos(region, x, y) + Vector3.up * (h / 2f);

                bool lift = t.kind == TileKind.Elevator;
                bool useModel = model != null && (!t.open || lift);
                if (model != null)
                {
                    model.gameObject.SetActive(useModel);
                    if (useModel && lift) Tint(model.gameObject, selected ? Selected : Color.white);
                    else if (useModel)
                    {
                        model.localScale = new Vector3(1f, h / RockHeight, 1f);
                        Tint(model.gameObject, c, flat: true);
                    }
                }
                var r = go.GetComponent<Renderer>();
                r.enabled = !useModel;
                SetColor(r, c);
            }

            SyncSet(minerObjs, s.State.miners.FindAll(m => m.region == region), CreateMiner, (m, go) =>
            {
                float k = m.Built ? 1f : Mathf.Lerp(1f, 0.3f, m.build / s.Config.buildTime);
                float bob = m.Active ? Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.08f : 0f;
                go.transform.localScale = new Vector3(k, k + bob, k);
                if (art.drill != null)
                {
                    var tint = m.crystal ? new Color(0.85f, 0.6f, 1f) : m.level > 1 ? new Color(1f, 0.75f, 0.5f) : Color.white;
                    Tint(go, m.Active ? tint : OffColor);
                }
                else
                {
                    var c = m.crystal ? CrystalColor : m.level > 1 ? new Color(1f, 0.35f, 0.1f) : MinerColor;
                    SetColor(go.GetComponentInChildren<MeshRenderer>(), m.Active ? c : OffColor);
                }
            });
        }

        GameObject CreateMiner(Miner m)
        {
            var holder = new GameObject("Miner").transform;
            holder.SetParent(GetMine(m.region).root, false);
            var basePos = TilePos(m.region, m.x, m.y) + Vector3.up * 0.2f;
            holder.position = basePos;
            if (Model(art.drill, holder, basePos, 1.7f) == null)
            {
                var go = Prim(PrimitiveType.Cylinder, holder, basePos + Vector3.up * 0.7f, new Vector3(1f, 0.7f, 1f), MinerColor);
                Kill(go.GetComponent<Collider>());
            }
            return holder.gameObject;
        }

        // 모델을 가로 폭 footprint에 맞춰 줄이고 바닥을 basePos에 맞춘다
        static GameObject Model(GameObject prefab, Transform parent, Vector3 basePos, float footprint, float yaw = 0f)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            var b = WorldBounds(go);
            float size = Mathf.Max(b.size.x, b.size.z);
            if (size > 0.001f) go.transform.localScale = Vector3.one * (footprint / size);
            b = WorldBounds(go);
            go.transform.position += basePos - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void SyncSet<T>(Dictionary<T, GameObject> objs, List<T> items, System.Func<T, GameObject> create, System.Action<T, GameObject> update)
        {
            var alive = new HashSet<T>(items);
            var dead = new List<T>();
            foreach (var kv in objs) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var k in dead) { Kill(objs[k]); objs.Remove(k); }
            foreach (var item in items)
            {
                if (!objs.TryGetValue(item, out var go)) objs[item] = go = create(item);
                update(item, go);
            }
        }

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 worldPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            SetColor(go.GetComponent<Renderer>(), color);
            return go;
        }

        static void AddClick(GameObject go, ClickKind kind, int a = 0, int b = 0, int c = 0)
        {
            var click = go.AddComponent<Clickable>();
            click.kind = kind;
            click.a = a;
            click.b = b;
            click.c = c;
        }

        // flat이면 텍스처를 흰색으로 덮어 색을 그대로 보이게 한다 (주황 지형 메시를 광산 남색으로 쓰기 위해)
        static void Tint(GameObject go, Color c, bool flat = false)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) SetColor(r, c, flat);
        }

        static void SetColor(Renderer r, Color c, bool flat = false)
        {
            if (flat)
            {
                if (mpbFlat == null)
                {
                    mpbFlat = new MaterialPropertyBlock();
                    mpbFlat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                }
                mpbFlat.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpbFlat);
                return;
            }
            mpb ??= new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb);
        }
    }
}

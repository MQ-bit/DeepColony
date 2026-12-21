using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시뮬레이션 상태를 그린다. 상태는 읽기만 한다.
    // 클릭 판정은 기본 도형 콜라이더가 맡고, ArtSet 모델은 그 위에 얹는 표시용이다.
    public class WorldView
    {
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
        static readonly Color VeinColor = new Color(0.2f, 0.85f, 1f);
        static readonly Color CrystalColor = new Color(0.7f, 0.3f, 1f);
        static readonly Color MinerColor = new Color(1f, 0.55f, 0.15f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly Transform root;
        public readonly Transform SurfaceRoot;

        readonly Renderer[] regionPlates;
        readonly List<GameObject>[] regionTiles;
        readonly int[] regionLook;
        readonly GameObject[] regionGrids;
        readonly List<GameObject>[] regionDecor;
        readonly Renderer[] threatStrips = new Renderer[Dirs.Count];
        readonly Renderer hoverMarker;
        readonly Renderer selectMarker;
        readonly LineRenderer rangeRing;
        readonly Dictionary<Building, GameObject> buildingObjs = new Dictionary<Building, GameObject>();
        readonly Dictionary<Building, LineRenderer> beams = new Dictionary<Building, LineRenderer>();
        readonly Dictionary<Building, Transform> gunHeads = new Dictionary<Building, Transform>();
        readonly Dictionary<Building, Transform> landers = new Dictionary<Building, Transform>();
        readonly Dictionary<Miner, (Vector3 from, Vector3 to, Transform truck, List<GameObject> parts)> minerHaul =
            new Dictionary<Miner, (Vector3, Vector3, Transform, List<GameObject>)>();
        readonly List<(int gx, int gy, GameObject go)> depositObjs = new List<(int, int, GameObject)>();
        readonly Dictionary<(int, int), int> rampDirs = new Dictionary<(int, int), int>();
        readonly List<(int gx, int gy, GameObject go)> cellRocks = new List<(int, int, GameObject)>();
        readonly List<(int bx, int by, GameObject go)> craters = new List<(int, int, GameObject)>();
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
            BuildRim();
            BuildDeposits();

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
            Recolor(go, SoilColor(pos));
            return go;
        }

        const int RimRings = 6;
        const float OutsideShade = 0.72f;
        public static readonly Color HazeColor = new Color(0.74f, 0.47f, 0.34f);

        /// <summary>안개 시작·끝을 카메라 거리에 맞춘다. 확대해도 맵 안은 맑고 가장자리 너머만 흐려진다.</summary>
        public static void ApplyHaze(Camera cam, float distance)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HazeColor;
            // 화면 위쪽 끝이 카메라에서 거리의 약 1.35배라, 그 너머부터 짙어지게 비율로 둔다
            RenderSettings.fogStartDistance = distance * 1.05f;
            RenderSettings.fogEndDistance = distance * 2.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HazeColor;
        }

        static readonly Color OutsideSoil = new Color(0.62f, 0.34f, 0.2f);

        // 맵 바깥 땅: 절벽 발치의 어두운 흙에서 시작해 안개색으로 번져, 먼 곳에서 배경과 경계 없이 이어진다
        static Material OutsideGround(float size, float from, float to)
        {
            const int res = 128;
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[res * res];
            for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float wx = ((x + 0.5f) / res - 0.5f) * size, wz = ((y + 0.5f) / res - 0.5f) * size;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz))));
                px[y * res + x] = Color.Lerp(OutsideSoil, HazeColor, t);
            }
            tex.SetPixels(px);
            tex.Apply();
            var mat = new Material(PlainMaterial()) { hideFlags = HideFlags.DontSave };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            return mat;
        }

        // 맵 둘레를 빈틈없는 절벽 두 겹으로 막고, 그 바깥은 어둡게 칠한 땅과 드문 대지가 안개 속으로 이어진다
        void BuildRim()
        {
            if (art.terrainTall == null || art.terrainLow == null) return;
            float half = s.HalfWorld, block = s.Config.cellSize * 2f;
            int n = s.BlocksPerSide;

            float size = (half + block * RimRings) * 4f;
            var ground = Prim(PrimitiveType.Quad, SurfaceRoot, new Vector3(0f, -0.1f, 0f), new Vector3(size, size, 1f), Color.white);
            ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Kill(ground.GetComponent<Collider>());
            ground.GetComponent<Renderer>().sharedMaterial = OutsideGround(size, half + block, half + block * RimRings);

            for (int by = -RimRings; by < n + RimRings; by++)
            for (int bx = -RimRings; bx < n + RimRings; bx++)
            {
                int ring = RingOf(bx, by), level = LevelOfBlock(bx, by);
                if (ring < 0 || level == 0) continue;
                var pos = BlockCenter(bx, by);
                int h = Hash(bx * 7 + 500, by * 13 + 500);
                float top = level * s.Config.cellSize;
                var piece = level == 1 ? Terrain(art.terrainLow, pos, top, h % 4 * 90f) : Terrain(art.terrainTall, pos, top - block / 2f, h % 4 * 90f);
                Recolor(piece, SoilColor(pos) * (ring < 2 ? 1f : OutsideShade));
                if (h % 3 != 1) PlateauRocks(pos + Vector3.up * top, Mathf.Min(level, 2), h);
            }
            CliffWalls();
        }

        int RingOf(int bx, int by)
        {
            int n = s.BlocksPerSide;
            return Mathf.Max(Mathf.Max(-bx - 1, bx - n), Mathf.Max(-by - 1, by - n));
        }

        Vector3 BlockCenter(int bx, int by)
        {
            float block = s.Config.cellSize * 2f;
            return new Vector3(-s.HalfWorld + (bx + 0.5f) * block, 0f, -s.HalfWorld + (by + 0.5f) * block);
        }

        // 맵 안은 지형 생성 결과, 둘레 두 겹은 3단 절벽, 그 바깥은 드문 대지
        int LevelOfBlock(int bx, int by)
        {
            int ring = RingOf(bx, by);
            if (ring < 0) return s.BlockLevel(bx, by);
            if (ring >= RimRings) return 0;
            int h = Hash(bx * 7 + 500, by * 13 + 500);
            if (ring < 2) return ring == 0 && h % 5 == 0 ? 2 : 3;
            return h % (ring + 1) == 0 ? 2 + h % 2 : 0;
        }

        // 높은 블록에서 낮은 이웃으로 드러난 면마다 바위 절벽을 세워 상자 모양 옆면을 가린다. 경사로는 내려가는 쪽만 비우고 옆면은 낮게 두른다
        void CliffWalls()
        {
            if (art.cliffWalls.Length == 0) return;
            float block = s.Config.cellSize * 2f, step = s.Config.cellSize;
            int n = s.BlocksPerSide;
            for (int by = -RimRings; by < n + RimRings; by++)
            for (int bx = -RimRings; bx < n + RimRings; bx++)
            {
                int level = LevelOfBlock(bx, by);
                if (level == 0) continue;
                bool ramp = rampDirs.TryGetValue((bx, by), out int rampDir);
                int ring = RingOf(bx, by);
                for (int d = 0; d < Dirs.Count; d++)
                {
                    int nx = bx + (int)Dirs.X[d], ny = by + (int)Dirs.Z[d];
                    int below = LevelOfBlock(nx, ny);
                    if (below >= level || (ramp && d == rampDir)) continue;
                    float rise = ramp && d != (rampDir + 2) % Dirs.Count ? 0.55f : 1f;
                    int h = Hash(bx * 17 + d * 5 + 900, by * 23 + 900);
                    var prefab = art.cliffWalls[h % art.cliffWalls.Length];
                    if (prefab == null) continue;
                    var go = Object.Instantiate(prefab, SurfaceRoot);
                    var rot = Quaternion.Euler(0f, d * 90f, 0f);
                    // 길이는 이웃 벽과 살짝 겹치게, 깊이는 윗면 가장자리 띠만 덮게 줄인다
                    var scale = new Vector3((block + 0.8f) / 20f, (level - below) * step * rise / CliffPieceHeight, 0.28f);
                    // 상자 블록의 모서리 깎임보다 바깥에 벽면이 오도록 조금 밀어낸다
                    var edge = BlockCenter(bx, by) + new Vector3(Dirs.X[d], 0f, Dirs.Z[d]) * (block / 2f + 0.35f);
                    go.transform.rotation = rot;
                    go.transform.localScale = scale;
                    // 조각 윗면 띠는 대지 윗면 아래로 살짝 묻어 들쭉날쭉한 가장자리만 드러나게 한다
                    go.transform.position = edge + rot * new Vector3(10f * scale.x, 0f, 0f) + Vector3.up * (below * step - 0.06f);
                    if (art.cliffMaterial != null)
                        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = art.cliffMaterial;
                    Recolor(go, Color.white * ((ring >= 2 ? OutsideShade : 1f) * (0.94f + h % 4 * 0.04f)));
                }
            }
        }

        const float CliffPieceHeight = 14.4f;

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
                Crater(bx, by, pos, h);
                return Terrain(art.terrainTall, pos, -block / 2f, yaw);
            }
            if (level == 2 || h % 3 != 0) PlateauRocks(pos + Vector3.up * level * s.Config.cellSize, level, h);
            if (level == 2) return Terrain(art.terrainTall, pos, block / 2f, yaw);
            if (art.terrainSlope != null && h % 3 == 0)
                for (int d = 0; d < Dirs.Count; d++)
                {
                    int x = bx + (int)Dirs.X[d], y = by + (int)Dirs.Z[d];
                    if (x < 0 || y < 0 || x >= s.BlocksPerSide || y >= s.BlocksPerSide || s.BlockLevel(x, y) != 0) continue;
                    rampDirs[(bx, by)] = d;
                    var ramp = Terrain(art.terrainSlope, pos, block / 4f, HighYaw[d]);
                    ramp.transform.localScale = Vector3.Scale(ramp.transform.localScale, new Vector3(1f, 0.5f, 1f));
                    return ramp;
                }
            return Terrain(art.terrainLow, pos, block / 2f, yaw);
        }

        // 짙은 산화철 흙과 밝은 먼지 지대가 얼룩지게 섞고, 블록마다 밝기를 살짝 흔든다
        Color SoilColor(Vector3 p)
        {
            float v = TerrainGen.Soil(s.State.mapSeed, p.x * 0.045f, p.z * 0.045f);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - 0.3f) / 0.4f));
            // 원본 지형 텍스처의 밝은 주황을 녹슨 붉은 갈색으로 눌러 화성 흙빛을 낸다
            var c = Color.Lerp(new Color(0.8f, 0.72f, 0.74f), new Color(0.92f, 0.86f, 0.86f), t);
            float jitter = 1f + (Hash(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f)) % 5 - 2) * 0.01f;
            return c * jitter;
        }

        static readonly Color OreTint = new Color(0.6f, 1.05f, 1.25f);
        static readonly Color CrystalTint = new Color(1.25f, 0.6f, 1.5f);

        // 광맥은 푸른 광석 덩어리, 결정맥은 보랏빛 뾰족 바위로 칸 위에 드러낸다. 채굴기가 서면 숨긴다
        void BuildDeposits()
        {
            for (int gy = 0; gy < s.GridSide; gy++)
            for (int gx = 0; gx < s.GridSide; gx++)
            {
                var d = s.DepositAt(gx, gy);
                if (d == Deposit.None) continue;
                var holder = new GameObject(d.ToString());
                holder.transform.SetParent(SurfaceRoot, false);
                var c = Cell(gx, gy);
                int h = Hash(gx * 5 + 2, gy * 11 + 7);
                bool crystal = d == Deposit.Crystal;
                var set = crystal && art.rockSpires.Length > 0 ? art.rockSpires : art.rocksSmall;
                for (int k = 0; k < (crystal ? 3 : 4); k++)
                {
                    float a = (h + k * 97) % 360 * Mathf.Deg2Rad, r = k == 0 ? 0f : 0.55f;
                    var pos = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float size = crystal ? (k == 0 ? 1.1f : 0.7f) : (k == 0 ? 1.0f : 0.6f);
                    GameObject go = set.Length > 0
                        ? Model(set[(h + k) % set.Length], holder.transform, pos, size, (h + k * 61) % 360)
                        : Prim(PrimitiveType.Cube, holder.transform, pos + Vector3.up * size * 0.3f, Vector3.one * size * 0.6f, Color.white);
                    if (go == null) continue;
                    if (go.TryGetComponent<Collider>(out var col)) Kill(col);
                    if (art.depositMaterial != null)
                        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = art.depositMaterial;
                    Recolor(go, crystal ? CrystalTint : OreTint);
                }
                depositObjs.Add((gx, gy, holder));
            }
        }

        // 숲 팩 돌은 회색이라 화성 흙빛으로 물들인다
        static readonly Color RockTint = new Color(1.35f, 0.82f, 0.6f);

        GameObject Rock(GameObject[] set, Vector3 pos, float footprint, int h)
        {
            if (set == null || set.Length == 0) return null;
            var go = Model(set[h % set.Length], SurfaceRoot, pos, footprint, h % 360);
            if (go == null) return null;
            if (art.rockMaterial != null)
            {
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = art.rockMaterial;
                Recolor(go, Color.white * (0.9f + h % 5 * 0.05f));
            }
            else Recolor(go, RockTint);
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
            // 일부 블록은 잔돌이 흩어진 돌밭으로 만들어 평지를 덜 단조롭게 한다
            bool field = Hash(bx * 3 + 11, by * 5 + 7) % 6 == 2;
            for (int k = 0; k < 4; k++)
            {
                int gx = bx * 2 + k % 2, gy = by * 2 + k / 2, h = Hash(gx * 7 + 1, gy * 13 + 5);
                if (s.IsReservedCell(gx, gy) || s.DepositAt(gx, gy) != Deposit.None) continue;
                int count = field ? 1 + h % 3 : h % (nearCliff ? 3 : 29) == 0 ? 1 : 0;
                for (int j = 0; j < count; j++)
                {
                    int hj = Hash(gx * 7 + j * 31 + 1, gy * 13 + j * 17 + 5);
                    var c = Cell(gx, gy) + new Vector3((hj % 7 - 3) * 0.3f, 0f, (hj / 7 % 7 - 3) * 0.3f);
                    var go = Rock(art.rocksSmall, c, (field ? 0.35f : 0.5f) + hj % 4 * 0.2f, hj);
                    if (go != null) cellRocks.Add((gx, gy, go));
                }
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

        bool Occupied(int gx, int gy) => s.BuildingAt(gx, gy) != null || s.MinerAt(gx, gy) != null;

        /// <summary>hover는 마우스 아래 격자 칸(없으면 null).</summary>
        public void Sync(Selection sel, Vector2Int? hover)
        {
            var st = s.State;
            foreach (var (gx, gy, go) in cellRocks) go.SetActive(!Occupied(gx, gy));
            foreach (var (gx, gy, go) in depositObjs) go.SetActive(s.MinerAt(gx, gy) == null);
            foreach (var (bx, by, go) in craters)
                go.SetActive(!Occupied(bx * 2, by * 2) && !Occupied(bx * 2 + 1, by * 2)
                    && !Occupied(bx * 2, by * 2 + 1) && !Occupied(bx * 2 + 1, by * 2 + 1));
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
                    foreach (var t in regionTiles[i])
                        if (look == 0) ClearTint(t);
                        else Tint(t, tint);
                }
                regionGrids[i].SetActive(r.claimed && sel.kind == SelKind.Cell);
                foreach (var d in regionDecor[i]) d.SetActive(!r.claimed);
            }

            bool threat = st.phase == Phase.Alarm || st.phase == Phase.Combat;
            for (int d = 0; d < Dirs.Count; d++)
                threatStrips[d].enabled = st.phase == Phase.Final || (threat && System.Array.IndexOf(st.waveDirs, d) >= 0);

            hoverMarker.enabled = hover.HasValue;
            if (hover.HasValue)
            {
                var h = hover.Value;
                hoverMarker.transform.position = Cell(h.x, h.y) + Vector3.up * 0.06f;
                bool ok = s.CanPlaceMinerAt(h.x, h.y) || Occupied(h.x, h.y);
                SetColor(hoverMarker, ok ? HoverOk : HoverBad);
            }
            selectMarker.enabled = sel.kind == SelKind.Cell;
            rangeRing.enabled = false;
            if (sel.kind == SelKind.Cell)
            {
                selectMarker.transform.position = Cell(sel.a, sel.b) + Vector3.up * 0.07f;
                var b = s.BuildingAt(sel.a, sel.b);
                if (b != null ? b.type == BuildingType.Gun : s.CanBuildAt(sel.a, sel.b)) ShowRing(Cell(sel.a, sel.b), s.Config.gunRange);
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

            SyncSet(minerObjs, st.miners, CreateMiner, (m, go) =>
            {
                float k = m.Built ? 1f : Mathf.Lerp(1f, 0.3f, m.build / s.Config.buildTime);
                float bob = m.Active ? Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.08f : 0f;
                go.transform.localScale = new Vector3(k, k + bob, k);
                var tint = m.crystal ? new Color(0.85f, 0.6f, 1f) : m.level > 1 ? new Color(1f, 0.75f, 0.5f) : Color.white;
                Tint(go, m.Active ? tint : OffColor);
            });
            foreach (var m in new List<Miner>(minerHaul.Keys))
                if (!minerObjs.ContainsKey(m))
                {
                    foreach (var o in minerHaul[m].parts) Kill(o);
                    minerHaul.Remove(m);
                }
            // 가동 중인 채굴기마다 트럭이 본부까지 광물을 실어 나른다
            foreach (var kv in minerHaul)
            {
                var (from, to, truck) = (kv.Value.from, kv.Value.to, kv.Value.truck);
                if (truck == null || !kv.Key.Active) continue;
                float dist = Mathf.Max(Vector3.Distance(from, to), 1f), phase = Time.time * 3f / dist + kv.Key.id * 0.37f;
                truck.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.PingPong(phase, 1f)));
                var dir = Mathf.Repeat(phase, 2f) < 1f ? to - from : from - to;
                if (dir.sqrMagnitude > 0.01f) truck.rotation = Quaternion.LookRotation(dir);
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

        GameObject CreateMiner(Miner m)
        {
            var holder = new GameObject("Miner").transform;
            holder.SetParent(SurfaceRoot, false);
            var basePos = Cell(m.gx, m.gy) + Vector3.up * 0.05f;
            holder.position = basePos;
            if (Model(art.drill, holder, basePos, s.Config.cellSize * 0.9f) == null)
            {
                var go = Prim(PrimitiveType.Cylinder, holder, basePos + Vector3.up * 0.7f, new Vector3(1f, 0.7f, 1f), m.crystal ? CrystalColor : MinerColor);
                Kill(go.GetComponent<Collider>());
            }
            if (!m.crystal)
            {
                // 채굴기 옆에서 본부 옆까지 트럭 길을 낸다
                var side = new Vector3(s.Config.cellSize * 0.5f, 0f, -s.Config.cellSize * 0.5f);
                var from = basePos + side;
                var to = Hq + new Vector3(s.Config.cellSize * 1.4f, 0f, -s.Config.cellSize * 1.4f);
                var parts = new List<GameObject>(Tracks(from, to));
                var truck = Model(art.truck, SurfaceRoot, from, s.Config.cellSize * 0.6f);
                if (truck != null) parts.Add(truck);
                minerHaul[m] = (from, to, truck != null ? truck.transform : null, parts);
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

        // MaterialPropertyBlock은 SRP Batcher 묶음에서 빠져 드로우콜이 늘어난다. 색만 다른 재질을 만들어 공유한다
        static readonly Dictionary<(Material, int), Material> recolored = new Dictionary<(Material, int), Material>();

        // 색을 1/40 단위로 끊어 재질 수가 무한히 늘지 않게 한다
        static Material Recolored(Material m, Color c)
        {
            int r8 = Mathf.RoundToInt(c.r * 40f), g8 = Mathf.RoundToInt(c.g * 40f), b8 = Mathf.RoundToInt(c.b * 40f);
            int key = r8 << 16 | g8 << 8 | b8;
            if (recolored.TryGetValue((m, key), out var v) && v != null) return v;
            v = new Material(m) { hideFlags = HideFlags.DontSave, name = m.name + "_" + key };
            v.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(r8 / 40f, g8 / 40f, b8 / 40f));
            recolored[(m, key)] = v;
            return v;
        }

        static void Recolor(GameObject go, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) mats[i] = Recolored(mats[i], c);
                r.sharedMaterials = mats;
            }
        }

        static void ClearTint(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(null);
        }

        static Material plainMat;
        static Mesh craterMesh;

        // 기본 도형 재질. 텍스처 없는 단색이라 크레이터와 바퀴 자국에 쓴다
        static Material PlainMaterial()
        {
            if (plainMat != null) return plainMat;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plainMat = tmp.GetComponent<Renderer>().sharedMaterial;
            Kill(tmp);
            return plainMat;
        }

        // 로우폴리 크레이터: 0번 서브메시는 움푹한 바닥, 1번은 솟은 테두리. 면마다 꼭짓점을 따로 둬 각진 음영이 나게 한다
        static Mesh CraterMesh()
        {
            if (craterMesh != null) return craterMesh;
            const int seg = 9;
            float[] r = { 0f, 0.55f, 0.78f, 0.92f, 1.25f };
            float[] y = { 0.03f, 0.05f, 0.16f, 0.2f, 0.01f };
            var verts = new List<Vector3>();
            var floor = new List<int>();
            var rim = new List<int>();
            Vector3 P(int ring, int k) { float a = k * Mathf.PI * 2f / seg; return new Vector3(Mathf.Cos(a) * r[ring], y[ring], Mathf.Sin(a) * r[ring]); }
            void Tri(List<int> list, Vector3 a, Vector3 b, Vector3 c) { list.Add(verts.Count); verts.Add(a); list.Add(verts.Count); verts.Add(b); list.Add(verts.Count); verts.Add(c); }
            for (int k = 0; k < seg; k++)
            {
                Tri(floor, new Vector3(0f, y[0], 0f), P(1, k + 1), P(1, k));
                for (int ring = 1; ring < r.Length - 1; ring++)
                {
                    var list = ring == 1 ? floor : rim;
                    Tri(list, P(ring, k), P(ring, k + 1), P(ring + 1, k + 1));
                    Tri(list, P(ring, k), P(ring + 1, k + 1), P(ring + 1, k));
                }
            }
            craterMesh = new Mesh { name = "Crater", hideFlags = HideFlags.DontSave };
            craterMesh.SetVertices(verts);
            craterMesh.subMeshCount = 2;
            craterMesh.SetTriangles(floor, 0);
            craterMesh.SetTriangles(rim, 1);
            craterMesh.RecalculateNormals();
            craterMesh.RecalculateBounds();
            return craterMesh;
        }

        // 칸 가운데(본부·광산 입구 자리)를 피해 평지 블록에 가끔 크레이터를 둔다. 위에 건물이 서면 숨긴다
        void Crater(int bx, int by, Vector3 blockCenter, int h)
        {
            int per = s.Config.cellsPerRegion / 2, lx = bx % per, ly = by % per;
            if (h % 9 != 4 || (lx >= 1 && lx <= per - 2 && ly >= 1 && ly <= per - 2)) return;
            for (int k = 0; k < 4; k++)
                if (s.DepositAt(bx * 2 + k % 2, by * 2 + k / 2) != Deposit.None) return;
            var go = new GameObject("Crater");
            go.transform.SetParent(SurfaceRoot, false);
            var off = new Vector3((h % 3 - 1) * 0.6f, 0f, (h / 3 % 3 - 1) * 0.6f);
            go.transform.position = blockCenter + off;
            go.transform.rotation = Quaternion.Euler(0f, h % 360, 0f);
            float size = s.Config.cellSize * (0.55f + h % 4 * 0.12f);
            go.transform.localScale = new Vector3(size, size * 0.8f, size);
            go.AddComponent<MeshFilter>().sharedMesh = CraterMesh();
            var soil = SoilColor(blockCenter);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                Recolored(PlainMaterial(), soil * new Color(0.62f, 0.4f, 0.3f)),
                Recolored(PlainMaterial(), soil * new Color(0.95f, 0.6f, 0.45f)),
            };
            craters.Add((bx, by, go));
        }

        // 광산 입구에서 본부로 가는 트럭 길에 바퀴 자국 두 줄을 남긴다
        GameObject[] Tracks(Vector3 from, Vector3 to)
        {
            var dir = to - from;
            float len = dir.magnitude;
            var parts = new GameObject[2];
            if (len < 0.5f) return new GameObject[0];
            var side = Vector3.Cross(Vector3.up, dir / len) * 0.4f;
            for (int k = -1; k <= 1; k += 2)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Track";
                Kill(strip.GetComponent<Collider>());
                strip.transform.SetParent(SurfaceRoot, false);
                strip.transform.position = (from + to) / 2f + side * k + Vector3.up * 0.004f;
                strip.transform.rotation = Quaternion.LookRotation(dir);
                strip.transform.localScale = new Vector3(0.14f, 0.002f, len);
                strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Recolor(strip, SoilColor((from + to) / 2f) * new Color(0.86f, 0.62f, 0.5f));
                parts[(k + 1) / 2] = strip;
            }
            return parts;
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

        static void AddClick(GameObject go, ClickKind kind) => go.AddComponent<Clickable>().kind = kind;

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

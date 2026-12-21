using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시뮬레이션 상태를 그린다. 상태는 읽기만 한다.
    // 클릭 판정은 기본 도형 콜라이더가 맡고, ArtSet 모델은 그 위에 얹는 표시용이다.
    public partial class WorldView
    {
        const float RegionGap = 0.3f;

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
        readonly Mesh[] groundMeshes;
        readonly int[] regionLook;
        readonly GameObject[] regionGrids;
        readonly List<GameObject>[] regionDecor;
        readonly GameObject[] entryMarkers = new GameObject[Dirs.Count];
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
        readonly List<(int gx, int gy, GameObject go)> cellRocks = new List<(int, int, GameObject)>();
        sealed class Impact
        {
            public int bx, by, region, start;
            public float[] heights;
            public bool flattened;
            public readonly List<GameObject> fragments = new List<GameObject>();
        }
        readonly List<Impact> impacts = new List<Impact>();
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
            groundMeshes = new Mesh[n];
            regionLook = new int[n];
            regionGrids = new GameObject[n];
            regionDecor = new List<GameObject>[n];
            BuildSurface();
            if (parent.GetComponent<GameBootstrap>() != null) CreateWorker();

            hoverMarker = Flat(SurfaceRoot, "Hover", 0.06f, HoverOk);
            selectMarker = Flat(SurfaceRoot, "Selected", 0.07f, Selected);
            rangeRing = CreateRing(SurfaceRoot);
        }

        Texture2D soilTexture;
        Material soilMaterial;

        public void Destroy()
        {
            Kill(root.gameObject);
            if (cliffMesh != null) Kill(cliffMesh);
            if (strata != null) Kill(strata);
            if (cliffSurface != null) Kill(cliffSurface);
            if (soilMaterial != null) Kill(soilMaterial);
            if (soilTexture != null) Kill(soilTexture);
            foreach (var mesh in groundMeshes) if (mesh != null) Kill(mesh);
        }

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

        public Vector3 AreaCenter(int x, int y, int width, int height) =>
            Cell(x, y) + V(width - 1, height - 1) * (s.Config.cellSize * 0.5f);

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
            BuildGround();
            float regionSize = cfg.cellsPerRegion * cfg.cellSize;
            int per = cfg.cellsPerRegion / 2;
            for (int i = 0; i < s.State.regions.Count; i++)
            {
                var c = RegionCenter(i);
                var reg = s.State.regions[i];
                var surface = new GameObject("Ground");
                surface.transform.SetParent(SurfaceRoot, false);
                surface.transform.position = c;
                var collider = surface.AddComponent<BoxCollider>();
                collider.size = new Vector3(regionSize, 0.1f, regionSize);
                collider.center = Vector3.down * 0.05f;
                AddClick(surface, ClickKind.Ground);
                groundMeshes[i] = BuildRegionMesh(i, per);
                surface.AddComponent<MeshFilter>().sharedMesh = groundMeshes[i];
                var renderer = surface.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = soilMaterial;
                regionPlates[i] = renderer;
                regionLook[i] = -1;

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
                if (s.LandscapeOf(i) == Landscape.Wreck)
                {
                    regionDecor[i].Add(BuildWreck(c, Hash(i, (int)s.State.mapSeed)));
                    continue;
                }
                for (int k = 0; k < 2 && art.decor.Length > 0; k++)
                {
                    int h = Hash(i * 17 + k, (int)s.State.mapSeed);
                    int gx = reg.x * cfg.cellsPerRegion + h % per + k * per;
                    int gy = reg.y * cfg.cellsPerRegion + h / per % cfg.cellsPerRegion;
                    if (s.DepositAt(gx, gy) != Deposit.None || s.LevelAt(gx, gy) != 0) continue;
                    var go = Model(art.decor[h % art.decor.Length], SurfaceRoot, Cell(gx, gy),
                        cfg.cellSize * (0.55f + 0.12f * (h % 4)), h % 360);
                    if (go != null) regionDecor[i].Add(go);
                }
            }

            var hq = Prim(PrimitiveType.Cube, SurfaceRoot, Hq + Vector3.up, new Vector3(cfg.cellSize * GameSession.HqSize, 2f, cfg.cellSize * GameSession.HqSize), HqColor);
            AddClick(hq, ClickKind.Hq);
            var hqModel = Model(art.hq, SurfaceRoot, Hq, cfg.cellSize * GameSession.HqSize);
            if (hqModel != null)
            {
                hq.GetComponent<Renderer>().enabled = false;
                Model(art.hqRoof, SurfaceRoot, new Vector3(Hq.x, WorldBounds(hqModel).max.y - 0.05f, Hq.z), cfg.cellSize * GameSession.HqSize * 0.85f);
            }
            BuildRim();
            BuildDeposits();

            for (int d = 0; d < Dirs.Count; d++)
            {
                var marker = new GameObject("Entry " + Dirs.Names[d]);
                marker.transform.SetParent(SurfaceRoot, false);
                marker.transform.position = V(Dirs.X[d], Dirs.Z[d]) * s.HalfWorld + Vector3.up * 0.04f;
                marker.transform.rotation = Quaternion.Euler(0, d * 90f, 0);
                for (int k = -2; k <= 2; k++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var arm = Prim(PrimitiveType.Cube, marker.transform, Vector3.zero,
                        new Vector3(1.65f, 0.035f, 0.26f), ThreatColor);
                    arm.transform.localPosition = new Vector3(k * cfg.spawnSpread * 0.45f + sign * 0.63f, 0, 0);
                    arm.transform.localRotation = Quaternion.Euler(0, -sign * 35f, 0);
                    Kill(arm.GetComponent<Collider>());
                    arm.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                entryMarkers[d] = marker;
                marker.SetActive(false);
            }
        }

        // 정수 하나로 칸마다 다르지만 매번 같은 배치를 만든다
        static int Hash(int a, int b) => (int)((uint)(a * 73856093 ^ b * 19349663) % 1000u);

        GameObject BuildWreck(Vector3 center, int hash)
        {
            var hull = new GameObject("Shipwreck").transform;
            hull.SetParent(SurfaceRoot, false);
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

        const int RimRings = 6;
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

        float GroundSize => (s.HalfWorld + s.Config.cellSize * 2 * (RimRings + 2)) * 2;

        // 바닥 전체에 한 장의 흙 무늬를 공유한다. 클릭과 강조 표시만 구역 단위다.
        void BuildGround()
        {
            const int res = 1024;
            soilTexture = new Texture2D(res, res, TextureFormat.RGBA32, true)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[res * res];
            float half = s.HalfWorld, size = GroundSize;
            uint seed = s.State.mapSeed;
            var clay = new Color(0.48f, 0.225f, 0.16f);
            var dust = new Color(0.81f, 0.47f, 0.30f);
            for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float wx = ((x + 0.5f) / res - 0.5f) * size, wz = ((y + 0.5f) / res - 0.5f) * size;
                float rock = TerrainGen.Soil(seed, wx * 0.064f, wz * 0.064f);
                float sand = TerrainGen.Soil(seed ^ 713u, wx * 0.13f + rock, wz * 0.31f + rock);
                float v = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.85f, rock * 0.7f + sand * 0.3f));
                float grain = 0.96f + Hash(x, y) * 0.00008f;
                float edge = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz)) + (sand - 0.5f) * 6;
                float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(half + 10, size / 2 - 3, edge));
                var color = Color.Lerp(clay, dust, v);
                // 경사로는 양 끝까지 부드럽게 이어지는 밝은 모래 길로 읽히게 한다.
                if (PointToCell(V(wx, wz), out int gx, out int gy))
                {
                    int down = s.RampDirs[gy / 2 * s.BlocksPerSide + gx / 2];
                    if (down >= 0)
                    {
                        var local = (V(wx, wz) - BlockCenter(gx / 2, gy / 2)) / s.Config.cellSize;
                        float across = Mathf.Abs(Vector3.Dot(local, Normal((down + 1) % 4)));
                        float along = Mathf.Abs(Vector3.Dot(local, Normal(down)));
                        float path = (1 - Mathf.SmoothStep(0, 1, across + (sand - 0.5f) * 0.25f)) *
                            Mathf.Clamp01((1 - along) * 4);
                        color = Color.Lerp(color, new Color(0.91f, 0.56f, 0.32f), path * 0.66f);
                    }
                }
                px[y * res + x] = Color.Lerp(color * grain, HazeColor, fade);
            }
            soilTexture.SetPixels32(px);
            soilTexture.Apply(true, true);
            soilMaterial = new Material(PlainMaterial()) { hideFlags = HideFlags.DontSave };
            soilMaterial.SetTexture("_BaseMap", soilTexture);
            soilMaterial.SetFloat("_Smoothness", 0f);
            soilMaterial.SetColor("_BaseColor", Color.white);
            // 맵 아래를 비워 패인 지형 안쪽으로 배경이 비치지 않게 한다.
            float extent = size * 1.5f;
            void Outside(float x, float z, float width, float depth)
            {
                var ground = Prim(PrimitiveType.Quad, SurfaceRoot, V(x, z), new Vector3(width, depth, 1), Color.white);
                ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Kill(ground.GetComponent<Collider>());
                var renderer = ground.GetComponent<Renderer>();
                renderer.sharedMaterial = soilMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var props = new MaterialPropertyBlock();
                props.SetVector("_BaseMap_ST", new Vector4(width / size, depth / size,
                    0.5f + (x - width / 2) / size, 0.5f + (z - depth / 2) / size));
                renderer.SetPropertyBlock(props);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float offset = sign * (extent + half) / 2;
                Outside(0, offset, extent * 2, extent - half);
                Outside(offset, 0, extent - half, half * 2);
            }
        }

        Vector3 BlockCenter(int bx, int by)
        {
            float block = s.Config.cellSize * 2f;
            return new Vector3(-s.HalfWorld + (bx + 0.5f) * block, 0f, -s.HalfWorld + (by + 0.5f) * block);
        }

        // 각 구역의 윗면과 경사면을 한 메시로 묶고 월드 좌표로 UV를 연결한다.
        Mesh BuildRegionMesh(int region, int per)
        {
            var reg = s.State.regions[region];
            var center = RegionCenter(region);
            float half = s.Config.cellSize;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Vertex(Vector3 p)
            {
                vertices.Add(p - center);
                uv.Add(new Vector2(0.5f + p.x / GroundSize, 0.5f + p.z / GroundSize));
            }
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                Vertex(a); Vertex(b); Vertex(c); Vertex(d);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                Vertex(a); Vertex(b); Vertex(c);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }
            var corners = new Vector3[4];
            for (int y = 0; y < per; y++)
            for (int x = 0; x < per; x++)
            {
                int bx = reg.x * per + x, by = reg.y * per + y;
                int index = by * s.BlocksPerSide + bx;
                var pos = BlockCenter(bx, by);
                int h = Hash(bx, by * 31 + 3 + (int)s.State.mapSeed);
                if (s.Terrain[index] == 0)
                {
                    if (CanPlaceImpact(bx, by, per, h))
                    {
                        AddImpact(bx, by, region, pos, h, vertices.Count, Vertex, triangles);
                        continue;
                    }
                    FootRocks(bx, by, pos);
                }
                else
                {
                    HillTop(bx, by, Triangle);
                    if (!s.Reachable(index)) PlateauRocks(pos + Vector3.up * half, 2, h);
                }
                for (int k = 0; k < 4; k++)
                    corners[k] = pos + V(k == 0 || k == 3 ? -half : half, k < 2 ? half : -half);
                Face(corners[0], corners[1], corners[2], corners[3]);
            }
            var mesh = new Mesh { name = "Terrain", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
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
            for (int gy = 0; gy < s.GridSide; gy += GameSession.MinerSize)
            for (int gx = 0; gx < s.GridSide; gx += GameSession.MinerSize)
            {
                var d = s.DepositAt(gx, gy);
                if (d == Deposit.None) continue;
                var holder = new GameObject(d.ToString());
                holder.transform.SetParent(SurfaceRoot, false);
                var c = AreaCenter(gx, gy, GameSession.MinerSize, GameSession.MinerSize);
                int h = Hash(gx * 5 + 2, gy * 11 + 7);
                bool crystal = d == Deposit.Crystal;
                var set = crystal && art.rockSpires.Length > 0 ? art.rockSpires : art.rocksSmall;
                for (int k = 0; k < (crystal ? 3 : 4); k++)
                {
                    float a = (h + k * 97) % 360 * Mathf.Deg2Rad, r = k == 0 ? 0f : 1.05f;
                    var pos = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float size = crystal ? (k == 0 ? 1.9f : 1.2f) : (k == 0 ? 1.7f : 1.05f);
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
            s.GroundHeight(p.x, p.z);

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
        void ShowFootprint(int x, int y, int w, int h, Color color)
        {
            selectMarker.transform.position = AreaCenter(x, y, w, h) + Vector3.up * 0.07f;
            selectMarker.transform.localScale = new Vector3((w - 0.06f) * s.Config.cellSize, 0.04f, (h - 0.06f) * s.Config.cellSize);
            SetColor(selectMarker, color);
        }

        // IMGUI의 Repaint는 카메라 렌더 뒤라 다음 Sync에서 적용한다.
        (int x, int y, int w, int h, bool free)? previewArea;
        public void PreviewArea(int x, int y, int w, int h, bool free) => previewArea = (x, y, w, h, free);

        public void Sync(Selection sel, Vector2Int? hover)
        {
            var st = s.State;
            UpdateWorker();
            foreach (var (gx, gy, go) in cellRocks) go.SetActive(!Occupied(gx, gy));
            foreach (var (gx, gy, go) in depositObjs) go.SetActive(s.MinerAt(gx, gy) == null);
            foreach (var impact in impacts)
            {
                int x = impact.bx * 2, y = impact.by * 2;
                bool built = Occupied(x, y) || Occupied(x + 1, y) || Occupied(x, y + 1) || Occupied(x + 1, y + 1);
                if (built == impact.flattened) continue;
                impact.flattened = built;
                foreach (var stone in impact.fragments) stone.SetActive(!built);
                var mesh = groundMeshes[impact.region];
                var vertices = mesh.vertices;
                for (int k = 0; k < impact.heights.Length; k++)
                    vertices[impact.start + k].y = built ? 0 : impact.heights[k];
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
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
                    var tint = look == 1 ? new Color(0.82f, 0.78f, 0.78f) :
                        look == 2 ? new Color(0.62f, 0.56f, 0.56f) :
                        look == 3 ? new Color(0.7f, 1f, 0.7f) : Color.white;
                    SetColor(regionPlates[i], tint);
                }
                regionGrids[i].SetActive(r.claimed && sel.kind == SelKind.Cell);
                foreach (var d in regionDecor[i]) d.SetActive(!r.claimed);
            }

            bool threat = st.phase == Phase.Alarm || st.phase == Phase.Combat;
            for (int d = 0; d < Dirs.Count; d++)
                entryMarkers[d].SetActive(st.phase == Phase.Final || (threat && System.Array.IndexOf(st.waveDirs, d) >= 0));

            hoverMarker.enabled = hover.HasValue;
            if (hover.HasValue)
            {
                var h = hover.Value;
                hoverMarker.transform.position = Cell(h.x, h.y) + Vector3.up * 0.06f;
                bool ok = s.CanBuildAt(h.x, h.y) || s.CanPlaceMinerAt(h.x, h.y) || Occupied(h.x, h.y);
                SetColor(hoverMarker, ok ? HoverOk : HoverBad);
            }
            selectMarker.enabled = sel.kind == SelKind.Cell;
            rangeRing.enabled = false;
            if (sel.kind == SelKind.Cell)
            {
                var b = s.BuildingAt(sel.a, sel.b);
                var miner = s.MinerAt(sel.a, sel.b);
                if (b != null)
                {
                    var size = GameSession.SizeOf(b.type);
                    ShowFootprint(b.gx, b.gy, size.w, size.h, Selected);
                }
                else if (miner != null) ShowFootprint(miner.gx, miner.gy, GameSession.MinerSize, GameSession.MinerSize, Selected);
                else if (s.DepositAt(sel.a, sel.b) != Deposit.None)
                    ShowFootprint(sel.a, sel.b, GameSession.MinerSize, GameSession.MinerSize, Selected);
                else ShowFootprint(sel.a, sel.b, 1, 1, Selected);
                if (b != null ? b.type == BuildingType.Gun : s.CanBuildAt(sel.a, sel.b)) ShowRing(Cell(sel.a, sel.b), s.Config.gunRange);
            }
            else if (sel.kind == SelKind.Hq) ShowRing(Hq, s.Config.hqCannonRange);
            if (previewArea.HasValue && sel.kind == SelKind.Cell &&
                previewArea.Value.x == sel.a && previewArea.Value.y == sel.b && !Occupied(sel.a, sel.b))
            {
                var p = previewArea.Value;
                ShowFootprint(p.x, p.y, p.w, p.h, p.free ? HoverOk : HoverBad);
                if (p.w > 1) rangeRing.enabled = false;
            }
            previewArea = null;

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
                float y = TopAt(V(e.x, e.z)) + 0.5f;
                go.transform.position = new Vector3(e.x, y, e.z);
                float k = Mathf.Lerp(0.45f, 1f, e.hp / e.maxHp);
                go.transform.localScale = new Vector3(0.7f, 0.5f * k + 0.15f, 0.7f);
            });
        }

        GameObject CreateBuilding(Building b)
        {
            var holder = new GameObject(BuildingName(b));
            holder.transform.SetParent(SurfaceRoot, false);
            var size = GameSession.SizeOf(b.type);
            var basePos = AreaCenter(b.gx, b.gy, size.w, size.h) + Vector3.up * 0.05f;
            holder.transform.position = basePos;
            float cell = s.Config.cellSize * size.h;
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
                    var body = Prim(PrimitiveType.Cube, holder.transform, basePos + Vector3.up * 0.8f, new Vector3(size.w * s.Config.cellSize * 0.8f, 1.6f, cell * 0.8f), GenColor);
                    Kill(body.GetComponent<Collider>());
                }
                else if (b.type == BuildingType.RepairBay)
                {
                    var bounds = WorldBounds(main);
                    main.transform.localScale = Vector3.Scale(main.transform.localScale,
                        new Vector3(size.w * s.Config.cellSize * 0.91f / bounds.size.x, 1f, 1f));
                    bounds = WorldBounds(main);
                    main.transform.position += V(basePos.x - bounds.center.x, basePos.z - bounds.center.z);
                    Model(art.repairRoof, holder.transform, new Vector3(basePos.x, bounds.max.y - 0.05f, basePos.z), cell * 0.94f);
                }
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
            var basePos = AreaCenter(m.gx, m.gy, GameSession.MinerSize, GameSession.MinerSize) + Vector3.up * 0.05f;
            holder.position = basePos;
            if (Model(art.drill, holder, basePos, s.Config.cellSize * GameSession.MinerSize * 0.9f) == null)
            {
                var go = Prim(PrimitiveType.Cylinder, holder, basePos + Vector3.up * 0.7f, new Vector3(3.6f, 0.7f, 3.6f), m.crystal ? CrystalColor : MinerColor);
                Kill(go.GetComponent<Collider>());
            }
            if (!m.crystal)
            {
                // 채굴기 옆에서 본부 옆까지 트럭 길을 낸다
                var side = V(1, -1) * (s.Config.cellSize * GameSession.MinerSize / 2);
                var from = basePos + side;
                var to = Hq + V(Mathf.Sign(basePos.x - Hq.x), Mathf.Sign(basePos.z - Hq.z)) * (s.Config.cellSize * (GameSession.HqSize / 2f + 0.4f));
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


        static Material plainMat;

        // 흙 표면과 바퀴 자국의 기본 재질
        static Material PlainMaterial()
        {
            if (plainMat != null) return plainMat;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plainMat = tmp.GetComponent<Renderer>().sharedMaterial;
            Kill(tmp);
            return plainMat;
        }

        bool CanPlaceImpact(int bx, int by, int per, int h)
        {
            int lx = bx % per, ly = by % per;
            if (h % 9 != 4 || (lx >= 1 && lx <= per - 2 && ly >= 1 && ly <= per - 2)) return false;
            foreach (var mark in impacts)
                if (Mathf.Abs(mark.bx - bx) <= 1 && Mathf.Abs(mark.by - by) <= 1) return false;
            for (int k = 0; k < 4; k++)
                if (s.DepositAt(bx * 2 + k % 2, by * 2 + k / 2) != Deposit.None) return false;
            return true;
        }

        // 블록 안쪽은 불규칙한 그릇 모양으로 파고 바깥 두 고리는 같은 흙 표면에 수평으로 잇는다.
        void AddImpact(int bx, int by, int region, Vector3 center, int h, int start,
            System.Action<Vector3> vertex, List<int> triangles)
        {
            const int segments = 32, rings = 8;
            float half = s.Config.cellSize;
            float radius = half * (0.42f + 0.22f * (h % 17) / 16f);
            float phase = h * 0.37f;
            var mark = new Impact { bx = bx, by = by, region = region, start = start,
                heights = new float[1 + segments * rings] };
            impacts.Add(mark);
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
                    var stone = Rock(art.rocksSmall, center + dir * distance + Vector3.up * lift, width, h + k * 37);
                    if (stone != null) mark.fragments.Add(stone);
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

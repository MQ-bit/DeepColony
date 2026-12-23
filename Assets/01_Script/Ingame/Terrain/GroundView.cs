using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 구역마다 하나씩 둔 땅 메시와 격자선. 클릭과 강조 표시도 구역 단위다
    public class GroundView
    {
        static readonly Color GridLine = new Color(0.66f, 0.34f, 0.2f);

        readonly GameSession s;
        readonly ViewStage stage;
        readonly SoilView soil;
        readonly CliffView cliffs;
        readonly CraterField craters;
        readonly GroundDecor decor;

        const float RegionGap = 0.3f;

        readonly Renderer[] regionPlates;
        readonly Mesh[] groundMeshes;
        readonly int[] regionLook;
        readonly GameObject[] regionGrids;

        public GroundView(ViewStage stage, SoilView soil, CliffView cliffs, CraterField craters, GroundDecor decor)
        {
            this.stage = stage;
            s = stage.Session;
            this.soil = soil;
            this.cliffs = cliffs;
            this.craters = craters;
            this.decor = decor;
            int n = s.State.regions.Count;
            regionPlates = new Renderer[n];
            groundMeshes = new Mesh[n];
            regionLook = new int[n];
            regionGrids = new GameObject[n];
            Build();
        }

        void Build()
        {
            var cfg = s.Config;
            float regionSize = cfg.cellsPerRegion * cfg.cellSize;
            int per = cfg.cellsPerRegion / 2;
            for (int i = 0; i < s.State.regions.Count; i++)
            {
                var c = stage.RegionCenter(i);
                var surface = new GameObject("Ground");
                surface.transform.SetParent(stage.Surface, false);
                surface.transform.position = c;
                var collider = surface.AddComponent<BoxCollider>();
                collider.size = new Vector3(regionSize, 0.1f, regionSize);
                collider.center = Vector3.down * 0.05f;
                AddClick(surface, ClickKind.Ground);
                groundMeshes[i] = BuildRegionMesh(i, per);
                surface.AddComponent<MeshFilter>().sharedMesh = groundMeshes[i];
                var renderer = surface.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = soil.Material;
                regionPlates[i] = renderer;
                regionLook[i] = -1;

                var grid = new GameObject("Grid").transform;
                grid.SetParent(stage.Surface, false);
                for (int k = 1; k < cfg.cellsPerRegion; k++)
                {
                    float off = (k - cfg.cellsPerRegion / 2f) * cfg.cellSize;
                    Line(grid, c + new Vector3(off, 0.01f, 0f), new Vector3(0.06f, 0.02f, regionSize - RegionGap));
                    Line(grid, c + new Vector3(0f, 0.01f, off), new Vector3(regionSize - RegionGap, 0.02f, 0.06f));
                }
                regionGrids[i] = grid.gameObject;
            }
        }

        // 각 구역의 윗면과 경사면을 한 메시로 묶고 월드 좌표로 UV를 연결한다.
        Mesh BuildRegionMesh(int region, int per)
        {
            var reg = s.State.regions[region];
            var center = stage.RegionCenter(region);
            float half = s.Config.cellSize;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Vertex(Vector3 p)
            {
                vertices.Add(p - center);
                uv.Add(new Vector2(0.5f + p.x / soil.GroundSize, 0.5f + p.z / soil.GroundSize));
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
                    int index = by * s.Map.BlocksPerSide + bx;
                    var pos = stage.BlockCenter(bx, by);
                    int h = Hash(bx, by * 31 + 3 + (int)s.State.mapSeed);
                    if (s.Map.Terrain[index] == 0)
                    {
                        if (craters.CanPlace(bx, by, per, h))
                        {
                            craters.Add(bx, by, region, pos, h, vertices.Count, Vertex, triangles);
                            continue;
                        }
                        decor.FootRocks(bx, by, pos);
                    }
                    else
                    {
                        cliffs.HillTop(bx, by, Triangle);
                        if (!s.Map.Reachable(index)) decor.PlateauRocks(pos + Vector3.up * half, 2, h);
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

        public void SyncCraters() => craters.Sync(groundMeshes);

        public void Sync(Selection sel, Vector2Int? hover)
        {
            var st = s.State;
            for (int i = 0; i < st.regions.Count; i++)
            {
                var r = st.regions[i];
                bool picked = sel.kind == SelKind.Region && sel.a == i;
                bool hovered = hover.HasValue && s.Map.RegionOfCell(hover.Value.x, hover.Value.y) == i;
                // 칸 경계가 늘 직선으로 보이지 않게, 개척 상태 색은 마우스를 올린 칸에만 입힌다
                int look = picked ? 3 : r.claimed || !hovered ? 0 : s.Map.IsClaimable(i) ? 1 : 2;
                if (look != regionLook[i])
                {
                    regionLook[i] = look;
                    var tint = look == 1 ? new Color(0.82f, 0.78f, 0.78f) :
                        look == 2 ? new Color(0.62f, 0.56f, 0.56f) :
                        look == 3 ? new Color(0.7f, 1f, 0.7f) : Color.white;
                    SetColor(regionPlates[i], tint);
                }
                regionGrids[i].SetActive(r.claimed && sel.kind == SelKind.Cell);
            }
        }

        void Line(Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = Prim(PrimitiveType.Cube, parent, pos, scale, GridLine);
            Kill(go.GetComponent<Collider>());
        }

        public void Destroy()
        {
            foreach (var mesh in groundMeshes) Kill(mesh);
        }
    }
}

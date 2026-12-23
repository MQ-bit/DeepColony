using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 화면 오브젝트를 놓는 자리. 격자 좌표를 월드 좌표로 바꾸고, 모두가 매달리는 부모를 든다
    public class ViewStage
    {
        // 숲 팩 돌은 회색이라 화성 흙빛으로 물들인다
        static readonly Color RockTint = new Color(1.35f, 0.82f, 0.6f);

        public readonly GameSession Session;
        public readonly ArtSet Art;
        public readonly Transform Root;
        public readonly Transform Surface;
        GameSession s => Session;
        ArtSet art => Art;

        /// <summary>총력전으로 달아오른 정도. 켜져 있으면 1이고 마지막 1초 동안 0으로 식는다.</summary>
        public float Heat { get; private set; }
        /// <summary>총력전을 막 켠 프레임인지.</summary>
        public bool Ignited { get; private set; }

        public ViewStage(GameSession session, Transform parent, ArtSet artSet)
        {
            Session = session;
            Art = artSet ?? new ArtSet();
            Root = new GameObject("World").transform;
            Root.SetParent(parent, false);
            Surface = new GameObject("Surface").transform;
            Surface.SetParent(Root, false);
        }

        public void SyncHeat()
        {
            bool cold = Heat <= 0f;
            // 게임이 끝나면 시계가 멈춰 allOut이 남는다
            Heat = Application.isPlaying && !s.Over ? Mathf.Clamp01(s.State.allOut) : 0f;
            Ignited = cold && Heat > 0f;
        }

        public Vector3 Cell(int gx, int gy)
        {
            var c = s.Map.CellCenter(gx, gy);
            return V(c.x, c.z);
        }

        public Vector3 RegionCenter(int region)
        {
            var c = s.Map.RegionCenter(region);
            return V(c.x, c.z);
        }

        public Vector3 AreaCenter(int x, int y, int width, int height) =>
            Cell(x, y) + V(width - 1, height - 1) * (s.Config.cellSize * 0.5f);

        public Vector3 CenterOf(Building b)
        {
            var (x, z) = s.Map.BuildingCenter(b);
            return V(x, z);
        }

        public Vector3 Hq => RegionCenter(s.State.startRegion);

        public Vector3 SpawnCenter(int dir)
        {
            var p = s.Map.SpawnPoint(dir, 0f);
            return V(p.x, p.z);
        }

        public bool PointToCell(Vector3 p, out int gx, out int gy)
        {
            gx = Mathf.FloorToInt((p.x + s.Map.HalfWorld) / s.Config.cellSize);
            gy = Mathf.FloorToInt((p.z + s.Map.HalfWorld) / s.Config.cellSize);
            return s.Map.InGrid(gx, gy);
        }

        public Vector3 BlockCenter(int bx, int by)
        {
            float block = s.Config.cellSize * 2f;
            return new Vector3(-s.Map.HalfWorld + (bx + 0.5f) * block, 0f, -s.Map.HalfWorld + (by + 0.5f) * block);
        }

        /// <summary>그 지점 지형 윗면 높이.</summary>
        public float TopAt(Vector3 p) =>
            s.Map.GroundHeight(p.x, p.z);

        public bool Occupied(int gx, int gy) => s.Map.BuildingAt(gx, gy) != null || s.Map.MinerAt(gx, gy) != null;

        public GameObject Rock(GameObject[] set, Vector3 pos, float footprint, int h)
        {
            if (set == null || set.Length == 0) return null;
            var go = Model(set[h % set.Length], Surface, pos, footprint, h % 360);
            if (go == null) return null;
            if (art.rockMaterial != null)
            {
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = art.rockMaterial;
                Recolor(go, Color.white * (0.9f + h % 5 * 0.05f));
            }
            else Recolor(go, RockTint);
            return go;
        }
    }
}

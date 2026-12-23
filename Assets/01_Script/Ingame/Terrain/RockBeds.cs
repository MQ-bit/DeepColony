using System.Collections.Generic;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 그리는 시간은 렌더러 개수를 따라가는데 장식 돌이 2천 개 가까이 깔린다. 구역과 재질이 같은 돌은 메시 하나로 합쳐 그린다
    public class RockBeds
    {
        sealed class Bed
        {
            public readonly List<MeshFilter> stones = new List<MeshFilter>();
            public MeshFilter view;
            public Mesh mesh;
            public int shown;
        }

        readonly ViewStage stage;
        readonly Dictionary<(int, int, Material), Bed> beds = new Dictionary<(int, int, Material), Bed>();

        public RockBeds(ViewStage stage)
        {
            this.stage = stage;
        }

        /// <summary>움직이지 않는 돌을 묶음에 넣는다. 켜고 끄는 것은 그대로 하고 Sync를 부르면 된다.</summary>
        public void Add(GameObject rock)
        {
            if (rock == null) return;
            var cfg = stage.Session.Config;
            float size = cfg.cellsPerRegion * cfg.cellSize;
            foreach (var r in rock.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                if (!filter.sharedMesh.isReadable) continue;
                var at = r.transform.position;
                var key = (Mathf.FloorToInt(at.x / size), Mathf.FloorToInt(at.z / size), r.sharedMaterial);
                if (!beds.TryGetValue(key, out var bed))
                {
                    var go = new GameObject("Rocks");
                    go.transform.SetParent(stage.Surface, false);
                    go.AddComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial;
                    beds[key] = bed = new Bed { view = go.AddComponent<MeshFilter>() };
                }
                bed.stones.Add(filter);
                r.enabled = false;
            }
        }

        // 건물에 깔려 숨은 돌이 달라진 묶음만 다시 만든다
        public void Sync()
        {
            foreach (var bed in beds.Values)
            {
                int shown = 17;
                foreach (var stone in bed.stones) shown = shown * 31 + (stone.gameObject.activeInHierarchy ? 1 : 0);
                if (shown == bed.shown) continue;
                bed.shown = shown;
                var parts = new List<CombineInstance>();
                foreach (var stone in bed.stones)
                    if (stone.gameObject.activeInHierarchy)
                        parts.Add(new CombineInstance { mesh = stone.sharedMesh, transform = bed.view.transform.worldToLocalMatrix * stone.transform.localToWorldMatrix });
                if (bed.mesh != null) Kill(bed.mesh);
                bed.view.sharedMesh = bed.mesh = new Mesh { name = "Rocks", hideFlags = HideFlags.DontSave };
                bed.mesh.CombineMeshes(parts.ToArray());
                bed.mesh.UploadMeshData(true);
            }
        }

        public void Destroy()
        {
            foreach (var bed in beds.Values) if (bed.mesh != null) Kill(bed.mesh);
        }
    }
}

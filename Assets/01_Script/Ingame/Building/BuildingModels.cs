using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 건물 모델 조립
    public class BuildingModels
    {
        static readonly Color GenColor = new Color(1f, 0.8f, 0.2f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;

        public const float MastHeight = 4.2f;

        public BuildingModels(ViewStage stage)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
        }

        /// <summary>head는 포탑이면 돌아가는 머리, 아니면 null이다.</summary>
        public GameObject Create(Building b, out Transform head)
        {
            head = null;
            var holder = new GameObject($"{b.type}{b.level}");
            var look = holder.AddComponent<StructureLook>();
            look.level = b.level;
            holder.transform.SetParent(stage.Surface, false);
            var size = ColonyMap.SizeOf(b.type);
            var basePos = stage.AreaCenter(b.gx, b.gy, size.w, size.h) + Vector3.up * 0.05f;
            holder.transform.position = basePos;
            float cell = s.Config.cellSize * size.h;
            if (b.type != BuildingType.Gun)
            {
                GameObject main;
                switch (b.type)
                {
                    case BuildingType.Solar: main = Model(b.level > 1 ? art.generatorUp : art.generator, holder.transform, basePos, cell * 0.95f, 225f); break;
                    case BuildingType.Battery: main = Model(art.battery, holder.transform, basePos, cell * 0.85f); break;
                    case BuildingType.Relay: main = Mast(holder.transform, basePos); break;
                    case BuildingType.Cooler: main = Model(art.cooler, holder.transform, basePos, cell * 0.9f); break;
                    case BuildingType.Radar: main = Model(art.radar, holder.transform, basePos, cell * 0.7f); break;
                    case BuildingType.RepairBay: main = Model(art.repairBay, holder.transform, basePos, cell * 0.95f); break;
                    case BuildingType.Depot:
                        main = Model(art.depot, holder.transform, basePos, cell * 0.95f);
                        Crystals(holder.transform, main != null ? new Vector3(basePos.x, WorldBounds(main).max.y - 0.1f, basePos.z) : basePos, b.level);
                        break;
                    case BuildingType.Hq:
                        main = Model(art.hq, holder.transform, basePos, cell);
                        if (main != null) Model(art.hqRoof, holder.transform, new Vector3(basePos.x, WorldBounds(main).max.y - 0.05f, basePos.z), cell * 0.85f, 225f);
                        break;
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
                    Model(art.lander, holder.transform, basePos + Vector3.up * 0.2f, cell * 0.6f);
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
                head = new GameObject("Head").transform;
                head.SetParent(holder.transform, false);
                head.position = new Vector3(basePos.x, top, basePos.z);
                var dome = Prim(PrimitiveType.Cube, head, head.position + Vector3.up * 0.25f, new Vector3(0.9f, 0.5f, 0.9f), GunColor);
                Kill(dome.GetComponent<Collider>());
                var barrel = Prim(PrimitiveType.Cube, head, head.position + new Vector3(0f, 0.3f, 0.6f), new Vector3(0.3f, 0.3f, 1.2f), GunColor);
                Kill(barrel.GetComponent<Collider>());
            }
            look.skin = holder.GetComponentInChildren<Renderer>();
            return holder;
        }

        // 정제소 지붕의 결정. 강화하면 늘어난다
        static void Crystals(Transform parent, Vector3 top, int level)
        {
            for (int i = 0; i < 1 + level; i++)
            {
                float turn = i * Mathf.PI * 2f / (1 + level), tall = i == 0 ? 2.4f : 1.7f;
                var at = top + new Vector3(Mathf.Cos(turn) * 0.6f, tall * 0.35f, Mathf.Sin(turn) * 0.6f);
                var shard = Prim(PrimitiveType.Cube, parent, at, new Vector3(0.6f, tall, 0.6f), CrystalColor);
                shard.transform.rotation = Quaternion.Euler(Mathf.Sin(turn) * 16f, 45f + i * 25f, -Mathf.Cos(turn) * 16f);
                Kill(shard.GetComponent<Collider>());
            }
        }

        // 1x1칸에 서는 가는 철탑. 원래 모델은 넓어서 가로만 줄인다
        GameObject Mast(Transform parent, Vector3 basePos)
        {
            var mast = Model(art.relay, parent, basePos, s.Config.cellSize * 0.9f);
            if (mast == null) return null;
            var tall = WorldBounds(mast).size;
            mast.transform.localScale = Vector3.Scale(mast.transform.localScale, new Vector3(0.45f, MastHeight / tall.y, 0.45f));
            var b = WorldBounds(mast);
            mast.transform.position += basePos - new Vector3(b.center.x, b.min.y, b.center.z);
            return mast;
        }
    }
}

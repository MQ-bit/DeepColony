using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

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
            if (b.type != BuildingType.Gun && b.type != BuildingType.Mortar && b.type != BuildingType.Laser)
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
                // KayKit 팩에 포탑이 없어 기본 도형으로 짠다. 기관포만 팩의 받침대를 쓴다
                var stand = b.type == BuildingType.Gun ? Model(b.level > 1 && art.gunBaseUp != null ? art.gunBaseUp : art.gunBase, holder.transform, basePos, cell * 0.8f) : null;
                head = new GameObject("Head").transform;
                head.SetParent(holder.transform, false);
                head.position = new Vector3(basePos.x, stand != null ? WorldBounds(stand).max.y : basePos.y, basePos.z);
                if (b.type == BuildingType.Mortar) MissilePod(head);
                else if (b.type == BuildingType.Laser) LaserBarrel(head, b.level > 1);
                else GunBarrels(head);
                foreach (var r in head.GetComponentsInChildren<MeshRenderer>()) Paint(r, ColorOf(r.name, true, b.level));
            }
            look.skin = holder.GetComponentInChildren<Renderer>();
            return holder;
        }

        /// <summary>포탑 머리의 부품 이름. BuildingView가 이름을 보고 칠하고, 이름이 없는 부품은 흰 장갑이다.</summary>
        public const string Dark = "Dark", Glow = "Glow", Warhead = "Warhead", Coil = "Coil";

        // 받침까지 머리에 붙여 함께 돌린다. 둥글어서 도는 티가 나지 않는다
        static void Pedestal(Transform head)
        {
            Part(PrimitiveType.Cylinder, head, Vector3.up * 0.2f, new Vector3(4.2f, 0.2f, 4.2f), Dark);
            Part(PrimitiveType.Cylinder, head, Vector3.up * 0.5f, new Vector3(3.7f, 0.3f, 3.7f));
            Part(PrimitiveType.Cylinder, head, Vector3.up * 0.86f, new Vector3(3.2f, 0.07f, 3.2f), Glow);
            Part(PrimitiveType.Cylinder, head, Vector3.up * 1.05f, new Vector3(2.8f, 0.15f, 2.8f), Dark);
        }

        public const float PodLength = 2.6f;
        /// <summary>발사관 위의 탄두 수. BuildingFx가 재장전된 만큼 켠다.</summary>
        public const int Warheads = 6;
        public static readonly Vector3 PodPivot = new Vector3(0f, 1.7f, -0.6f);

        // BuildingView가 반동을 주므로 발사관이 head의 첫 자식이어야 한다
        static void MissilePod(Transform head)
        {
            var pod = new GameObject("Pod").transform;
            pod.SetParent(head, false);
            pod.localPosition = PodPivot;
            pod.localRotation = Quaternion.Euler(90f - 50f, 0f, 0f);
            Part(PrimitiveType.Cube, pod, new Vector3(0f, 1.25f, 0f), new Vector3(2.7f, 2.4f, 1.8f));
            Part(PrimitiveType.Cube, pod, new Vector3(0f, 2.46f, 0f), new Vector3(2.4f, 0.1f, 1.5f), Dark);
            Part(PrimitiveType.Cube, pod, new Vector3(0f, 0f, 0f), new Vector3(2.1f, 0.4f, 1.3f), Dark);
            for (int i = 0; i < Warheads; i++)
                Part(PrimitiveType.Sphere, pod, new Vector3((i % 3 - 1) * 0.74f, 2.5f, i < 3 ? -0.36f : 0.36f), new Vector3(0.52f, 0.8f, 0.52f), Warhead);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Cube, pod, new Vector3(side * 1.43f, 1.2f, 0f), new Vector3(0.2f, 1.9f, 1.3f), Dark);
                Part(PrimitiveType.Cube, pod, new Vector3(side * 1.52f, 1.2f, 0f), new Vector3(0.1f, 1.5f, 0.3f), Glow);
                Part(PrimitiveType.Cube, head, new Vector3(side * 1.15f, 1.7f, -0.6f), new Vector3(0.45f, 1.4f, 1.4f));
            }
            Pedestal(head);
        }

        /// <summary>충전량을 보여 주는 고리와 포구. BuildingFx가 찬 만큼 켠다.</summary>
        public const int Coils = 4;
        public static readonly Vector3 LaserMuzzle = new Vector3(0f, 2f, 2.6f);

        static void LaserBarrel(Transform head, bool strong)
        {
            var along = Quaternion.Euler(90f, 0f, 0f);
            Part(PrimitiveType.Cube, head, new Vector3(0f, 1.95f, -0.5f), new Vector3(1.7f, 1.4f, 2f));
            Part(PrimitiveType.Cube, head, new Vector3(0f, 1.95f, -1.6f), new Vector3(1.2f, 0.9f, 0.4f), Dark);
            Part(PrimitiveType.Cylinder, head, new Vector3(0f, 2f, 1.3f), new Vector3(0.7f, 1.1f, 0.7f), Dark).transform.localRotation = along;
            // 광선을 가운데 두고 위아래로 갈라진 가속 레일
            foreach (float side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Cube, head, new Vector3(side * 0.95f, 1.95f, 0.4f), new Vector3(0.28f, 0.8f, 3.6f));
                Part(PrimitiveType.Cube, head, new Vector3(side * 1.1f, 1.95f, 0.4f), new Vector3(0.06f, 0.16f, 3f), Glow);
            }
            for (int i = 0; i < Coils; i++)
            {
                bool tip = i == Coils - 1;
                var coil = Part(tip ? PrimitiveType.Sphere : PrimitiveType.Cylinder, head, new Vector3(0f, 2f, 0.85f + i * 0.52f), tip ? Vector3.one * 0.85f : new Vector3(1.15f, 0.13f, 1.15f), Coil);
                coil.transform.localRotation = along;
            }
            if (strong)
            {
                // 포구를 감싼 렌즈 테와 테를 붙드는 네 발
                Part(PrimitiveType.Cylinder, head, new Vector3(0f, 2f, 2.15f), new Vector3(1.75f, 0.14f, 1.75f), Dark).transform.localRotation = along;
                Part(PrimitiveType.Cylinder, head, new Vector3(0f, 2f, 2.3f), new Vector3(1.4f, 0.05f, 1.4f), Glow).transform.localRotation = along;
                for (int i = 0; i < 4; i++)
                {
                    var claw = Quaternion.Euler(0f, 0f, 45f + 90f * i);
                    Part(PrimitiveType.Cube, head, new Vector3(0f, 2f, 2.45f) + claw * Vector3.up * 0.85f, new Vector3(0.3f, 0.3f, 1.1f)).transform.localRotation = claw;
                }
            }
            Pedestal(head);
        }

        /// <summary>두 포신이 가운데에서 떨어진 거리.</summary>
        public const float BarrelGap = 0.24f;

        // 반동을 받는 포신이 head의 두 번째 자식이어야 한다
        static void GunBarrels(Transform head)
        {
            Part(PrimitiveType.Cube, head, new Vector3(0f, 0.35f, -0.1f), new Vector3(1.1f, 0.6f, 1.1f));
            var barrels = new GameObject("Barrels").transform;
            barrels.SetParent(head, false);
            barrels.localPosition = new Vector3(0f, 0.3f, 0.6f);
            foreach (float side in new[] { -BarrelGap, BarrelGap })
                Part(PrimitiveType.Cube, barrels, new Vector3(side, 0f, 0f), new Vector3(0.22f, 0.24f, 1.4f), Dark);
            Part(PrimitiveType.Cube, head, new Vector3(0f, 0.68f, -0.1f), new Vector3(0.3f, 0.08f, 0.8f), Glow);
        }

        public static Color ColorOf(string part, bool lit, int level) => part == Dark ? DarkColor : !lit ? OffColor
            : part == Glow || part == Coil ? PowerColor * 1.6f : part == Warhead ? WarheadColor : level > 1 ? HullUpColor : HullColor;

        static readonly Color HullColor = new Color(0.85f, 0.87f, 0.9f), HullUpColor = new Color(0.36f, 0.55f, 0.95f);
        static readonly Color DarkColor = new Color(0.16f, 0.18f, 0.24f), WarheadColor = new Color(1f, 0.38f, 0.12f);

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 scale, string name = "Hull")
        {
            var part = Prim(type, parent, parent.TransformPoint(at), scale, Color.white);
            part.name = name;
            Kill(part.GetComponent<Collider>());
            return part;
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

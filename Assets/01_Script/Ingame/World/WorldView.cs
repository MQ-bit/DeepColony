using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시뮬레이션 상태를 그리는 클래스들을 만들고, 매 프레임 정해진 순서로 갱신한다. 상태는 읽기만 한다.
    // 클릭 판정은 기본 도형 콜라이더가 맡고, ArtSet 모델은 그 위에 얹는 표시용이다.
    public class WorldView
    {
        public readonly ViewStage Stage;
        public readonly MarkerView Markers;
        public readonly Bursts Bursts;
        public readonly MonsterView Monsters;
        public readonly MechView Mechs;
        public readonly WorkerView Workers;

        readonly Sky sky;
        readonly SoilView soil;
        readonly CliffView cliffs;
        readonly GroundView ground;
        readonly RockBeds rockBeds;
        readonly GroundDecor decor;
        readonly OreView ore;
        readonly FxPool fx;
        readonly HqView hq;
        readonly BuildingView buildings;
        readonly MinerView miners;
        readonly BuildingFx buildingFx;
        readonly PowerLineView powerLines;
        readonly ScaffoldView scaffold;
        int layoutSeen = -1;

        // 만드는 순서가 곧 의존 방향이다. 앞 클래스는 뒤 클래스를 모른다
        public WorldView(GameSession session, Transform parent, ArtSet artSet)
        {
            var stage = Stage = new ViewStage(session, parent, artSet);
            sky = new Sky(stage);
            soil = new SoilView(stage);
            cliffs = new CliffView(stage, soil);
            rockBeds = new RockBeds(stage);
            var craters = new CraterField(stage, rockBeds);
            decor = new GroundDecor(stage, rockBeds);
            ground = new GroundView(stage, soil, cliffs, craters, decor);
            // 언덕 절벽까지 모두 모인 뒤에야 메시 하나로 굳힐 수 있다
            cliffs.BuildRim();

            fx = new FxPool(stage);
            var air = new AirFx(stage);
            var bursts = Bursts = new Bursts(stage, fx, air);
            var wrecks = new Wrecks();
            ore = new OreView(stage, fx, air, bursts);
            var monsters = Monsters = new MonsterView(stage, fx, bursts, wrecks);

            hq = new HqView(stage, fx, bursts, monsters);
            scaffold = new ScaffoldView(stage, fx, air);
            var models = new BuildingModels(stage);
            buildings = new BuildingView(stage, fx, bursts, monsters, scaffold, models, new LaserView(stage, fx, air, monsters));
            miners = new MinerView(stage, fx, bursts, scaffold);
            buildingFx = new BuildingFx(stage, fx, air, hq, buildings, miners);
            powerLines = new PowerLineView(stage, air);
            var mechs = Mechs = new MechView(stage, fx, air, bursts, wrecks, monsters);

            var cargo = new WorkerCargo(stage, fx, bursts);
            var roster = new WorkerRoster(stage, cargo);
            var paths = new WorkerPaths(stage, roster);
            var motion = new WorkerMotion(stage, roster, paths, cargo, monsters);
            var transit = new WorkerTransit(stage, roster, paths, motion, cargo, mechs);
            Workers = new WorkerView(stage, roster, paths, motion, cargo, transit);
            if (parent.GetComponent<GameBootstrap>() != null) Workers.Open();

            Markers = new MarkerView(stage);
        }

        /// <summary>hover는 마우스 아래 격자 칸, aim은 긴급 사격을 조준하는 지점(없으면 null).</summary>
        public void Sync(Selection sel, Vector2Int? hover, Vector3? aim = null)
        {
            bool rearranged = layoutSeen != Stage.Session.Map.LayoutVersion;
            layoutSeen = Stage.Session.Map.LayoutVersion;
            Workers.Sync();
            ore.SyncRocks(Workers.DiggingRock);
            sky.Sync();
            // 광맥, 구덩이, 잔돌은 그 위에 시설이 서거나 없어질 때만 달라진다
            if (rearranged)
            {
                ore.SyncDeposits();
                ground.SyncCraters();
                decor.SyncRocks();
                rockBeds.Sync();
            }
            ground.Sync(sel, hover);
            decor.Sync();
            Markers.Sync(sel, hover, aim);
            powerLines.Sync();

            buildings.RemoveUpgraded();
            buildings.BurstLost();
            miners.BurstLost();
            hq.BurstIfLost();
            buildings.Sync(rearranged);
            hq.FireCannon();
            buildingFx.Sync();
            miners.Sync();
            scaffold.Clear(site => site is Building b ? buildings.Objects.ContainsKey(b) : miners.Objects.ContainsKey((Miner)site));
            ore.SyncSpoil();
            ore.ShineVeins();

            Monsters.Sync();
            Mechs.Sync();
            fx.Update();
            Bursts.Update();
        }

        // 모델은 위로 갈수록 좁아져서, 상자를 그대로 쓰면 옆의 빈 땅까지 잡힌다
        const float SiteWidth = 0.8f;
        readonly List<MeshRenderer> parts = new List<MeshRenderer>();

        /// <summary>광선이 처음 닿는 본부, 시설, 채굴기의 칸. before보다 멀거나 없으면 null.</summary>
        public Vector2Int? SiteAt(Ray ray, float before)
        {
            Vector2Int? found = null;
            // 바닥의 칸만 보면 높은 건물의 윗부분을 눌렀을 때 뒤쪽 땅이 잡힌다
            void Try(GameObject go, int gx, int gy)
            {
                go.GetComponentsInChildren(parts);
                foreach (var part in parts)
                {
                    if (!part.enabled) continue;
                    var t = part.transform;
                    var local = new Ray(t.InverseTransformPoint(ray.origin), t.InverseTransformVector(ray.direction));
                    var box = part.localBounds;
                    var up = t.InverseTransformDirection(Vector3.up);
                    var size = box.size;
                    for (int i = 0; i < 3; i++) if (Mathf.Abs(up[i]) < 0.5f) size[i] *= SiteWidth;
                    box.size = size;
                    if (!box.IntersectRay(local, out float d)) continue;
                    float dist = Vector3.Distance(ray.origin, t.TransformPoint(local.GetPoint(d)));
                    if (dist >= before) continue;
                    before = dist;
                    found = new Vector2Int(gx, gy);
                }
            }
            foreach (var kv in buildings.Objects) Try(kv.Value, kv.Key.gx, kv.Key.gy);
            foreach (var kv in miners.Objects) Try(kv.Value, kv.Key.gx, kv.Key.gy);
            if (hq.Model != null && Stage.PointToCell(Stage.Hq, out int hx, out int hy)) Try(hq.Model, hx, hy);
            return found;
        }

        // 편집 모드 미리보기가 씬에 저장되지 않게 한다
        public void MarkPreview()
        {
            Stage.Root.name = "World (미리보기, 저장 안 됨)";
            foreach (var t in Stage.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
        }

        public void Destroy()
        {
            sky.Restore();
            Markers.Destroy();
            ViewKit.Kill(Stage.Root.gameObject);
            cliffs.Destroy();
            soil.Destroy();
            ground.Destroy();
            rockBeds.Destroy();
        }
    }
}

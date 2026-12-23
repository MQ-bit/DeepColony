using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시작 화면 뒤에서 돌아가는 기지. 게임과 같은 규칙과 모델을 쓰고, 침공만 오지 않는다
    public class TitleBackdrop : MonoBehaviour
    {
        const int Start = 12, Ox = 32, Oy = 32;
        // 한낮과 밤 사이. 조명이 노을빛으로 섞이는 순간에 멈춰 둔다
        const float Dusk = 115.8f;
        /// <summary>본부 앞에 겹쳐 나온 로봇이 흩어질 때까지 화면을 가리고 빨리 돌리는 초.</summary>
        const float HiddenTime = 1.2f;

        static readonly (BuildingType type, int level, int lx, int ly)[] Layout =
        {
            (BuildingType.Gun, 2, 3, 2), (BuildingType.Gun, 2, 11, 2), (BuildingType.Mortar, 1, 7, 0),
            (BuildingType.Solar, 2, 0, 8), (BuildingType.Solar, 2, 0, 5), (BuildingType.Solar, 1, 3, 9),
            (BuildingType.RepairBay, 1, 2, 5), (BuildingType.Depot, 2, 11, 6), (BuildingType.Radar, 1, 11, 10),
            (BuildingType.Battery, 1, 6, 12), (BuildingType.LandingPad, 1, 9, 13),
        };
        static readonly (int lx, int ly)[] Miners = { (12, 4), (14, 8), (2, 12), (12, 12) };

        [SerializeField] ArtSet art = new ArtSet();
        [SerializeField] Vector3 focus = new Vector3(-11f, 3f, 0f);
        [SerializeField] float distance = 40f, pitch = 24f, sway = 7f, swayTime = 40f;

        GameSession session;
        WorldView view;
        SoundManager sound;
        Camera cam;
        float accumulator, shown;

        public bool Ready => shown >= HiddenTime;

        void Awake()
        {
            cam = Camera.main;
            sound = gameObject.AddComponent<SoundManager>();
            session = Settle();
            view = new WorldView(session, transform, art);
            view.Workers.Open();
        }

        static GameSession Settle()
        {
            var config = new GameConfig
            {
                startRegion = Start,
                crystalMinTier = 0,
                rocksPerRegion = 0,
                startCrew = 14,
                baseCrewCap = 14,
                crewPower = 0,
                workerSpeed = 1e6f,
                envAlarmTime = float.MaxValue,
                alarmThreshold = float.MaxValue,
                hq = { powerRange = 1000f, power = 100 },
            };
            config.miner.buildTime = config.crystalMiner.buildTime = 0.1f;
            foreach (var stats in config.buildings) stats.buildTime = 0.1f;
            foreach (var stats in config.mechs) stats.buildTime = 0.1f;
            var s = new GameSession(config);
            s.State.ore = 99999f;
            s.State.crystals = 99;
            foreach (var (type, _, lx, ly) in Layout) s.Construction.Build(Ox + lx, Oy + ly, type);
            foreach (var (lx, ly) in Miners) s.Construction.PlaceMiner(Ox + lx, Oy + ly);
            Advance(s, 5f);
            foreach (var (_, level, lx, ly) in Layout)
                if (level > 1 && s.Map.BuildingAt(Ox + lx, Oy + ly) is Building b) s.Construction.UpgradeBuilding(b);
            var bay = s.State.buildings.Find(b => b.type == BuildingType.RepairBay);
            if (bay != null)
                foreach (MechType type in System.Enum.GetValues(typeof(MechType))) s.Factory.QueueMech(bay, type);
            Advance(s, 5f);
            s.Config.workerSpeed = new GameConfig().workerSpeed;
            return s;
        }

        static void Advance(GameSession s, float seconds)
        {
            for (float t = 0f; t < seconds; t += s.Config.tick) s.Tick(s.Config.tick);
        }

        void Update()
        {
            shown += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Time.timeScale = Ready ? 1f : 8f;
            accumulator += Time.deltaTime;
            for (float tick = session.Config.tick; accumulator >= tick; accumulator -= tick) session.Tick(tick);
            session.Notices.Clear();
            session.State.time = Dusk;
            // 배경 기지의 채굴 등급이 올라 축하음이 나지 않게 한다
            session.State.totalOreMined = 0f;
            view.Sync(default, null);
            sound.Sync(session);

            float yaw = Mathf.Sin(Time.time * 2f * Mathf.PI / swayTime) * sway;
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.position = view.Stage.Hq + focus - cam.transform.forward * distance;
            Sky.ApplyHaze(cam, distance);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            view?.Destroy();
        }
    }
}

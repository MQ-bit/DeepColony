using System;

namespace DeepColony.Core
{
    /// <summary>메카 한 종류의 수치.</summary>
    [Serializable]
    public class MechStats
    {
        public float ore;
        public int crystal;
        /// <summary>태우는 작업 로봇 수.</summary>
        public int crew;
        public int power;
        public float buildTime;
        public float hp;
        public float dps;
        public float range;
        /// <summary>맞은 적 둘레로 피해가 퍼지는 반경. 0이면 한 마리만 맞는다.</summary>
        public float splash;
        /// <summary>이 거리 안의 적을 붙잡아 세운다. 0이면 붙잡지 않는다.</summary>
        public float block;
        /// <summary>모든 메카가 같아야 함께 걷는 동안 대형이 유지된다.</summary>
        public float speed;
        /// <summary>몸통 반지름. 시설과 다른 메카에서 이만큼 떨어져 선다. 칸 폭의 절반(1.25)보다 작아야 한다.</summary>
        public float radius;
    }

    // 기획서 첫 플레이테스트 수치. 나중에 Supabase 기획 버전 JSON으로 교체한다.
    [Serializable]
    public class GameConfig
    {
        public float tick = 0.1f;
        /// <summary>지상 지형 시드. 0이면 전부 평지.</summary>
        public uint mapSeed;

        public int hqMaxHp = 100;

        /// <summary>본부 연구 한 단계가 기본값에 더하는 비율.</summary>
        public float researchStep = 0.2f;
        public float researchCost = 80f;
        public float researchCostMul = 1.5f;
        /// <summary>이 단계까지는 광물만 든다. 그 뒤로 단계마다 결정이 researchCrystalStep개씩 늘어난다.</summary>
        public int researchFreeLevels = 3;
        public int researchCrystalStep = 5;

        public float startOre = 60f;
        // 본부가 제 몫을 쓰고 남아 둘레에 나눠 주는 전력
        public int startPower = 6;

        // 채굴기에 묶이지 않은 작업 로봇이 본부에서 가까운 지표 암석부터 캔다
        public int rocksPerRegion = 10;
        public float rockOre = 30f;
        public float rockRate = 0.6f;

        // 낮밤 한 주기는 dayLength + nightLength초이며 0초에 낮으로 시작한다
        public float dayLength = 120f;
        public float nightLength = 40f;
        public float nightWarn = 10f;

        public int veinsPerRegion = 3;
        /// <summary>이 등급 이상인 칸에만 결정맥이 생긴다.</summary>
        public int crystalMinTier = 2;
        public float minerCost = 30f;
        public int minerPower = 2;
        public float minerUpgradeCost = 60f;
        public int minerUpgradePower = 1;
        public float minerUpgradeOutputMul = 2f;
        public float minerUpgradeNoiseMul = 2f;
        /// <summary>강화하면 깊이 파서 같은 땅에서 이만큼 더 얻는다.</summary>
        public float minerUpgradeYieldMul = 1.5f;
        /// <summary>강화한 채굴기가 깊은 층에서 결정을 하나씩 찾는 간격(초).</summary>
        public float deepCrystalInterval = 30f;
        /// <summary>강화하지 않은 채굴기가 한 자리를 다 캐는 시간(초). 매장량은 이 시간 × 그 자리의 생산 속도다.</summary>
        public float groundTime = 120f;
        public float veinGroundTime = 300f;
        /// <summary>결정맥 한 자리에 묻힌 결정 수.</summary>
        public float crystalGround = 40f;
        /// <summary>자리마다 매장량이 이 비율까지 많거나 적다.</summary>
        public float groundSpread = 0.3f;
        public float veinBonus = 1.5f;
        public float oreBeltBonus = 1.8f;
        public float ridgeNoiseScale = 0.75f;
        public float salvageFraction = 0.25f;

        public float crystalMinerCost = 100f;
        public int crystalMinerPower = 3;
        public float crystalInterval = 5f;

        public float solarCost = 50f;
        public int solarDay = 4;
        public int solarNight = 1;
        public float solarUpgradeCost = 90f;

        public float batteryCost = 60f;
        public float batteryCapacity = 160f;
        public int batteryOutput = 3;

        // 전력이 닿는 반경. 건물이 원 안에 완전히 들어가야 켜진다
        public float hqPowerRange = 24f;
        public float sourcePowerRange = 14f;
        public float relayPowerRange = 16f;
        public float relayCost = 20f;

        public float coolerCost = 60f;
        public int coolerPower = 1;
        /// <summary>하나마다 남은 진동에서 이 비율을 줄인다. 아무리 많이 지어도 0이 되지 않는다.</summary>
        public float coolerNoiseCut = 0.15f;

        public float radarCost = 70f;
        public int radarPower = 1;
        /// <summary>레이더가 여러 개여도 한 번만 더한다. 쌓이면 경보 단계만 끝없이 늘릴 수 있다.</summary>
        public float radarAlarmBonus = 5f;
        /// <summary>켜진 레이더가 적을 찾아내는 거리. 그 밖의 아군은 sightRange까지만 본다.</summary>
        public float radarRange = 60f;
        public float sightRange = 18f;

        public float repairBayCost = 90f;
        public int repairBayPower = 2;

        public float depotCost = 100f;
        public int depotPower = 1;
        public float depotRange = 14f;
        /// <summary>가까운 채굴기가 캐는 속도에 곱한다. 매장량은 그대로다.</summary>
        public float depotSpeed = 1.3f;

        public float landingPadCost = 120f;
        public int landingPadPower = 1;
        public int landingPadCrew = 4;
        public int startCrew = 3;
        // 작업 로봇은 본부에서 뽑는다. 상한에는 메카에 탄 로봇도 들어간다
        public int baseCrewCap = 6;
        public float crewCost = 50f;
        public float crewTime = 12f;
        public int crewQueueMax = 5;
        // 유지비. freeCrew기까지는 본부가 충전해 주어 전력 없이도 움직인다
        public int freeCrew = 3;
        public int crewPower = 1;

        public float gunCost = 45f;
        public int gunPower = 2;
        public float gunDps = 6f;
        public float gunUpgradeCost = 75f;
        public int gunUpgradeCrystals = 2;
        public int gunUpgradePower = 1;
        public float gunUpgradeDps = 11f;

        // 메카. 인덱스 = MechType (Kestrel, Bastion, Cinder). 게임에서는 GameBootstrap이 MechSpec 에셋 값으로 바꾸고, 이 값은 테스트가 쓴다
        public MechStats[] mechs =
        {
            new MechStats { ore = 70f, crew = 1, power = 1, buildTime = 8f, hp = 40f, dps = 6f, range = 9f, speed = 4.5f, radius = 0.85f },
            new MechStats { ore = 100f, crew = 2, power = 2, buildTime = 12f, hp = 240f, dps = 6f, range = 4f, block = 3f, speed = 4.5f, radius = 1.2f },
            new MechStats { ore = 130f, crystal = 3, crew = 2, power = 2, buildTime = 12f, hp = 80f, dps = 14f, range = 7f, splash = 3.5f, speed = 4.5f, radius = 1f },
        };
        public int mechQueueMax = 3;
        public float mechRepairHps = 4f;
        public float mechRepairRange = 6f;

        public float hqCannonDps = 3f;
        public float hqCannonRange = 8.5f;
        public float gunRange = 12f;
        public float hqRadius = 5f;

        // 행성 지도: 큰 칸 regionsPerSide², 칸 하나는 cellsPerRegion² 격자
        public int regionsPerSide = 5;
        public int cellsPerRegion = 16;
        public float cellSize = 2.5f;
        public int startRegion = 12;

        public float repairCost = 35f;
        public float repairHp = 15f;
        public float repairCooldown = 15f;
        public float emergencyDamage = 12f;
        public float emergencyCooldown = 20f;
        public float emergencyRadius = 4f;

        public float buildTime = 4f;
        // 작업 로봇이 본부에서 현장까지 걷는 속도(칸 단위 맨해튼 거리 기준)
        public float workerSpeed = 4.2f;

        // 인덱스 = 칸 등급(시작 칸에서 떨어진 거리, 마지막 값에서 멈춤)
        public float[] tierRate = { 2f, 4f, 8f };
        public float[] tierNoise = { 1f, 1.5f, 2f };
        public float[] claimCost = { 0f, 160f, 400f };
        public int[] claimDefenses = { 0, 1, 3 };

        public float alarmThreshold = 100f;
        public float envAlarmTime = 120f;
        public float alarmDuration = 15f;
        public float maintenanceDuration = 15f;
        public int maxExtraScouts = 3;
        public float extraScoutMinActive = 5f;
        public float waveReward = 30f;

        // 몬스터. 인덱스 = MonsterType (Nibbler, Spitter, Stomper, Flapper). 체력은 침공 체력에 곱한다
        public float[] monsterHpMul = { 1f, 1.25f, 5f, 0.9f };
        public float[] monsterSpeed = { 2f, 1.6f, 1.2f, 2.4f };
        public float[] monsterDps = { 2f, 3f, 8f, 2.5f };
        public float[] monsterRange = { 1.2f, 7f, 2.8f, 4f };
        /// <summary>잡으면 남기는 결정.</summary>
        public int[] monsterCrystals = { 0, 1, 2, 1 };
        // 본부 포(hqCannonRange - hqRadius)보다 짧아야 포탑이 없어도 웨이브가 끝난다
        public float monsterHqRange = 3f;
        // Web 빌드에서 60fps를 지키는 동시 마릿수. 넘으면 대기열에 남았다가 자리가 나면 나온다
        public int maxMonsters = 300;

        // 인덱스 = BuildingType
        public float[] buildingHp = { 60f, 40f, 50f, 40f, 90f, 80f, 90f, 50f, 30f };
        public float minerHp = 60f;
        public float structureRepairHps = 2f;

        public float spawnMargin = 5f;
        public float approachSpeed = 8f;
        public float spawnSpread = 10f;
        public int scoutDamage = 5;
        public float spawnInterval = 1.5f;
        // 침공은 GameState.survived(침공 시계가 돈 시간)가 길수록 세진다. 시계는 첫 건설 주문이나 clockGrace초에 돌기 시작한다
        public float clockGrace = 60f;
        public float waveHp = 12f;
        /// <summary>1분마다 체력에 곱하는 값.</summary>
        public float waveHpGrowth = 1.15f;
        public int waveCount = 5;
        public float waveCountPerMinute = 1f;
        // 웹 빌드에서 적이 끝없이 늘어 느려지지 않게 막는다. 채굴 소음으로 느는 몬스터는 따로 더한다
        public int waveCountMax = 20;
        /// <summary>침공 방향이 셋, 넷으로 느는 시각(초).</summary>
        public float[] waveDirTimes = { 480f, 720f };
        // 인덱스 = MonsterType. waveShareFrom차 침공부터 이 비율만큼 섞이고 나머지는 Nibbler
        public float[] waveShare = { 0f, 0.3f, 0.1f, 0.2f };
        public int[] waveShareFrom = { 1, 2, 3, 3 };

        public int disasterFromDefense = 2;
        public float disasterDelay = 25f;
        public float disasterDuration = 20f;
        public float disasterWarn = 10f;
        public float disasterNoiseMul = 2f;
    }
}

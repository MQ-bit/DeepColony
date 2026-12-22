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

    /// <summary>건물 한 종류의 수치. 그 건물에 없는 능력은 0이다.</summary>
    [Serializable]
    public class BuildingStats
    {
        public float ore;
        /// <summary>쓰는 전력.</summary>
        public int power;
        public float hp;
        /// <summary>짓는 시간(초). 강화에도 같은 시간이 든다.</summary>
        public float buildTime;

        public float upgradeOre;
        public int upgradeCrystal;
        /// <summary>강화하면 더 쓰는 전력.</summary>
        public int upgradePower;

        /// <summary>전력을 나눠 주는 반경. 건물이 원 안에 완전히 들어가야 켜진다.</summary>
        public float powerRange;
        /// <summary>능력이 닿는 거리. 기관포 사거리, 레이더 탐지, 메카 공장 수리, 채굴 가속기에 쓴다.</summary>
        public float range;

        public float dps;
        public float upgradeDps;
        public int solarDay;
        public int solarNight;
        public float batteryCapacity;
        public int batteryOutput;
        /// <summary>하나마다 남은 진동에서 이 비율을 줄인다. 아무리 많이 지어도 0이 되지 않는다.</summary>
        public float noiseCut;
        /// <summary>경보에 더하는 시간(초). 여러 개여도 한 번만 더한다. 쌓이면 경보 단계만 끝없이 늘릴 수 있다.</summary>
        public float alarmBonus;
        /// <summary>가까운 메카를 1초에 고치는 체력.</summary>
        public float repairHps;
        /// <summary>가까운 채굴기가 캐는 속도에 곱한다. 매장량은 그대로다.</summary>
        public float digSpeed;
        /// <summary>늘려 주는 인구(작업 로봇과 메카에 탄 로봇) 상한.</summary>
        public int crewCap;
    }

    /// <summary>채굴기 한 종류의 수치.</summary>
    [Serializable]
    public class MinerStats
    {
        public float ore;
        public int power;
        public float hp;
        public float buildTime;
        /// <summary>결정을 하나씩 얻는 간격(초). 일반 채굴기는 깊이 판 뒤부터 얻는다.</summary>
        public float crystalInterval;

        // 깊이 파기. 결정 채굴기는 할 수 없다
        public float upgradeOre;
        public int upgradePower;
        public float upgradeOutputMul;
        public float upgradeNoiseMul;
        /// <summary>깊이 파면 같은 땅에서 이만큼 더 얻는다.</summary>
        public float upgradeYieldMul;
    }

    /// <summary>본부의 수치.</summary>
    [Serializable]
    public class HqStats
    {
        public float hp;
        /// <summary>제 몫을 쓰고 남아 둘레에 나눠 주는 전력. 추가 본부도 하나마다 같은 양을 준다.</summary>
        public int power;
        public float powerRange;
        public float dps;
        public float range;
    }

    // 기획서 첫 플레이테스트 수치. 나중에 Supabase 기획 버전 JSON으로 교체한다.
    [Serializable]
    public class GameConfig
    {
        public float tick = 0.1f;
        /// <summary>지상 지형 시드. 0이면 전부 평지.</summary>
        public uint mapSeed;

        /// <summary>본부 연구 한 단계가 기본값에 더하는 비율.</summary>
        public float researchStep = 0.2f;
        public float researchCost = 80f;
        public float researchCostMul = 1.5f;
        /// <summary>이 단계까지는 광물만 든다. 그 뒤로 단계마다 결정이 researchCrystalStep개씩 늘어난다.</summary>
        public int researchFreeLevels = 3;
        public int researchCrystalStep = 5;

        public float startOre = 75f;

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

        // 스타크래프트 2 테란 건물에서 가져왔다. 비용은 그대로, 체력과 건설 시간은 1/5. 짝은 Docs/EndlessDefense.md
        // 본부와 건물. 게임에서는 GameBootstrap이 07_Data/Building 에셋 값으로 바꾸고, 이 값은 테스트가 쓴다
        public HqStats hq = new HqStats { hp = 300f, power = 6, powerRange = 24f, dps = 3f, range = 8.5f };
        public MinerStats miner = new MinerStats { ore = 75f, power = 2, hp = 100f, buildTime = 4.3f, crystalInterval = 30f, upgradeOre = 60f, upgradePower = 1, upgradeOutputMul = 2f, upgradeNoiseMul = 2f, upgradeYieldMul = 1.5f };
        public MinerStats crystalMiner = new MinerStats { ore = 75f, power = 3, hp = 100f, buildTime = 4.3f, crystalInterval = 5f };
        // 인덱스 = BuildingType (Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery, Relay, Hq)
        public BuildingStats[] buildings =
        {
            new BuildingStats { ore = 100f, power = 2, hp = 80f, buildTime = 5.7f, range = 12f, dps = 8f, upgradeOre = 75f, upgradeCrystal = 2, upgradePower = 1, upgradeDps = 12f },
            new BuildingStats { ore = 50f, hp = 80f, buildTime = 7.1f, powerRange = 14f, solarDay = 4, solarNight = 1, upgradeOre = 90f },
            new BuildingStats { ore = 125f, power = 1, hp = 170f, buildTime = 5f, noiseCut = 0.15f },
            new BuildingStats { ore = 100f, power = 1, hp = 40f, buildTime = 3.6f, range = 60f, alarmBonus = 5f },
            new BuildingStats { ore = 150f, power = 2, hp = 250f, buildTime = 8.6f, range = 6f, repairHps = 4f },
            new BuildingStats { ore = 150f, power = 1, hp = 150f, buildTime = 9.3f, range = 14f, digSpeed = 1.3f },
            new BuildingStats { ore = 100f, power = 1, hp = 80f, buildTime = 4.3f, crewCap = 4 },
            new BuildingStats { ore = 50f, hp = 80f, buildTime = 3.6f, powerRange = 14f, batteryCapacity = 160f, batteryOutput = 3 },
            new BuildingStats { ore = 20f, hp = 30f, buildTime = 4f, powerRange = 16f },
            new BuildingStats { ore = 400f, hp = 300f, buildTime = 14.2f, powerRange = 24f },
        };
        public BuildingStats Of(BuildingType t) => buildings[(int)t];
        public MinerStats Of(Miner m) => m.crystal ? crystalMiner : miner;
        /// <summary>켜진 레이더 말고 아군이 적을 알아보는 거리.</summary>
        public float sightRange = 18f;

        public int startCrew = 3;
        // 작업 로봇은 본부에서 뽑는다. 상한에는 메카에 탄 로봇도 들어간다
        public int baseCrewCap = 6;
        public float crewCost = 50f;
        public float crewTime = 12f;
        public int crewQueueMax = 5;
        // 유지비. freeCrew기까지는 본부가 충전해 주어 전력 없이도 움직인다
        public int freeCrew = 3;
        public int crewPower = 1;

        // 메카. 인덱스 = MechType (Kestrel, Bastion, Cinder). 게임에서는 GameBootstrap이 MechSpec 에셋 값으로 바꾸고, 이 값은 테스트가 쓴다
        public MechStats[] mechs =
        {
            new MechStats { ore = 70f, crew = 1, power = 1, buildTime = 8f, hp = 40f, dps = 6f, range = 9f, speed = 4.5f, radius = 0.85f },
            new MechStats { ore = 100f, crew = 2, power = 2, buildTime = 12f, hp = 240f, dps = 6f, range = 4f, block = 3f, speed = 4.5f, radius = 1.2f },
            new MechStats { ore = 130f, crystal = 3, crew = 2, power = 2, buildTime = 12f, hp = 80f, dps = 14f, range = 7f, splash = 3.5f, speed = 4.5f, radius = 1f },
        };
        public int mechQueueMax = 3;

        public float hqRadius = 5f;

        // 행성 지도: 큰 칸 regionsPerSide², 칸 하나는 cellsPerRegion² 격자
        public int regionsPerSide = 5;
        public int cellsPerRegion = 16;
        public float cellSize = 2.5f;
        public int startRegion = 12;

        public float repairCost = 35f;
        public float repairHp = 45f;
        public float repairCooldown = 15f;
        public float emergencyDamage = 12f;
        public float emergencyCooldown = 20f;
        public float emergencyRadius = 4f;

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
        /// <summary>전투가 이 시간(초)을 넘기면 적이 남아 있어도 다음 경보가 울린다. 없으면 한 마리를 살려 둬 침공을 멈출 수 있다.</summary>
        public float combatLimit = 90f;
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

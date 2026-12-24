using System;

namespace DeepColony.Core
{
    // 수치의 기본값. 로그인하면 GameTables가 서버 기획 표의 값으로 바꾼다
    [Serializable]
    public class GameConfig
    {
        public float tick = 0.1f;
        /// <summary>지상 지형 시드. 0이면 전부 평지.</summary>
        public uint mapSeed;

        /// <summary>업그레이드 한 단계마다 지금 값에 더 곱해지는 비율. 인덱스 = Research.</summary>
        public float[] researchStep = { 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.25f, 0.5f, 0.25f };
        /// <summary>업그레이드가 열리는 채굴 등급. 인덱스 = Research.</summary>
        public int[] researchRank = { 0, 0, 0, 0, 1, 2, 3, 4 };
        public float researchCost = 80f;
        public float researchCostMul = 1.5f;
        /// <summary>이 단계까지는 광물만 든다. 그 뒤로 단계마다 결정이 researchCrystalStep개씩 늘어난다.</summary>
        public int researchFreeLevels = 3;
        public int researchCrystalStep = 5;

        /// <summary>누적 채굴량이 이만큼이면 채굴 등급 1. 다음 등급마다 rankOreMul배가 필요하다.</summary>
        public float rankOre = 500f;
        public float rankOreMul = 4f;
        public float rankBonus = 1.25f;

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
        public float veinBonus = 1.5f;
        public float oreBeltBonus = 1.8f;
        public float ridgeNoiseScale = 0.75f;
        public float salvageFraction = 0.25f;

        // 스타크래프트 2 테란 건물에서 가져왔다. 비용은 그대로, 체력과 건설 시간은 1/5. 짝은 Docs/EndlessDefense.md
        // 본부와 건물. 게임에서는 GameBootstrap이 07_Data/Building 에셋 값으로 바꾸고, 이 값은 테스트가 쓴다
        public HqStats hq = new HqStats { hp = 300f, power = 6, powerRange = 24f, dps = 3f, range = 8.5f };
        public MinerStats miner = new MinerStats { ore = 75f, power = 2, hp = 100f, buildTime = 4.3f, crystalInterval = 30f, upgradeOre = 60f, upgradePower = 1, upgradeOutputMul = 2f, upgradeNoiseMul = 2f };
        // shortcut: 결정맥 위 결정 간격(crystalInterval)만 쓴다. 서버 miner 표에서 이 행을 정리할 때 나머지 열도 지운다
        public MinerStats crystalMiner = new MinerStats { ore = 75f, power = 3, hp = 100f, buildTime = 4.3f, crystalInterval = 5f };
        // 인덱스 = BuildingType (Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery, Relay, Hq, Mortar, Laser)
        public BuildingStats[] buildings =
        {
            new BuildingStats { ore = 100f, power = 2, hp = 80f, buildTime = 5.7f, range = 12f, dps = 8f, upgradeOre = 75f, upgradeCrystal = 2, upgradePower = 1, upgradeDps = 12f },
            new BuildingStats { ore = 50f, hp = 80f, buildTime = 7.1f, powerRange = 14f, solarDay = 4, solarNight = 1, upgradeOre = 90f },
            new BuildingStats { ore = 125f, power = 1, hp = 170f, buildTime = 5f, noiseCut = 0.15f },
            new BuildingStats { ore = 100f, power = 1, hp = 40f, buildTime = 3.6f, range = 60f, alarmBonus = 5f },
            new BuildingStats { ore = 150f, power = 2, hp = 250f, buildTime = 8.6f, range = 6f, repairHps = 4f },
            new BuildingStats { ore = 150f, power = 2, hp = 150f, buildTime = 9.3f, upgradeOre = 150f, upgradePower = 1, crystalOre = 40f, crystalInterval = 10f },
            new BuildingStats { ore = 100f, power = 1, hp = 80f, buildTime = 4.3f, crewCap = 10 },
            new BuildingStats { ore = 50f, hp = 80f, buildTime = 3.6f, powerRange = 14f, batteryCapacity = 160f, batteryOutput = 3 },
            new BuildingStats { ore = 20f, hp = 30f, buildTime = 4f, powerRange = 16f },
            new BuildingStats { ore = 400f, hp = 300f, buildTime = 14.2f, powerRange = 24f },
            new BuildingStats { ore = 150f, power = 3, hp = 100f, buildTime = 8f, range = 45f, minRange = 10f, splash = 4f, reload = 8f, dps = 6f, upgradeOre = 120f, upgradeCrystal = 3, upgradePower = 1, upgradeDps = 9f },
            new BuildingStats { ore = 150f, hp = 100f, buildTime = 8f, range = 16f, chargeCapacity = 40f, chargeUse = 4f, dps = 24f, upgradeOre = 120f, upgradeCrystal = 3, upgradeDps = 36f },
        };
        public BuildingStats Of(BuildingType t) => buildings[(int)t];
        /// <summary>깊이 판 채굴기가 결정 하나를 캐는 간격(초). 제노 결정맥 위에서는 훨씬 짧다.</summary>
        public float CrystalIntervalOf(Miner m) => (m.crystal ? crystalMiner : miner).crystalInterval;
        /// <summary>켜진 레이더 말고 아군이 적을 알아보는 거리.</summary>
        public float sightRange = 18f;

        public int startCrew = 3;
        // 작업 로봇은 본부에서 뽑는다. 상한에는 메카에 탄 로봇도 들어간다
        public int baseCrewCap = 6;
        public float crewCost = 50f;
        public float crewTime = 6f;
        public int crewQueueMax = 5;
        // 유지비. freeCrew기까지는 본부가 충전해 주어 전력 없이도 움직인다
        public int freeCrew = 3;
        public int crewPower = 1;

        // 메카. 인덱스 = MechType (Kestrel, Bastion, Cinder). 게임에서는 GameBootstrap이 MechSpec 에셋 값으로 바꾸고, 이 값은 테스트가 쓴다
        public MechStats[] mechs =
        {
            new MechStats { ore = 70f, crew = 1, buildTime = 8f, hp = 40f, dps = 6f, range = 9f, speed = 4.5f, radius = 0.85f },
            new MechStats { ore = 100f, crew = 2, buildTime = 12f, hp = 240f, dps = 6f, range = 4f, block = 3f, speed = 4.5f, radius = 1.2f },
            new MechStats { ore = 130f, crystal = 3, crew = 2, buildTime = 12f, hp = 80f, dps = 14f, range = 7f, splash = 3.5f, speed = 4.5f, radius = 1f },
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
        public float emergencyRadius = 7f;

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
        /// <summary>방어 보상에 더하는 광물(초당 수입 × 이 시간). 고정값만 주면 수입이 커진 뒤 의미가 없어진다.</summary>
        public float waveRewardSeconds = 20f;

        // 몬스터. 인덱스 = MonsterType (Nibbler, Spitter, Stomper, Flapper). 체력은 침공 체력에 곱한다
        public float[] monsterHpMul = { 1f, 3f, 12f, 2.5f };
        public float[] monsterSpeed = { 2f, 1.6f, 1.2f, 2.4f };
        public float[] monsterDps = { 0.5f, 3f, 8f, 2.5f };
        public float[] monsterRange = { 1.2f, 7f, 2.8f, 4f };
        /// <summary>잡으면 남기는 결정.</summary>
        public int[] monsterCrystals = { 0, 1, 2, 1 };
        // 본부 포(hqCannonRange - hqRadius)보다 짧아야 포탑이 없어도 웨이브가 끝난다
        public float monsterHqRange = 3f;
        // Web 빌드에서 60fps를 지키는 동시 마릿수. 넘으면 대기열에 남았다가 자리가 나면 나온다
        public int maxMonsters = 300;

        // 작업 로봇 한 기가 시설을 1초에 고치는 체력
        public float structureRepairHps = 2f;

        public float spawnMargin = 5f;
        public float approachSpeed = 8f;
        public float spawnSpread = 10f;
        public int scoutDamage = 1;
        public float spawnInterval = 0.2f;
        // 침공은 GameState.survived(침공 시계가 돈 시간)가 길수록 세진다. 시계는 첫 건설 주문이나 clockGrace초에 돌기 시작한다
        public float clockGrace = 60f;
        public float waveHp = 3.5f;
        /// <summary>1분마다 체력에 곱하는 값.</summary>
        public float waveHpGrowth = 1.3f;
        /// <summary>1분마다 몬스터 피해에 곱하는 값. 그대로면 끝없이 오르는 내구도 업그레이드를 못 따라가 판이 끝나지 않는다.</summary>
        public float monsterDamageGrowth = 1.06f;
        /// <summary>전투가 이 시간(초)을 넘기면 적이 남아 있어도 다음 경보가 울린다. 없으면 한 마리를 살려 둬 침공을 멈출 수 있다.</summary>
        public float combatLimit = 90f;
        public int waveCount = 8;
        public float waveCountPerMinute = 7f;
        // 웹 빌드에서 적이 끝없이 늘어 느려지지 않게 막는다. 채굴 소음으로 느는 몬스터는 따로 더한다
        public int waveCountMax = 80;
        /// <summary>침공 방향이 셋, 넷으로 느는 시각(초).</summary>
        public float[] waveDirTimes = { 480f, 720f };
        // 인덱스 = MonsterType. waveShareFrom차 침공부터 이 비율만큼 섞이고 나머지는 Nibbler
        public float[] waveShare = { 0f, 0.07f, 0.02f, 0.05f };
        public int[] waveShareFrom = { 1, 2, 3, 3 };

        public int disasterFromDefense = 2;
        public float disasterDelay = 25f;
        public float disasterDuration = 20f;
        public float disasterWarn = 10f;
        public float disasterNoiseMul = 2f;
    }
}

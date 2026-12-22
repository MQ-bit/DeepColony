using System;

namespace DeepColony.Core
{
    // 기획서 첫 플레이테스트 수치. 나중에 Supabase 기획 버전 JSON으로 교체한다.
    [Serializable]
    public class GameConfig
    {
        public float tick = 0.1f;
        /// <summary>지상 지형 시드. 0이면 전부 평지.</summary>
        public uint mapSeed;

        public int hqMaxHp = 100;
        public float startOre = 60f;
        public int startPower = 6;

        // 채굴기에 묶이지 않은 작업 로봇이 본부에서 가까운 지표 암석부터 캔다
        public int rocksPerRegion = 10;
        public float rockOre = 30f;
        public float rockRate = 0.6f;

        // 낮밤 한 주기는 dayLength + nightLength초이며 0초에 낮으로 시작한다
        public float dayLength = 120f;
        public float nightLength = 40f;
        public float nightWarn = 10f;

        public int minersPerDepth = 2;
        public int veinsPerRegion = 3;
        /// <summary>이 등급 이상인 칸에만 결정맥이 생긴다.</summary>
        public int crystalMinTier = 2;
        public float minerCost = 30f;
        public int minerPower = 2;
        public float minerUpgradeCost = 60f;
        public int minerUpgradePower = 1;
        public float minerUpgradeOutputMul = 2f;
        public float minerUpgradeNoiseMul = 1.5f;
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

        public float coolerCost = 60f;
        public int coolerPower = 1;
        public float coolerNoiseCut = 0.15f;
        public int coolerMax = 3;

        public float radarCost = 70f;
        public int radarPower = 1;
        public float radarAlarmBonus = 5f;
        public int radarMax = 2;

        public float repairBayCost = 90f;
        public int repairBayPower = 2;
        public float repairBayHps = 0.5f;

        public float depotCost = 100f;
        public float depotIncome = 1f;

        public float landingPadCost = 120f;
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
        public int gunUpgradePower = 1;
        public float gunUpgradeDps = 11f;

        // 메카. 인덱스 = MechType (Kestrel, Bastion, Cinder)
        public float[] mechOre = { 70f, 110f, 130f };
        public int[] mechCrew = { 1, 2, 2 };
        public int[] mechPower = { 1, 2, 2 };
        public float[] mechBuildTime = { 8f, 12f, 12f };
        public float[] mechHp = { 40f, 120f, 60f };
        public float[] mechDps = { 7f, 3f, 5f };
        public float[] mechRange = { 10f, 3f, 5f };
        public float[] mechSpeed = { 3f, 2f, 2.4f };
        public float[] mechRadius = { 0.85f, 1.2f, 1f };
        public float cinderSplash = 2.5f;
        public int mechQueueMax = 3;
        public float bastionBlock = 1.6f;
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
        public float workerSpeed = 2.6f;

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

        // 몬스터. 인덱스 = MonsterType (Nibbler, Spitter, Stomper, Flapper). 체력은 waveHp·finalHp에 곱한다
        public float[] monsterHpMul = { 1f, 1.25f, 5f, 0.9f };
        public float[] monsterSpeed = { 2f, 1.6f, 1.2f, 2.4f };
        public float[] monsterDps = { 2f, 3f, 8f, 2.5f };
        public float[] monsterRange = { 1.2f, 7f, 2.8f, 4f };
        // 본부 포(hqCannonRange - hqRadius)보다 짧아야 포탑이 없어도 웨이브가 끝난다
        public float monsterHqRange = 3f;

        // 인덱스 = BuildingType
        public float[] buildingHp = { 60f, 40f, 50f, 40f, 90f, 80f, 90f, 50f };
        public float minerHp = 60f;
        public float structureRepairHps = 2f;

        public float spawnMargin = 5f;
        public float approachSpeed = 8f;
        public float spawnSpread = 10f;
        public int scoutDamage = 5;
        public float spawnInterval = 1.5f;
        // 인덱스 = 일반 침공 차수 - 1, 마지막 값은 이후 차수에 반복 적용
        public float[] waveHp = { 12f, 16f, 20f, 24f };
        public int[] waveCount = { 5, 8, 8, 10 };
        // waveCount 가운데 몇 마리인지. 나머지는 Nibbler
        public int[] waveSpitters = { 0, 2, 2, 3 };
        public int[] waveStompers = { 0, 0, 1, 1 };
        public int[] waveFlappers = { 0, 0, 2, 2 };

        public int crystalGoal = 30;
        public float finalDuration = 45f;
        public float[] finalGroupTimes = { 0f, 15f, 30f };
        public int finalGroupCount = 7;
        public int finalSpitters = 2;
        public int finalStompers = 1;
        public int finalFlappers = 1;
        public float finalHp = 24f;
        public float finalSpawnInterval = 1f;

        public int disasterFromDefense = 2;
        public float disasterDelay = 25f;
        public float disasterDuration = 20f;
        public float disasterWarn = 10f;
        public float disasterNoiseMul = 2f;
    }
}

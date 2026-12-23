using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum Phase { Mining, Alarm, Combat, Maintenance, Lost }

    [Serializable]
    public class GameState
    {
        public Phase phase = Phase.Mining;
        public float time;
        /// <summary>본부 체력.</summary>
        public float hp;
        public bool hqLost;
        public float ore;
        public int crystals;
        public float vibration;
        public int startRegion;
        public List<Region> regions = new List<Region>();
        public List<Miner> miners = new List<Miner>();
        public List<Building> buildings = new List<Building>();
        public List<Enemy> enemies = new List<Enemy>();
        public List<Shell> shells = new List<Shell>();
        public List<RepairJob> repairs = new List<RepairJob>();
        public List<Mech> mechs = new List<Mech>();
        /// <summary>명령 없이 기다리는 메카가 이만큼 모이면 함께 출격한다.</summary>
        public int sortieSize = 4;
        public List<PendingSpawn> spawnQueue = new List<PendingSpawn>();
        public int nextId = 1;
        public int nextOrder = 1;

        public bool envClockStarted;
        /// <summary>침공 시계가 돈 시간. 침공 세기와 최고 기록의 기준이다.</summary>
        public float survived;
        public float sinceMaintenance;
        public float phaseTimer;
        public int defenses;
        public int waveNumber;
        public int[] waveDirs = new int[0];
        /// <summary>다음 침공 방향 후보 넷. 앞에서부터 몇 개를 쓸지는 InvasionClock.NextDirs가 정한다.</summary>
        public int[] nextDirs = new int[0];
        public int crew;
        /// <summary>전력이 모자라 멈춘 작업 로봇 수. crew에 포함된다.</summary>
        public int crewOff;
        /// <summary>작업 로봇 생산 대기열. 취소하면 돌려줄 광물을 담고, 맨 앞을 crewProgress초째 만드는 중이다.</summary>
        public List<float> crewQueue = new List<float>();
        public float crewProgress;
        /// <summary>본부 연구 단계. 인덱스 = Research.</summary>
        public int[] research = new int[8];
        /// <summary>메카 종류마다 올린 단계. 인덱스 = MechType.</summary>
        public int[] mechLevel = new int[3];
        /// <summary>끝낸 첫 안내 목표 수. 건물이 부서져도 되돌아가지 않는다.</summary>
        public int goal;
        /// <summary>칸마다 남은 지표 암석 광물. 0이면 돌이 없다.</summary>
        public float[] rocks = new float[0];
        /// <summary>플레이어가 먼저 캐라고 고른 돌의 칸 번호. 없으면 -1.</summary>
        public int firstRock = -1;
        public float stored;
        public int waveSize;
        public float waveHp;

        public float repairCooldown;
        public float emergencyCooldown;
        /// <summary>총력전이 끝날 때까지, 다시 쓸 수 있을 때까지 남은 초.</summary>
        public float allOut, allOutCooldown;

        public float totalOreMined;
        /// <summary>누적 채굴량으로 오르는 등급. 내려가지 않는다.</summary>
        public int mineRank;
        /// <summary>이번 판에서 가장 높았던 초당 광물 수입.</summary>
        public float bestIncome;
        public string lastDamageCause = "";
        public uint rng = 2463534242u;
        public uint mapSeed;

        public bool Over => phase == Phase.Lost;

        /// <summary>적이 없고 오는 중도 아니라 저장할 수 있는 때인지. 전투가 길어지면 적이 남은 채 다음 경보가 울리므로 phase로는 알 수 없다.</summary>
        public bool Quiet => enemies.Count == 0 && spawnQueue.Count == 0;

        /// <summary>이 코드로 이어 갈 수 있는 판인지. 맵이나 업그레이드 종류가 달라진 옛 저장은 맞지 않는다.</summary>
        public bool Fits(GameConfig config)
        {
            int side = config.regionsPerSide * config.cellsPerRegion;
            return !Over && Quiet && regions.Count == config.regionsPerSide * config.regionsPerSide && rocks.Length == side * side
                && nextDirs.Length == Dirs.Count && research.Length == Enum.GetValues(typeof(Research)).Length && mechLevel.Length == Enum.GetValues(typeof(MechType)).Length;
        }

        /// <summary>로봇 생산과 연구를 할 수 있는 본부가 하나라도 있는지.</summary>
        public bool HasHq => !hqLost || CountOf(BuildingType.Hq, true) > 0;

        public int CountOf(BuildingType t, bool activeOnly)
        {
            int n = 0;
            foreach (var b in buildings) if (b.type == t && (activeOnly ? b.Active : true)) n++;
            return n;
        }
    }
}

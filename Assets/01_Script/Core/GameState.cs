using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum Phase { Mining, Alarm, Combat, Maintenance, Lost }

    /// <summary>지상 칸의 매장물. 광맥은 채굴기 생산 증가, 결정맥에는 결정 채굴기만 선다.</summary>
    public enum Deposit { None, Vein, Crystal }

    public enum BuildingType { Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery, Relay, Hq }

    // 0=북 1=동 2=남 3=서. 월드 +z가 북쪽.
    public static class Dirs
    {
        public const int Count = 4;
        public static readonly string[] Names = { "북", "동", "남", "서" };
        public static readonly float[] X = { 0f, 1f, 0f, -1f };
        public static readonly float[] Z = { 1f, 0f, -1f, 0f };
    }

    [Serializable]
    public class Region
    {
        public int x, y;
        public int tier;
        public bool claimed;
    }

    [Serializable]
    public class Miner
    {
        public int id;
        public int region, gx, gy;
        public int level = 1;
        /// <summary>몬스터에게 받은 피해. 전투가 아닐 때 회복한다.</summary>
        public float harm;
        public bool crystal;
        public bool onVein;
        public bool enabled;
        /// <summary>전력 영역 안에 있다. 매 틱 GameSession.LinkPower가 정한다.</summary>
        public bool linked;
        public float build;
        public float spent;
        public float crystalProgress;
        public float alarmActive;
        /// <summary>전력·인원 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;
        /// <summary>건설을 맡은 작업 로봇이 있다. walk는 현장까지 남은 이동 시간.</summary>
        public bool builder;
        public float walk;
        /// <summary>건설·강화를 주문한 순서. 작업 로봇은 작은 값부터 맡는다.</summary>
        public int order;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled && linked;
    }

    [Serializable]
    public class Building
    {
        public int id;
        public int gx, gy;
        public BuildingType type;
        public int level = 1;
        /// <summary>몬스터에게 받은 피해. 전투가 아닐 때 회복한다.</summary>
        public float harm;
        public bool enabled;
        /// <summary>전력 영역 안에 있다. 매 틱 GameSession.LinkPower가 정한다.</summary>
        public bool linked;
        public float build;
        public float spent;
        /// <summary>전력 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;
        /// <summary>생산 대기열. 맨 앞을 produce초째 만드는 중이다.</summary>
        public List<MechType> queue = new List<MechType>();
        public float produce;
        public bool builder;
        public float walk;
        public int order;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled && linked;
    }

    public enum MechType { Kestrel, Bastion, Cinder }

    public enum Research { Mining, Turret, Mech, Armor }

    [Serializable]
    public class Mech
    {
        public int id;
        public MechType type;
        public float x, z;
        public float hp, maxHp;
        public bool enabled = true;
        public bool starved;
        /// <summary>이동 명령의 칸 경로(마지막은 목적지 칸)와 최종 지점.</summary>
        public List<int> path = new List<int>();
        public float tx, tz;
        public bool moving;
        /// <summary>지나가는 메카에게 자리를 비켜 준 상태. 돌아갈 자리는 tx, tz에 둔다.</summary>
        public bool displaced;
        /// <summary>공격 명령을 받은 적의 id(없으면 0)와, 마지막으로 길을 찾은 적의 칸.</summary>
        public int attackId;
        public int chaseCell;

        public bool Active => enabled && hp > 0f;
    }

    public enum MonsterType { Nibbler, Spitter, Stomper, Flapper }

    [Serializable]
    public class Enemy
    {
        public int id;
        public MonsterType type;
        public int dir;
        public float x, z;
        public float hp;
        public float maxHp;
        public float speed;
        public int targetBlock = -1;
        public int damage;
    }

    [Serializable]
    public class PendingSpawn
    {
        public MonsterType type;
        public int dir;
        public float offset;
        public float hp;
        public float at;
    }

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
        public List<Mech> mechs = new List<Mech>();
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
        /// <summary>다음 침공 방향 후보 넷. 앞에서부터 몇 개를 쓸지는 GameSession.NextDirs가 정한다.</summary>
        public int[] nextDirs = new int[0];
        public int crew;
        /// <summary>전력이 모자라 멈춘 작업 로봇 수. crew에 포함된다.</summary>
        public int crewOff;
        /// <summary>작업 로봇 생산 대기열. 취소하면 돌려줄 광물을 담고, 맨 앞을 crewProgress초째 만드는 중이다.</summary>
        public List<float> crewQueue = new List<float>();
        public float crewProgress;
        /// <summary>본부 연구 단계. 인덱스 = Research.</summary>
        public int[] research = new int[4];
        /// <summary>끝낸 첫 안내 목표 수. 건물이 부서져도 되돌아가지 않는다.</summary>
        public int goal;
        /// <summary>칸마다 남은 지표 암석 광물. 0이면 돌이 없다.</summary>
        public float[] rocks = new float[0];
        /// <summary>칸마다 채굴기가 캘 수 있는 남은 양. 결정맥 칸은 결정 개수다.</summary>
        public float[] ground = new float[0];
        /// <summary>채굴기가 다 캐서 구덩이가 남은 자리(2×2의 남서쪽 칸 번호).</summary>
        public List<int> pits = new List<int>();
        public float stored;
        public int waveSize;
        public float waveHp;

        public float repairCooldown;
        public float emergencyCooldown;

        public float totalOreMined;
        public string lastDamageCause = "";
        public uint rng = 2463534242u;
        public uint mapSeed;
    }
}

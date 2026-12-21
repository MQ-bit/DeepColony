using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum Phase { Mining, Alarm, Combat, Maintenance, Final, Won, Lost }

    /// <summary>지상 칸의 매장물. 광맥은 채굴기 생산 증가, 결정맥에는 결정 채굴기만 선다.</summary>
    public enum Deposit { None, Vein, Crystal }

    public enum BuildingType { Gun, Solar, Cooler, Radar, RepairBay, Depot, LandingPad, Battery }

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
        public bool crystal;
        public bool onVein;
        public bool enabled;
        public float build;
        public float spent;
        public float crystalProgress;
        public float alarmActive;
        /// <summary>전력·인원 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled;
    }

    [Serializable]
    public class Building
    {
        public int id;
        public int gx, gy;
        public BuildingType type;
        public int level = 1;
        public bool enabled;
        public float build;
        public float spent;
        /// <summary>전력 부족으로 꺼졌다. 여유가 생기면 저절로 다시 켜진다.</summary>
        public bool starved;

        public bool Built => build <= 1e-3f;
        public bool Active => Built && enabled;
    }

    [Serializable]
    public class Enemy
    {
        public int id;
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
        public float hp;
        public float ore;
        public int crystals;
        public float vibration;
        public int startRegion;
        public List<Region> regions = new List<Region>();
        public List<Miner> miners = new List<Miner>();
        public List<Building> buildings = new List<Building>();
        public List<Enemy> enemies = new List<Enemy>();
        public List<PendingSpawn> spawnQueue = new List<PendingSpawn>();
        public int nextId = 1;

        public bool envClockStarted;
        public float sinceMaintenance;
        public float phaseTimer;
        public int defenses;
        public int waveNumber;
        public int[] waveDirs = new int[0];
        public int[] nextDirs = new int[0];
        public int crew;
        public float crewProgress;
        /// <summary>칸마다 남은 지표 암석 광물. 0이면 돌이 없다.</summary>
        public float[] rocks = new float[0];
        public float stored;
        public int waveSize;

        public float repairCooldown;
        public float emergencyCooldown;

        public float totalOreMined;
        public string lastDamageCause = "";
        public uint rng = 2463534242u;
        public uint mapSeed;
    }
}

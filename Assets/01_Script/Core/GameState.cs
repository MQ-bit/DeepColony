using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum Phase { Mining, Alarm, Combat, Maintenance, Final, Won, Lost }

    public enum TileKind { Rock, Vein, Crystal, Floor, Elevator }

    public enum BuildingType { Gun, Generator, Cooler, Radar, RepairBay, Depot, LandingPad }

    // 0=북 1=동 2=남 3=서. 월드 +z가 북쪽.
    public static class Dirs
    {
        public const int Count = 4;
        public static readonly string[] Names = { "북", "동", "남", "서" };
        public static readonly float[] X = { 0f, 1f, 0f, -1f };
        public static readonly float[] Z = { 1f, 0f, -1f, 0f };
    }

    [Serializable]
    public class Tile
    {
        public TileKind kind;
        public int hits;
        public bool open;
        public bool initialOpen;

        public bool Minable => open && !initialOpen;
    }

    [Serializable]
    public class DepthState
    {
        public const int Size = 7;
        public Tile[] tiles = new Tile[Size * Size];

        public Tile At(int x, int y) => tiles[y * Size + x];

        public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

        // 기획서 7×7 고정 맵. y=0이 위(북)쪽.
        static readonly string[] Layout =
        {
            "###V###",
            "#######",
            "##...##",
            "##.E.VV",
            "##...##",
            "#######",
            "##V####",
        };

        public static DepthState Create(int tier)
        {
            var d = new DepthState();
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                char c = Layout[y][x];
                var t = new Tile();
                switch (c)
                {
                    case 'V': t.kind = TileKind.Vein; break;
                    case '.': t.kind = TileKind.Floor; t.open = true; t.initialOpen = true; break;
                    case 'E': t.kind = TileKind.Elevator; t.open = true; t.initialOpen = true; break;
                    default: t.kind = TileKind.Rock; break;
                }
                d.tiles[y * Size + x] = t;
            }
            // 가장 먼 등급 칸만 동쪽 끝 광맥이 결정맥
            if (tier >= 2) d.At(6, 3).kind = TileKind.Crystal;
            return d;
        }
    }

    [Serializable]
    public class Region
    {
        public int x, y;
        public int tier;
        public bool claimed;
        public DepthState mine;
    }

    [Serializable]
    public class Miner
    {
        public int id;
        public int region, x, y;
        public int level = 1;
        public bool crystal;
        public bool onVein;
        public bool enabled;
        public float build;
        public float spent;
        public float crystalProgress;
        public float alarmActive;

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
        public int waveSize;

        public float repairCooldown;
        public float emergencyCooldown;

        public float totalOreMined;
        public string lastDamageCause = "";
        public uint rng = 2463534242u;
        public uint mapSeed;
    }
}

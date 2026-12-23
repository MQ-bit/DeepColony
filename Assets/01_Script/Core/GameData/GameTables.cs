using System;
using System.Collections.Generic;
using System.Linq;

namespace DeepColony.Core
{
    // 서버 기획 표의 한 행씩을 받는 그릇(DTO). 필드 이름이 곧 표의 열 이름이다
    [Serializable] public class BuildingRow : BuildingStats { public string type; }
    [Serializable] public class MinerRow : MinerStats { public string type; }
    [Serializable] public class MechRow : MechStats { public string type; }

    [Serializable]
    public class MonsterRow
    {
        public string type;
        public float hpMul, speed, dps, range, share;
        public int crystals, shareFrom;
    }

    [Serializable]
    public class ResearchRow
    {
        public string type;
        public float step;
        public int unlockRank;
    }

    [Serializable]
    public class TierRow
    {
        public int tier;
        public float oreRate, noise, claimCost;
        public int claimDefenses;
    }

    [Serializable]
    public class SettingRow
    {
        public string key;
        public double value;
    }

    /// <summary>서버 기획 표 전체. 표는 supabase/migrations에 있다.</summary>
    [Serializable]
    public class GameTables
    {
        const string NormalMiner = "Miner", CrystalMiner = "CrystalMiner";

        // 저장한 판의 좌표가 어긋나거나 계산과 성능이 달라지는 값은 서버에서 바꾸지 못하게 한다
        static readonly HashSet<string> Locked = new HashSet<string>
        {
            nameof(GameConfig.tick), nameof(GameConfig.mapSeed), nameof(GameConfig.maxMonsters), nameof(GameConfig.hqRadius),
            nameof(GameConfig.regionsPerSide), nameof(GameConfig.cellsPerRegion), nameof(GameConfig.cellSize), nameof(GameConfig.startRegion),
        };

        public HqStats[] hq;
        public BuildingRow[] buildings;
        public MinerRow[] miners;
        public MechRow[] mechs;
        public MonsterRow[] monsters;
        public ResearchRow[] research;
        public TierRow[] tiers;
        public SettingRow[] settings;

        /// <summary>표의 값을 config에 넣는다. 표가 틀리면 이유를, 맞으면 null을 돌려준다.</summary>
        public string Apply(GameConfig config)
        {
            if (hq == null || hq.Length != 1) return "hq_stats 표는 한 행이어야 합니다";
            var errors = new[]
            {
                Sort<BuildingType, BuildingRow>("building_stats", buildings, r => r.type, out var b),
                Sort<MechType, MechRow>("mech_stats", mechs, r => r.type, out var m),
                Sort<MonsterType, MonsterRow>("monster_stats", monsters, r => r.type, out var e),
                Sort<Research, ResearchRow>("research_stats", research, r => r.type, out var s),
                Sort("miner_stats", new[] { NormalMiner, CrystalMiner }, miners, r => r.type, out var d),
                Sort("tier_stats", config.tierRate.Select((_, i) => i.ToString()).ToArray(), tiers, r => r.tier.ToString(), out var t),
            };
            string error = errors.FirstOrDefault(x => x != null);
            if (error != null) return error;

            config.hq = hq[0];
            config.buildings = b;
            config.mechs = m;
            config.miner = d[0];
            config.crystalMiner = d[1];
            config.monsterHpMul = e.Select(r => r.hpMul).ToArray();
            config.monsterSpeed = e.Select(r => r.speed).ToArray();
            config.monsterDps = e.Select(r => r.dps).ToArray();
            config.monsterRange = e.Select(r => r.range).ToArray();
            config.monsterCrystals = e.Select(r => r.crystals).ToArray();
            config.waveShare = e.Select(r => r.share).ToArray();
            config.waveShareFrom = e.Select(r => r.shareFrom).ToArray();
            config.researchStep = s.Select(r => r.step).ToArray();
            config.researchRank = s.Select(r => r.unlockRank).ToArray();
            config.tierRate = t.Select(r => r.oreRate).ToArray();
            config.tierNoise = t.Select(r => r.noise).ToArray();
            config.claimCost = t.Select(r => r.claimCost).ToArray();
            config.claimDefenses = t.Select(r => r.claimDefenses).ToArray();
            return ApplySettings(config);
        }

        string ApplySettings(GameConfig config)
        {
            // 표를 읽지 못해 비어 온 것을 기본값으로 덮고 넘어가지 않게 한다
            if (settings == null || settings.Length == 0) return "game_settings 표가 비어 있습니다";
            foreach (var row in settings)
            {
                var field = Locked.Contains(row.key) ? null : typeof(GameConfig).GetField(row.key);
                if (field?.FieldType == typeof(float)) field.SetValue(config, (float)row.value);
                else if (field?.FieldType != typeof(int)) return $"game_settings에 쓸 수 없는 이름입니다: {row.key}";
                else if (row.value != Math.Floor(row.value)) return $"game_settings의 {row.key}는 정수여야 합니다";
                else field.SetValue(config, (int)row.value);
            }
            return null;
        }

        static string Sort<TType, TRow>(string table, TRow[] rows, Func<TRow, string> nameOf, out TRow[] sorted) where TType : Enum =>
            Sort(table, Enum.GetNames(typeof(TType)), rows, nameOf, out sorted);

        // GameConfig의 배열은 순서가 곧 종류라서 이름으로 줄을 세운다
        static string Sort<TRow>(string table, string[] names, TRow[] rows, Func<TRow, string> nameOf, out TRow[] sorted)
        {
            rows ??= new TRow[0];
            sorted = names.Select(n => rows.FirstOrDefault(r => nameOf(r) == n)).ToArray();
            int missing = Array.IndexOf(sorted, default);
            if (missing >= 0) return $"{table} 표에 {names[missing]} 행이 없습니다";
            return rows.Length == names.Length ? null : $"{table} 표에 모르는 행이나 겹친 행이 있습니다";
        }
    }
}

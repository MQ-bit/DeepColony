using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 업그레이드와 채굴 등급, 그 배수가 곱해진 체력·피해. 사는 즉시 적용되고 단계 상한이 없다
    public class ResearchLab
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;

        internal ResearchLab(GameConfig config, GameState state, List<Notice> notices)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
        }

        public int LevelOf(Research r) => state.research[(int)r];
        public float StepOf(Research r) => 1f + config.researchStep[(int)r];
        public float BonusOf(Research r) => BonusAt(r, LevelOf(r));
        public float NextBonusOf(Research r) => BonusAt(r, LevelOf(r) + 1);

        // 폭격 피해는 기지 화력을 따라 이미 곱으로 크므로, 여기까지 곱하면 판이 끝나지 않는다
        float BonusAt(Research r, int level) => r == Research.Barrage ? 1f + config.researchStep[(int)r] * level : (float)Math.Pow(StepOf(r), level);
        public bool IsOpen(Research r) => state.mineRank >= config.researchRank[(int)r];
        public float CostOf(Research r) => (float)Math.Round(config.researchCost * Math.Pow(config.researchCostMul, LevelOf(r)));
        public int CrystalsOf(Research r) => Math.Max(0, LevelOf(r) + 1 - config.researchFreeLevels) * config.researchCrystalStep;

        public float RankBonus => (float)Math.Pow(config.rankBonus, state.mineRank);
        /// <summary>돌과 채굴기에서 얻는 광물 배수.</summary>
        public float MineGain => BonusOf(Research.Mining) * RankBonus;
        /// <summary>다음 채굴 등급에 필요한 누적 채굴량.</summary>
        public float NextRankOre => config.rankOre * (float)Math.Pow(config.rankOreMul, state.mineRank);

        internal void StepRank()
        {
            while (state.totalOreMined >= NextRankOre) state.mineRank++;
        }

        public string BuyResearch(Research r)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!state.HasHq) return "본부가 부서졌습니다";
            if (!IsOpen(r)) return $"채굴 등급 {config.researchRank[(int)r]}에 열립니다";
            float cost = CostOf(r);
            int crystals = CrystalsOf(r);
            if (Pay(cost, crystals) is string lack) return lack;
            float hqBefore = HqMaxHp;
            state.research[(int)r]++;
            // 늘어난 최대치만큼 지금 체력도 채워 준다
            if (!state.hqLost) state.hp += HqMaxHp - hqBefore;
            return null;
        }

        string Pay(float cost, int crystals)
        {
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            if (state.crystals < crystals) return $"결정 {crystals - state.crystals}개 부족. 결정 정제소가 만듭니다";
            state.ore -= cost;
            state.crystals -= crystals;
            return null;
        }

        /// <summary>이 단계마다 유닛의 특성이 한 번씩 강해진다.</summary>
        public const int TraitEvery = 3;
        // 사거리나 범위가 끝없이 늘면 화면 밖까지 닿으므로 특성에만 상한을 둔다
        public const int MaxTrait = 5;
        const float MechCostShare = 0.6f, RangeStep = 0.08f, SplashStep = 0.15f, GuardStep = 0.06f, WalkStep = 0.1f, DriverStep = 1.1f;
        /// <summary>가디언이 둘레의 메카를 지켜 주는 거리.</summary>
        public const float GuardRadius = 8f;

        static int TraitAt(int level) => Math.Min(MaxTrait, level / TraitEvery);
        public int LevelOf(MechType t) => state.mechLevel[(int)t];
        public int TraitOf(MechType t) => TraitAt(LevelOf(t));
        public int WorkerTrait => TraitAt(LevelOf(Research.Work));

        public float BonusOf(MechType t) => (float)Math.Pow(StepOf(Research.Mech), LevelOf(t));
        public float CostOf(MechType t) => (float)Math.Round(MechCostShare * config.researchCost * Math.Pow(config.researchCostMul, LevelOf(t)));
        public int CrystalsOf(MechType t) => Math.Max(0, LevelOf(t) + 1 - config.researchFreeLevels) * config.researchCrystalStep;

        public string BuyMech(MechType t)
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!state.HasHq) return "본부가 부서졌습니다";
            if (Pay(CostOf(t), CrystalsOf(t)) is string lack) return lack;
            float squad = SquadBonus;
            state.mechLevel[(int)t]++;
            float max = MaxHpOf(t);
            foreach (var m in state.mechs)
            {
                if (m.type != t) continue;
                m.hp += max - m.maxHp;
                m.maxHp = max;
            }
            if (LevelOf(t) % BreakEvery == 0) notices.Add(new Notice(NoticeKind.Boost, $"{Names.Of(t)} 돌파!", $"피해 ×{BreakStep}"));
            if (SquadBonus > squad) notices.Add(new Notice(NoticeKind.Boost, "혼성 편대!", $"모든 메카 피해 ×{SquadStep}"));
            return null;
        }

        public float WorkerSpeed => config.workerSpeed * (1f + WalkStep * WorkerTrait);
        /// <summary>작업 로봇의 특성이 채굴기 수입에 곱하는 배수.</summary>
        public float DriverBonus => (float)Math.Pow(DriverStep, WorkerTrait);

        /// <summary>메카는 이 단계마다 돌파해 피해가 크게 뛴다. 체력까지 올리면 판이 끝나지 않는다.</summary>
        public const int BreakEvery = 5;
        /// <summary>세 메카 가운데 가장 낮은 단계가 이만큼 오를 때마다 모든 메카의 피해가 오른다.</summary>
        public const int SquadEvery = 2;
        public const float BreakStep = 1.5f, SquadStep = 1.15f;

        public int LowestMech => Math.Min(state.mechLevel[0], Math.Min(state.mechLevel[1], state.mechLevel[2]));
        public float SquadBonus => (float)Math.Pow(SquadStep, LowestMech / SquadEvery);
        /// <summary>업그레이드로 오른 그 메카의 피해 배수. 돌파와 혼성 편대까지 넣는다.</summary>
        public float DamageBonusOf(MechType t) => BonusOf(t) * (float)Math.Pow(BreakStep, LevelOf(t) / BreakEvery) * SquadBonus;
        public float DpsOf(MechType t) => config.mechs[(int)t].dps * DamageBonusOf(t) * AllOutBonus;
        public float RangeOf(MechType t) => config.mechs[(int)t].range * (t == MechType.Kestrel ? 1f + RangeStep * TraitOf(t) : 1f);
        public float SplashOf(MechType t) => config.mechs[(int)t].splash * (t == MechType.Cinder ? 1f + SplashStep * TraitOf(t) : 1f);
        public float GuardShare => GuardStep * TraitOf(MechType.Bastion);

        /// <summary>이 메카가 받는 피해의 비율. 가디언이 여럿이어도 한 번만 줄인다.</summary>
        public float HurtOf(Mech m) => GuardShare > 0f && state.mechs.Exists(g => g.type == MechType.Bastion && g.Active && g.hp > 0f
            && ColonyMap.Dist(g.x, g.z, m.x, m.z) <= GuardRadius) ? 1f - GuardShare : 1f;

        // 1.2배 같은 소수 오차가 체력 표시를 1 올리지 않도록 반올림한다
        public float HqMaxHp => (float)Math.Round(config.hq.hp * BonusOf(Research.Armor));
        public float MaxHpOf(Miner m) => (float)Math.Round(config.miner.hp * BonusOf(Research.Armor));
        public float MaxHpOf(Building b) => (float)Math.Round(config.Of(b.type).hp * BonusOf(Research.Armor));
        public float MaxHpOf(MechType t) => (float)Math.Round(config.mechs[(int)t].hp * BonusOf(t));

        public float GunDps(int level) => DpsOf(config.Of(BuildingType.Gun), level);

        public float LaserDps(int level) => DpsOf(config.Of(BuildingType.Laser), level);

        public float MortarDps(int level) => DpsOf(config.Of(BuildingType.Mortar), level);

        /// <summary>박격포 한 발이 터진 자리의 적마다 주는 피해.</summary>
        public float ShellDamage(int level) => MortarDps(level) * config.Of(BuildingType.Mortar).reload;

        float DpsOf(BuildingStats gun, int level) => (level > 1 ? gun.upgradeDps : gun.dps) * BonusOf(Research.Turret) * AllOutBonus;
        public float HqCannonDps => config.hq.dps * BonusOf(Research.Turret) * AllOutBonus;

        public const float AllOutPower = 2f;
        float AllOutBonus => state.allOut > 0f ? AllOutPower : 1f;
    }
}

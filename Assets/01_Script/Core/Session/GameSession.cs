using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 한 판의 상태와 규칙. 규칙은 기능별 클래스가 맡고, 여기서는 그것들을 이어 정해진 순서로 돌린다.
    // 생성자의 순서가 곧 의존 방향이다. 앞의 클래스는 뒤의 클래스를 모른다.
    public class GameSession
    {
        public readonly GameConfig Config;
        public readonly GameState State;
        public readonly List<Notice> Notices = new List<Notice>();

        public ColonyMap Map { get; }
        public ResearchLab Lab { get; }
        public OreField Ore { get; }
        public Crew Crew { get; }
        public DayCycle Day { get; }
        public PowerGrid Power { get; }
        public MechFactory Factory { get; }
        public Construction Construction { get; }
        public Mining Mining { get; }
        public InvasionClock Invasion { get; }
        public MechSquad Squad { get; }
        public Towers Towers { get; }
        public MonsterBattle Battle { get; }
        public Goals Goals { get; }
        readonly MechMovement movement;
        readonly Repairs repairs;

        /// <summary>saved를 주면 그 판을 이어 간다. 이때 config의 맵 시드는 저장한 판의 것으로 바뀐다.</summary>
        public GameSession(GameConfig config, GameState saved = null)
        {
            Config = config;
            State = saved ?? NewState(config);
            if (saved != null)
            {
                config.mapSeed = saved.mapSeed;
                // JSON을 거치면 둘 다 목록에 없는 건물 사본을 가리킨다. 수리는 다음 틱에 다시 맡는다
                saved.repairs.Clear();
                saved.shells.Clear();
            }
            Map = new ColonyMap(config, State);
            Lab = new ResearchLab(config, State, Notices);
            Ore = new OreField(config, State, Map);
            Crew = new Crew(config, State);
            Day = new DayCycle(config, State);
            Power = new PowerGrid(config, State, Map, Crew, Day, Lab);
            Factory = new MechFactory(config, State, Notices, Map, Crew, Power, Lab);
            Construction = new Construction(config, State, Notices, Map, Ore, Crew, Power, Factory, Lab);
            repairs = new Repairs(config, State, Crew, Power, Construction, Lab);
            Mining = new Mining(config, State, Map, Ore, Crew, Lab);
            Invasion = new InvasionClock(config, State, Notices, Map);
            movement = new MechMovement(config, State, Map);
            var swarm = new Swarm(config, State, Notices, Map, Lab);
            Squad = new MechSquad(config, State, Notices, Map, Lab, movement, Factory, swarm);
            Towers = new Towers(config, State, Map, Lab, swarm);
            Battle = new MonsterBattle(config, State, Notices, Map, Lab, Construction, swarm);
            Goals = new Goals(config, State, Notices, Crew);
            if (saved == null) State.nextDirs = Invasion.ShuffledDirs();
        }

        static GameState NewState(GameConfig config)
        {
            var s = new GameState { hp = config.hq.hp, ore = config.startOre, crew = config.startCrew, startRegion = config.startRegion, mapSeed = config.mapSeed };
            int n = config.regionsPerSide;
            int sx = config.startRegion % n, sy = config.startRegion / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int tier = Math.Min(Math.Max(Math.Abs(x - sx), Math.Abs(y - sy)), config.tierRate.Length - 1);
                    s.regions.Add(new Region { x = x, y = y, tier = tier });
                }
            s.regions[config.startRegion].claimed = true;
            if (config.mapSeed != 0) s.rng = unchecked(config.mapSeed * 2654435761u);
            return s;
        }

        public bool Over => State.Over;

        /// <summary>지금 침공을 막아 내면 받는 광물.</summary>
        public float WaveReward => (float)Math.Round((Config.waveReward + Config.waveRewardSeconds * Mining.FullIncome) * Lab.BonusOf(Research.Bounty));

        public string Repair()
        {
            if (Over) return "게임이 끝났습니다";
            if (State.hqLost) return "본부가 부서졌습니다";
            if (State.repairCooldown > 0f) return $"재사용까지 {Math.Ceiling(State.repairCooldown)}초";
            if (State.hp >= Lab.HqMaxHp) return "체력이 가득합니다";
            if (State.ore < Config.repairCost) return $"광물 {Math.Ceiling(Config.repairCost - State.ore)} 부족";
            State.ore -= Config.repairCost;
            State.hp = Math.Min(Lab.HqMaxHp, State.hp + Config.repairHp);
            State.repairCooldown = Config.repairCooldown;
            return null;
        }

        // ───── 시뮬레이션: 전력 → 생산 → 경보·스폰 → 공격 → 이동·피해 → 승패 ─────

        public void Tick(float dt)
        {
            if (Over) return;
            var s = State;
            bool wasNight = Day.IsNight;
            float warnAt = Config.dayLength - Config.nightWarn;
            bool beforeWarn = s.time % Day.CycleLength < warnAt;
            s.time += dt;
            // 짓지 않고 기다리면 침공 없이 돌을 다 캘 수 있어서 시계를 늦어도 이때 돌린다
            if (s.time >= Config.clockGrace) s.envClockStarted = true;
            if (s.envClockStarted) s.survived += dt;
            if (Day.IsNight != wasNight) Notices.Add(Day.IsNight ? new Notice(NoticeKind.Night, "밤이 되었습니다", "태양광 출력 감소") : new Notice(NoticeKind.Day, "해가 떴습니다", "태양광 출력 회복"));
            else if (!Day.IsNight && beforeWarn && s.time % Day.CycleLength >= warnAt) Notices.Add(new Notice(NoticeKind.Night, $"{Config.nightWarn:0}초 뒤 밤이 됩니다"));
            s.repairCooldown = Math.Max(0f, s.repairCooldown - dt);
            s.emergencyCooldown = Math.Max(0f, s.emergencyCooldown - dt);
            s.allOut = Math.Max(0f, s.allOut - dt);
            s.allOutCooldown = Math.Max(0f, s.allOutCooldown - dt);

            repairs.Step(dt);
            Construction.StepConstruction(dt);
            Power.LinkPower();
            Power.EnforcePower();
            StepProduction(dt);
            Invasion.StepPhase(dt);
            StepAttack(dt);
            Squad.StepMechGuard();
            Squad.StepMechChase();
            movement.StepMechMovement(dt);
            movement.StepMechSeparation(dt);
            Battle.StepMovement(dt);
            Squad.StepMechLosses();
            Squad.StepDismantle();
            Battle.StepStructures();
            StepOutcome();
            Goals.StepGoals();
        }

        void StepProduction(float dt)
        {
            Mining.StepRocks(dt);
            Factory.StepMechProduction(dt);
            Power.StepBattery(dt);
            if (Crew.StepQueue(dt))
            {
                int off = State.crewOff;
                Power.SettleWorkers();
                Notices.Add(State.crewOff > off ? new Notice(NoticeKind.Crew, "엔지니어 완성", "전력 부족으로 대기") : new Notice(NoticeKind.Crew, "엔지니어 완성"));
            }
            Mining.StepMiners(dt);
            Mining.StepRefineries(dt);
            Lab.StepRank();
            State.bestIncome = Math.Max(State.bestIncome, Mining.OreIncome);
        }

        void StepAttack(float dt)
        {
            Towers.Step(dt);
            Squad.StepMechAttack(dt);
            Battle.RemoveDead();
        }

        /// <summary>본부 말고 다 지은 건물이 하나라도 남았는지. 강화 중인 것도 센다.</summary>
        bool AnyStanding => State.buildings.Exists(b => b.Built || b.level > 1) || State.miners.Exists(m => m.Built || m.level > 1);

        void LoseHq()
        {
            State.hp = 0f;
            State.hqLost = true;
            if (!State.HasHq) Crew.RefundCrewQueue();
            Map.BuildRoutes();
            if (AnyStanding) Notices.Add(new Notice(NoticeKind.Loss, "본부 파괴!", "남은 건물이 모두 부서지면 끝납니다"));
        }

        void StepOutcome()
        {
            var s = State;
            if (s.hp <= 0f && !s.hqLost) LoseHq();
            if (s.hqLost && !AnyStanding)
            {
                s.phase = Phase.Lost;
                return;
            }
            bool cleared = s.spawnQueue.Count == 0 && s.enemies.Count == 0;
            if (s.phase == Phase.Combat && cleared)
            {
                s.defenses++;
                float reward = WaveReward;
                s.ore += reward;
                s.vibration = 0f;
                s.phase = Phase.Maintenance;
                s.phaseTimer = 0f;
                Notices.Add(new Notice(NoticeKind.Defended, "방어 성공!", $"광물 +{reward}"));
                for (int tier = 1; tier < Config.claimDefenses.Length; tier++)
                    if (s.defenses == Config.claimDefenses[tier])
                    {
                        string title = $"등급 {tier + 1} 칸 개척 가능", rate = $"채굴량 ×{Config.tierRate[tier] / Config.tierRate[0]:0.#}";
                        Notices.Add(tier >= Config.crystalMinTier ? new Notice(NoticeKind.Claim, title, rate, "제노 결정맥 있음") : new Notice(NoticeKind.Claim, title, rate));
                    }
            }
        }
    }
}

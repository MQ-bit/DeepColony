using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 진동과 경보, 침공의 시기·방향·구성.
    public class InvasionClock
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly ColonyMap map;

        internal InvasionClock(GameConfig config, GameState state, List<Notice> notices, ColonyMap map)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.map = map;
        }

        public float AlarmDuration =>
            config.alarmDuration + (HasRadar ? config.Of(BuildingType.Radar).alarmBonus : 0f);

        public bool HasRadar => state.CountOf(BuildingType.Radar, true) > 0;

        public float NoiseOf(Miner m)
        {
            float n = map.BaseNoise(m.region);
            if (m.level > 1) n *= config.miner.upgradeNoiseMul;
            return n;
        }

        /// <summary>진동 흡수기를 모두 합쳐 남는 진동 비율.</summary>
        public float NoiseLeft => (float)Math.Pow(1f - config.Of(BuildingType.Cooler).noiseCut, state.CountOf(BuildingType.Cooler, true));

        public float NoiseRate
        {
            get
            {
                if (state.phase != Phase.Mining) return 0f;
                float n = 0f;
                foreach (var m in state.miners) if (m.Active) n += NoiseOf(m);
                n *= NoiseLeft;
                return DisasterActive ? n * config.disasterNoiseMul : n;
            }
        }

        bool DisasterEligible => state.phase == Phase.Mining && state.defenses >= config.disasterFromDefense;

        public bool DisasterActive =>
            DisasterEligible && state.sinceMaintenance >= config.disasterDelay &&
            state.sinceMaintenance < config.disasterDelay + config.disasterDuration;

        public bool DisasterWarning =>
            DisasterEligible && state.sinceMaintenance >= config.disasterDelay - config.disasterWarn &&
            state.sinceMaintenance < config.disasterDelay;

        public float SecondsToAlarm
        {
            get
            {
                if (state.phase != Phase.Mining) return float.PositiveInfinity;
                float t = float.PositiveInfinity;
                float rate = NoiseRate;
                if (rate > 0f) t = (config.alarmThreshold - state.vibration) / rate;
                if (state.envClockStarted) t = Math.Min(t, config.envAlarmTime - state.sinceMaintenance);
                return Math.Max(0f, t);
            }
        }

        /// <summary>이번 무리의 체력이 첫 무리의 몇 배인지.</summary>
        public float HpScale => state.waveHp / config.waveHp;

        public float PhaseRemaining
        {
            get
            {
                switch (state.phase)
                {
                    case Phase.Alarm: return AlarmDuration - state.phaseTimer;
                    case Phase.Maintenance: return config.maintenanceDuration - state.phaseTimer;
                    default: return 0f;
                }
            }
        }

        // xorshift32: 상태가 숫자 하나라 저장·복원해도 같은 순서가 나온다
        float NextRandom()
        {
            uint x = state.rng;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            state.rng = x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        float RandomOffset() => (NextRandom() * 2f - 1f) * config.spawnSpread;

        internal void StepPhase(float dt)
        {
            var s = state;
            switch (s.phase)
            {
                case Phase.Mining:
                    s.vibration += NoiseRate * dt;
                    if (s.envClockStarted) s.sinceMaintenance += dt;
                    if (s.vibration >= config.alarmThreshold ||
                        (s.envClockStarted && s.sinceMaintenance >= config.envAlarmTime))
                        StartAlarm();
                    break;

                case Phase.Alarm:
                    s.phaseTimer += dt;
                    foreach (var m in s.miners) if (m.Active) m.alarmActive += dt;
                    if (s.phaseTimer >= AlarmDuration - 1e-3f) StartCombat();
                    break;

                case Phase.Combat:
                    s.phaseTimer += dt;
                    SpawnDue(s.phaseTimer + 1e-3f);
                    if (s.phaseTimer >= config.combatLimit && s.spawnQueue.Count == 0 && s.enemies.Count > 0)
                    {
                        notices.Add(new Notice(NoticeKind.Muster, "다음 무리가 겹쳐 옵니다", $"{config.combatLimit:0}초 안에 다 못 잡음", "정비 시간과 방어 보상 없음"));
                        StartAlarm();
                    }
                    break;

                case Phase.Maintenance:
                    s.phaseTimer += dt;
                    if (s.phaseTimer >= config.maintenanceDuration - 1e-3f)
                    {
                        s.phase = Phase.Mining;
                        s.phaseTimer = 0f;
                        s.sinceMaintenance = 0f;
                    }
                    break;
            }
        }

        void SpawnDue(float now)
        {
            var s = state;
            for (int i = 0; i < s.spawnQueue.Count && s.enemies.Count < config.maxMonsters; i++)
            {
                var p = s.spawnQueue[i];
                if (p.at > now) continue;
                s.spawnQueue.RemoveAt(i--);
                var at = map.SpawnPoint(p.dir, p.offset);
                s.enemies.Add(new Enemy
                {
                    id = s.nextId++,
                    type = p.type,
                    dir = p.dir,
                    x = at.x,
                    z = at.z,
                    targetBlock = FirstBlock(p.type, at.x, at.z),
                    hp = p.hp,
                    maxHp = p.hp,
                    speed = config.monsterSpeed[(int)p.type] * (p.elite && p.type == MonsterType.Nibbler ? Evolution.EliteRunner : 1f),
                    stage = p.stage,
                    elite = p.elite,
                    damage = config.scoutDamage,
                });
            }
        }

        // 방향 수가 시간에 따라 늘어도 레이더가 이미 알려 준 방향은 바뀌지 않게 네 방향을 미리 섞어 둔다
        internal int[] ShuffledDirs()
        {
            var dirs = new[] { 0, 1, 2, 3 };
            for (int i = dirs.Length - 1; i > 0; i--)
            {
                int j = (int)(NextRandom() * (i + 1)) % (i + 1);
                (dirs[i], dirs[j]) = (dirs[j], dirs[i]);
            }
            return dirs;
        }

        /// <summary>지금 경보가 울리면 침공이 올 방향. 첫 침공은 하나, 이후는 둘에서 시작해 시간이 지나면 넷까지 는다.</summary>
        public int[] NextDirs
        {
            get
            {
                int n = 1;
                if (state.waveNumber > 0)
                {
                    n = 2;
                    foreach (float t in config.waveDirTimes) if (state.survived >= t) n++;
                }
                var dirs = new int[Math.Min(n, state.nextDirs.Length)];
                Array.Copy(state.nextDirs, dirs, dirs.Length);
                return dirs;
            }
        }

        void StartAlarm()
        {
            var s = state;
            s.phase = Phase.Alarm;
            s.phaseTimer = 0f;
            s.waveDirs = NextDirs;
            s.nextDirs = ShuffledDirs();
            s.waveNumber++;
            float minutes = s.survived / 60f;
            s.waveSize = Math.Min(config.waveCountMax, config.waveCount + (int)(minutes * config.waveCountPerMinute));
            s.waveHp = config.waveHp * (float)Math.Pow(config.waveHpGrowth, minutes);
            foreach (var m in s.miners) m.alarmActive = 0f;
        }

        void StartCombat()
        {
            var s = state;
            int extra = 0;
            foreach (var m in s.miners) if (m.alarmActive >= config.extraScoutMinActive - 1e-3f) extra++;
            extra = Math.Min(extra, config.maxExtraScouts);
            int total = s.waveSize + extra;
            s.spawnQueue.Clear();
            int elites = Evolution.ElitesIn(total, Evolution.StageOf(s.waveNumber));
            for (int i = 0; i < total; i++)
                QueueSpawn(TypeAt(i, total, CountInWave(MonsterType.Spitter), CountInWave(MonsterType.Stomper), CountInWave(MonsterType.Flapper)),
                    s.waveDirs[i % s.waveDirs.Length], s.waveHp, i * config.spawnInterval, Evolution.IsElite(i, total, elites));
            s.phase = Phase.Combat;
            s.phaseTimer = 0f;
            if (extra > 0) notices.Add(new Notice(NoticeKind.Muster, "채굴 소음에 적이 더 몰려옵니다", $"{Names.Of(MonsterType.Nibbler)} +{extra}"));
        }

        // 느린 놈이 떼보다 먼저 나와 길에서 추월당하지 않게 뒤에서부터 채운다
        static MonsterType TypeAt(int i, int total, int spitters, int stompers, int flappers) =>
            i >= total - stompers ? MonsterType.Stomper :
            i >= total - stompers - spitters ? MonsterType.Spitter :
            i >= total - stompers - spitters - flappers ? MonsterType.Flapper : MonsterType.Nibbler;

        // 나는 놈은 길 블록을 따르지 않고 본부로 곧장 온다
        int FirstBlock(MonsterType type, float x, float z) => type == MonsterType.Flapper ? -1 : map.EntryBlock(x, z);

        void QueueSpawn(MonsterType type, int dir, float hp, float at, bool elite) => state.spawnQueue.Add(new PendingSpawn
        { type = type, dir = dir, offset = RandomOffset(), hp = hp * config.monsterHpMul[(int)type] * (elite ? Evolution.EliteHp(type) : 1f), at = at, elite = elite, stage = Evolution.StageOf(state.waveNumber) });

        int CountInWave(MonsterType type) => state.waveNumber < config.waveShareFrom[(int)type] ? 0
            : (int)(state.waveSize * config.waveShare[(int)type] + 0.5f);

        /// <summary>이번 무리의 종류별 마리 수와, 처음보다 세졌으면 그 배수.</summary>
        public List<string> WaveFacts()
        {
            int spitters = CountInWave(MonsterType.Spitter), stompers = CountInWave(MonsterType.Stomper), flappers = CountInWave(MonsterType.Flapper);
            int elites = Evolution.ElitesIn(state.waveSize, Evolution.StageOf(state.waveNumber));
            var facts = new List<string>();
            int runners = state.waveSize - spitters - stompers - flappers;
            if (runners > 0) facts.Add($"{Names.Of(MonsterType.Nibbler)} {runners}");
            if (flappers > 0) facts.Add($"{Names.Of(MonsterType.Flapper)} {flappers}");
            if (spitters > 0) facts.Add($"{Names.Of(MonsterType.Spitter)} {spitters}");
            if (stompers > 0) facts.Add($"{Names.Of(MonsterType.Stomper)} {stompers}");
            if (elites > 0) facts.Add($"정예 {elites}");
            if (HpScale >= 1.05f) facts.Add($"적 체력 ×{HpScale:0.#}");
            return facts;
        }
    }
}

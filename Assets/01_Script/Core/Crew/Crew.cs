using System;

namespace DeepColony.Core
{
    // 작업 로봇의 수와 생산 대기열.
    public class Crew
    {
        readonly GameConfig config;
        readonly GameState state;

        internal Crew(GameConfig config, GameState state)
        {
            this.config = config;
            this.state = state;
        }

        // 웹에서 그리는 유닛이 적과 함께 끝없이 늘지 않게 막는다
        public const int MaxCrew = 200;

        public int CrewCap => Math.Min(MaxCrew, config.baseCrewCap + config.Of(BuildingType.LandingPad).crewCap * state.CountOf(BuildingType.LandingPad, true));

        /// <summary>메카에 탔거나 메카 생산에 들어간 작업 로봇 수.</summary>
        public int CrewInMechs
        {
            get
            {
                int n = 0;
                foreach (var m in state.mechs) n += config.mechs[(int)m.type].crew;
                foreach (var b in state.buildings) foreach (var t in b.queue) n += config.mechs[(int)t].crew;
                return n;
            }
        }

        public int CrewTotal => state.crew + CrewInMechs;

        // 로봇이 하나도 없으면 광물을 캐지도 격납고를 짓지도 못하므로, 한 기는 상한과 상관없이 공짜로 만든다
        bool NoWorkers => state.crew == 0 && state.crewQueue.Count == 0;

        public float WorkerCost => NoWorkers ? 0f : config.crewCost;

        public string QueueWorker()
        {
            if (state.Over) return "게임이 끝났습니다";
            if (!state.HasHq) return "본부가 부서졌습니다";
            if (state.crewQueue.Count >= config.crewQueueMax) return $"대기열은 {config.crewQueueMax}기까지입니다";
            if (!NoWorkers && CrewTotal + state.crewQueue.Count >= CrewCap) return CrewCap >= MaxCrew ? $"인구가 최대 {MaxCrew}기입니다" : $"인구 상한 {CrewCap}기 — 격납고를 지으면 {config.Of(BuildingType.LandingPad).crewCap}기 늘어납니다";
            float cost = WorkerCost;
            if (state.ore < cost) return $"광물 {Math.Ceiling(cost - state.ore)} 부족";
            state.ore -= cost;
            state.crewQueue.Add(cost);
            return null;
        }

        public void CancelWorker(int index)
        {
            if (index < 0 || index >= state.crewQueue.Count) return;
            state.ore += state.crewQueue[index];
            state.crewQueue.RemoveAt(index);
            if (index == 0) state.crewProgress = 0f;
        }

        internal void RefundCrewQueue()
        {
            while (state.crewQueue.Count > 0) CancelWorker(state.crewQueue.Count - 1);
        }

        public int CrewUsed
        {
            get
            {
                int n = 0;
                foreach (var m in state.miners) if (m.Active) n++;
                return n;
            }
        }

        /// <summary>채굴기와 건설에 묶이지 않은 작업 로봇 수. 수리하던 로봇은 바로 내주므로 여기에 든다.</summary>
        public int Spare => state.crew - CrewUsed - Builders;

        /// <summary>건설 현장에 가 있거나 가는 중인 작업 로봇 수.</summary>
        public int Builders
        {
            get
            {
                int n = 0;
                foreach (var m in state.miners) if (!m.Built && m.builder) n++;
                foreach (var b in state.buildings) if (!b.Built && b.builder) n++;
                return n;
            }
        }

        /// <summary>채굴기, 건설, 수리에 묶이지 않아 돌을 캐는 작업 로봇 수.</summary>
        public int IdleCrew => Math.Max(0, state.crew - state.crewOff - CrewUsed - Builders - state.repairs.Count);

        // 한 기가 완성된 틱에만 true
        internal bool StepQueue(float dt)
        {
            if (state.crewQueue.Count == 0) return false;
            state.crewProgress += dt;
            if (state.crewProgress < config.crewTime - 1e-3f) return false;
            state.crewProgress = 0f;
            state.crewQueue.RemoveAt(0);
            state.crew++;
            return true;
        }
    }
}

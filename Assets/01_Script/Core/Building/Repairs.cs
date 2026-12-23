using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    /// <summary>작업 로봇 한 기가 맡은 수리. building과 miner 가운데 하나만 있다.</summary>
    [Serializable]
    public class RepairJob
    {
        public Building building;
        public Miner miner;
        /// <summary>현장까지 걸어갈 남은 초.</summary>
        public float walk;
    }

    // 할 일 없는 로봇이 다친 시설을 고친다. 건설, 채굴기, 메카 탑승이 로봇을 필요로 하면 바로 내준다
    public class Repairs
    {
        const int MaxPerSite = 3;

        readonly GameConfig config;
        readonly GameState state;
        readonly Crew crew;
        readonly PowerGrid power;
        readonly Construction construction;
        readonly ResearchLab lab;

        internal Repairs(GameConfig config, GameState state, Crew crew, PowerGrid power, Construction construction, ResearchLab lab)
        {
            this.config = config;
            this.state = state;
            this.crew = crew;
            this.power = power;
            this.construction = construction;
            this.lab = lab;
        }

        internal void Step(float dt)
        {
            var jobs = state.repairs;
            // 본부가 없는데도 고치면 마지막 건물이 버텨 게임이 끝나지 않는다
            if (!state.HasHq)
            {
                jobs.Clear();
                return;
            }
            jobs.RemoveAll(j => j.building != null ? !state.buildings.Contains(j.building) || !Hurt(j.building) : !state.miners.Contains(j.miner) || !Hurt(j.miner));
            bool waiting = state.buildings.Exists(b => !b.Built && !b.builder) || state.miners.Exists(m => !m.Built && !m.builder);
            int free = state.crew - crew.CrewUsed - crew.Builders;
            while (jobs.Count > 0 && (jobs.Count > free || (waiting && crew.IdleCrew + state.crewOff == 0))) Release();
            while (!waiting && crew.IdleCrew + state.crewOff > 0 && Next() is RepairJob job)
            {
                jobs.Add(job);
                power.SettleWorkers();
            }
            float heal = config.structureRepairHps * lab.BonusOf(Research.Work) * dt;
            foreach (var j in jobs)
            {
                if (j.walk > 0f) j.walk -= dt;
                else if (j.building != null) j.building.harm = Math.Max(0f, j.building.harm - heal);
                else j.miner.harm = Math.Max(0f, j.miner.harm - heal);
            }
        }

        void Release()
        {
            state.repairs.RemoveAt(state.repairs.Count - 1);
            power.SettleWorkers();
        }

        static bool Hurt(Building b) => b.Built && b.harm > 0f;
        static bool Hurt(Miner m) => m.Built && m.harm > 0f;

        // 붙은 로봇이 적은 곳부터, 같으면 많이 부서진 곳부터
        RepairJob Next()
        {
            RepairJob best = null;
            int fewest = MaxPerSite;
            float worst = 0f;
            void Consider(int crewed, float ratio, Building b, Miner m)
            {
                if (crewed >= MaxPerSite || crewed > fewest || (crewed == fewest && ratio <= worst)) return;
                (fewest, worst) = (crewed, ratio);
                best = new RepairJob { building = b, miner = m };
            }
            foreach (var b in state.buildings)
                if (Hurt(b)) Consider(state.repairs.FindAll(j => j.building == b).Count, b.harm / lab.MaxHpOf(b), b, null);
            foreach (var m in state.miners)
                if (Hurt(m)) Consider(state.repairs.FindAll(j => j.miner == m).Count, m.harm / lab.MaxHpOf(m), null, m);
            if (best != null) best.walk = best.building != null ? construction.WalkTime(best.building.gx, best.building.gy) : construction.WalkTime(best.miner.gx, best.miner.gy);
            return best;
        }
    }
}

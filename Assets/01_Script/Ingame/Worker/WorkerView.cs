using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 작업 로봇은 인원 수만큼 보이며 GameSession이 정한 일(건설, 수리, 채굴기, 돌 캐기)을 맡아 움직인다.
    // 실제 건설·채굴 시간은 GameSession이 관리하고, 여기서는 걸어가서 드릴을 돌리는 모습만 맞춘다.
    public class WorkerView
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly WorkerRoster roster;
        readonly WorkerPaths paths;
        readonly WorkerMotion motion;
        readonly WorkerCargo cargo;
        readonly WorkerTransit transit;

        // 돌 옆에는 네 칸, 광맥 옆에는 여덟 칸뿐이라 나눠 보내고, 남는 로봇은 다음 자리로 보낸다
        const int DiggersPerRock = 3, DiggersPerVein = 6;
        readonly Dictionary<int, string> digJobs = new Dictionary<int, string>();

        bool active;

        public WorkerView(ViewStage stage, WorkerRoster roster, WorkerPaths paths, WorkerMotion motion, WorkerCargo cargo, WorkerTransit transit)
        {
            this.stage = stage;
            s = stage.Session;
            this.roster = roster;
            this.paths = paths;
            this.motion = motion;
            this.cargo = cargo;
            this.transit = transit;
        }

        /// <summary>본부 앞에 쉴 자리를 정한다. 부르지 않으면 로봇이 나오지 않는다.</summary>
        public void Open()
        {
            if (!roster.HasPrefab) return;
            active = true;
            stage.PointToCell(stage.Hq, out int x, out int y);
            var dock = new Vector2Int(x, y - ColonyMap.HqSize / 2 - 1);
            roster.Home = dock;
            int best = int.MaxValue;
            for (int j = -3; j <= 2; j++)
                for (int i = -3; i <= 2; i++)
                {
                    var p = new Vector2Int(x + i, y + j);
                    int distance = (p - dock).sqrMagnitude;
                    if (!paths.Standable(p) || distance >= best) continue;
                    best = distance;
                    roster.Home = p;
                }
            // 편집 모드 미리보기에는 한 기만 세워 둔다
            if (!Application.isPlaying) roster.Add();
        }

        public void Sync()
        {
            if (!active || !Application.isPlaying || s.Over) return;
            transit.Sync();
            AssignJobs();
            int off = s.State.crewOff;
            foreach (var bot in roster.Bots) WorkerRoster.SetOff(bot, bot.job == null && off-- > 0);
            float dt = Time.deltaTime;
            foreach (var bot in roster.Bots) motion.Step(bot, dt);
            transit.Step(dt);
        }

        /// <summary>지금 돌을 파는 로봇이 있는지.</summary>
        public bool DiggingRock => roster.Bots.Exists(b => b.servicing && b.route.Count == 0 && !b.carrying && b.job is string);

        public IEnumerable<Vector3> Positions => roster.Positions;

        // 일의 키는 현장 객체(건설, 채굴기)나 RepairJob, 또는 돌이나 광맥의 칸과 순번이다. 키가 같으면 같은 로봇이 계속 맡는다.
        List<(object key, Vector2Int site, (int w, int h) size)> Jobs()
        {
            var jobs = new List<(object, Vector2Int, (int, int))>();
            foreach (var b in s.State.buildings)
                if (!b.Built && b.builder) jobs.Add((b, new Vector2Int(b.gx, b.gy), ColonyMap.SizeOf(b.type)));
            var minerSize = (ColonyMap.MinerSize, ColonyMap.MinerSize);
            foreach (var m in s.State.miners)
                if ((!m.Built && m.builder) || m.Active) jobs.Add((m, new Vector2Int(m.gx, m.gy), minerSize));
            foreach (var r in s.State.repairs)
                jobs.Add(r.building != null ? (r, new Vector2Int(r.building.gx, r.building.gy), ColonyMap.SizeOf(r.building.type)) : (r, new Vector2Int(r.miner.gx, r.miner.gy), minerSize));
            int idle = Mathf.Min(s.Crew.IdleCrew, WorkerRoster.MaxBots);
            if (idle == 0) return jobs;
            bool rocks = s.Ore.HarvestCell >= 0;
            foreach (int cell in rocks ? s.Ore.HarvestCells() : s.Ore.BareVeins())
                for (int i = 0; i < (rocks ? DiggersPerRock : DiggersPerVein); i++)
                {
                    jobs.Add((DigJob(rocks, cell, i), new Vector2Int(cell % s.Map.GridSide, cell / s.Map.GridSide), rocks ? (1, 1) : minerSize));
                    if (--idle == 0) return jobs;
                }
            return jobs;
        }

        void AssignJobs()
        {
            int want = Mathf.Min(s.State.crew, WorkerRoster.MaxBots) - roster.Leaving;
            while (roster.Bots.Count < want) roster.Add();
            var jobs = Jobs();
            var taken = new HashSet<object>();
            foreach (var bot in roster.Bots)
                if (bot.job != null && jobs.Exists(j => Equals(j.key, bot.job))) taken.Add(bot.job);
                else bot.job = null;
            // 메카 공장으로 보낸 로봇은 이미 빠졌다. 그래도 남으면 일이 없는 로봇부터 뺀다
            for (int i = roster.Bots.Count - 1; i >= 0 && roster.Bots.Count > want; i--)
                if (roster.Bots[i].job == null) roster.Remove(i);
            while (roster.Bots.Count > want) roster.Remove(roster.Bots.Count - 1);
            foreach (var (key, site, size) in jobs)
            {
                if (taken.Contains(key)) continue;
                WorkerBot best = null;
                int bestD = int.MaxValue;
                foreach (var bot in roster.Bots)
                {
                    if (bot.job != null) continue;
                    int d = (bot.cell - site).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = bot; }
                }
                if (best == null) break;
                best.job = key;
                taken.Add(key);
            }
            foreach (var bot in roster.Bots)
            {
                var (site, size) = (roster.Home, (1, 1));
                foreach (var j in jobs)
                    if (bot.job != null && Equals(j.key, bot.job)) (site, size) = (j.site, j.size);
                if (bot.carrying)
                {
                    if (WorkerCargo.Digs(bot)) (site, size) = cargo.DropSite();
                    else cargo.Drop(bot);
                }
                if (site == bot.site && bot.planned) continue;
                bot.site = site;
                bot.siteSize = size;
                bot.planned = false;
                bot.route.Clear();
            }
        }

        string DigJob(bool rock, int cell, int slot)
        {
            int key = cell * DiggersPerVein + slot;
            if (!digJobs.TryGetValue(key, out var job)) digJobs[key] = job = (rock ? WorkerCargo.RockJob : WorkerCargo.VeinJob) + key;
            return job;
        }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 작업 로봇은 인원 수만큼 보이며 GameSession이 정한 일(건설·채굴기·돌 캐기)을 맡아 움직인다.
        // 실제 건설·채굴 시간은 GameSession이 관리하고, 여기서는 걸어가서 드릴을 돌리는 모습만 맞춘다.
        sealed class Bot
        {
            public Transform t, auger;
            public Animator animator;
            /// <summary>길을 따라 걷는 위치와, 다른 유닛을 비키느라 거기서 벗어난 거리.</summary>
            public Vector3 pos, drift;
            public readonly Queue<Vector2Int> route = new Queue<Vector2Int>();
            public Vector2Int cell, site, end;
            public (int w, int h) siteSize = (1, 1);
            public object job;
            public float nextCheck;
            public bool walking, servicing, planned, off, carrying;
            /// <summary>지금 돌을 파거나 내려놓은 시간.</summary>
            public float dig;
            public GameObject cargo;
            /// <summary>메카가 되려고 들어가는 메카 공장. inside면 벽을 지나 안으로, leaving이면 취소돼 밖으로 걷는 중이다.</summary>
            public Building bay;
            public bool inside, leaving;
            public float wait, pace = 1f;
        }

        const int MaxBots = 16;
        static readonly int WalkState = Animator.StringToHash("Base Layer.Walking");
        static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        static readonly string[] RockJobs = BuildRockJobs();

        readonly List<Bot> bots = new List<Bot>();
        GameObject botPrefab;
        Vector2Int workerHome;

        public IEnumerable<Vector3> WorkerPositions
        {
            get
            {
                foreach (var bot in bots) if (bot.t.gameObject.activeSelf) yield return bot.t.position;
                foreach (var bot in transit) yield return bot.t.position;
            }
        }

        static string[] BuildRockJobs()
        {
            var jobs = new string[MaxBots];
            for (int i = 0; i < MaxBots; i++) jobs[i] = "rock" + i;
            return jobs;
        }

        void CreateWorker()
        {
            botPrefab = Resources.Load<GameObject>("ColonyWorker");
            if (!botPrefab) return;
            PointToCell(Hq, out int x, out int y);
            var dock = new Vector2Int(x, y - ColonyMap.HqSize / 2 - 1);
            workerHome = dock;
            int best = int.MaxValue;
            for (int j = -3; j <= 2; j++)
                for (int i = -3; i <= 2; i++)
                {
                    var p = new Vector2Int(x + i, y + j);
                    int distance = (p - dock).sqrMagnitude;
                    if (!Standable(p) || distance >= best) continue;
                    best = distance;
                    workerHome = p;
                }
            // 편집 모드 미리보기에는 한 기만 세워 둔다
            if (!Application.isPlaying) AddBot();
        }

        Bot AddBot()
        {
            var bot = new Bot { cell = workerHome, site = workerHome };
            bot.t = Object.Instantiate(botPrefab, SurfaceRoot).transform;
            bot.t.name = "ColonyWorker";
            bot.animator = bot.t.GetComponent<Animator>();
            foreach (var part in bot.t.GetComponentsInChildren<Transform>())
                if (part.name == "Auger") bot.auger = part;
                else if (part.name == "CargoPack") bot.cargo = Load(part, new Vector3(0f, 0.27f, 0f), 0.85f);
            if (!Application.isPlaying)
                foreach (var clip in bot.animator.runtimeAnimatorController.animationClips)
                    if (clip.name.EndsWith("_Idle")) clip.SampleAnimation(bot.t.gameObject, 0f);
            bot.t.position = bot.pos = Cell(workerHome.x, workerHome.y);
            bot.t.rotation = Quaternion.Euler(0f, 164f, 0f);
            bots.Add(bot);
            return bot;
        }

        bool Standable(Vector2Int p) => s.Map.InGrid(p.x, p.y) && s.Map.LevelAt(p.x, p.y) == 0
            && !s.Map.IsReservedCell(p.x, p.y) && !Occupied(p.x, p.y) &&
            s.Ore.DepositAt(p.x, p.y) == Deposit.None && s.State.regions[s.Map.RegionOfCell(p.x, p.y)].claimed;

        // 일의 키는 현장 객체(건설·채굴기) 또는 "rockN"이다. 키가 같으면 같은 로봇이 계속 맡는다.
        List<(object key, Vector2Int site, (int w, int h) size)> Jobs()
        {
            var jobs = new List<(object, Vector2Int, (int, int))>();
            foreach (var b in s.State.buildings)
                if (!b.Built && b.builder) jobs.Add((b, new Vector2Int(b.gx, b.gy), ColonyMap.SizeOf(b.type)));
            var minerSize = (ColonyMap.MinerSize, ColonyMap.MinerSize);
            foreach (var m in s.State.miners)
                if ((!m.Built && m.builder) || m.Active) jobs.Add((m, new Vector2Int(m.gx, m.gy), minerSize));
            int rock = s.Ore.HarvestCell;
            if (rock >= 0)
                for (int i = 0; i < Mathf.Min(s.Crew.IdleCrew, MaxBots); i++)
                    jobs.Add((RockJobs[i], new Vector2Int(rock % s.Map.GridSide, rock / s.Map.GridSide), (1, 1)));
            return jobs;
        }

        void AssignJobs()
        {
            int want = Mathf.Min(s.State.crew, MaxBots) - Leaving;
            while (bots.Count < want) AddBot();
            var jobs = Jobs();
            var taken = new HashSet<object>();
            foreach (var bot in bots)
                if (bot.job != null && jobs.Exists(j => Equals(j.key, bot.job))) taken.Add(bot.job);
                else bot.job = null;
            // 메카 공장으로 보낸 로봇은 이미 빠졌다. 그래도 남으면 일이 없는 로봇부터 뺀다
            for (int i = bots.Count - 1; i >= 0 && bots.Count > want; i--)
                if (bots[i].job == null) RemoveBot(i);
            while (bots.Count > want) RemoveBot(bots.Count - 1);
            foreach (var (key, site, size) in jobs)
            {
                if (taken.Contains(key)) continue;
                Bot best = null;
                int bestD = int.MaxValue;
                foreach (var bot in bots)
                {
                    if (bot.job != null) continue;
                    int d = (bot.cell - site).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = bot; }
                }
                if (best == null) break;
                best.job = key;
                taken.Add(key);
            }
            foreach (var bot in bots)
            {
                var (site, size) = (workerHome, (1, 1));
                foreach (var j in jobs)
                    if (bot.job != null && Equals(j.key, bot.job)) (site, size) = (j.site, j.size);
                if (bot.carrying)
                {
                    if (Digs(bot)) (site, size) = DropSite(bot);
                    else DropCargo(bot);
                }
                if (site == bot.site && bot.planned) continue;
                bot.site = site;
                bot.siteSize = size;
                bot.planned = false;
                bot.route.Clear();
            }
        }

        void RemoveBot(int i)
        {
            Kill(bots[i].t.gameObject);
            bots.RemoveAt(i);
        }

        // 평지의 빈 칸만 지나며, 현장 바로 옆 또는 본부 앞 가장 가까운 빈 칸에서 멈춘다.
        bool BesideSite(Bot bot, Vector2Int p)
        {
            var (w, h) = bot.siteSize;
            // 메카 공장 정면 가운데에는 조립물이 놓인다
            if (bot.bay != null && p.x == bot.site.x + w / 2) return false;
            int dx = p.x - Mathf.Clamp(p.x, bot.site.x, bot.site.x + w - 1);
            int dy = p.y - Mathf.Clamp(p.y, bot.site.y, bot.site.y + h - 1);
            return Mathf.Abs(dx) + Mathf.Abs(dy) == 1;
        }

        // 평지의 빈 칸을 걸어서 가까운 순서로 훑는다
        IEnumerable<Vector2Int> Spread(Vector2Int from, Dictionary<Vector2Int, Vector2Int> previous)
        {
            var frontier = new Queue<Vector2Int>();
            frontier.Enqueue(from);
            previous[from] = from;
            while (frontier.Count > 0)
            {
                var p = frontier.Dequeue();
                yield return p;
                for (int d = 0; d < 4; d++)
                {
                    var q = p + new Vector2Int((int)Dirs.X[d], (int)Dirs.Z[d]);
                    if (previous.ContainsKey(q) || !Standable(q)) continue;
                    previous[q] = p;
                    frontier.Enqueue(q);
                }
            }
        }

        bool Parked(Bot bot, Vector2Int p) => bots.Exists(o => o != bot && o.job == null && o.planned && o.end == p);

        // 쉬는 로봇은 0.5초마다 자리를 다시 고르므로, 로봇 쪽이 아니라 본부 앞에서부터 훑어 몇 칸 만에 끝낸다
        Vector2Int RestSpot(Bot bot)
        {
            foreach (var p in Spread(workerHome, new Dictionary<Vector2Int, Vector2Int>()))
                if (Standable(p) && !Parked(bot, p)) return p;
            return workerHome;
        }

        void PlanRoute(Bot bot)
        {
            bot.route.Clear();
            bot.servicing = false;
            bot.planned = true;
            bool job = bot.job != null;
            var rest = job ? workerHome : RestSpot(bot);
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            var end = bot.cell;
            int best = int.MaxValue;
            foreach (var p in Spread(bot.cell, previous))
            {
                if (!Standable(p)) continue;
                if (job && BesideSite(bot, p) && !bots.Exists(o => o != bot && o.servicing && o.end == p))
                {
                    bot.servicing = true;
                    end = p;
                    break;
                }
                int distance = (p - rest).sqrMagnitude;
                if (distance >= best || (!job && Parked(bot, p))) continue;
                best = distance;
                end = p;
                if (!job && distance == 0) break;
            }
            bot.end = end;
            var steps = new Stack<Vector2Int>();
            for (var p = end; p != bot.cell; p = previous[p]) steps.Push(p);
            foreach (var p in steps) bot.route.Enqueue(p);
        }

        void UpdateWorker()
        {
            if (!botPrefab || !Application.isPlaying || s.Over) return;
            SyncTransit();
            AssignJobs();
            int off = s.State.crewOff;
            foreach (var bot in bots) SetOff(bot, bot.job == null && off-- > 0);
            float dt = Time.deltaTime;
            foreach (var bot in bots) StepBot(bot, dt);
            StepTransit(dt);
        }

        // 로봇은 부품마다 재질 색이 달라서 흰색을 덮지 않고 덮어쓴 색을 지워 되돌린다
        static void SetOff(Bot bot, bool off)
        {
            if (bot.off == off) return;
            bot.off = off;
            foreach (var r in bot.t.GetComponentsInChildren<Renderer>())
                if (off) SetColor(r, OffColor);
                else r.SetPropertyBlock(null);
        }

        const float BotGirth = 0.62f, BotDriftMax = 2f;

        // 로봇이 메카와 몬스터에게 길을 내주고, 지나가면 제자리로 돌아온다
        Vector3 StepAside(Bot bot, float dt)
        {
            var push = Vector3.zero;
            void Avoid(Vector3 other, float girth)
            {
                var away = bot.pos + bot.drift - other;
                away.y = 0f;
                float overlap = BotGirth + girth - away.magnitude;
                if (overlap <= 0f) return;
                // 곧장 뒤로만 밀리면 걷는 메카 앞에서 계속 떠밀려 가므로 옆으로 흘린다
                push += (away + new Vector3(away.z, 0f, -away.x)).normalized * overlap;
            }
            foreach (var m in s.State.mechs) Avoid(V(m.x, m.z), s.Config.mechs[(int)m.type].radius);
            foreach (var e in s.State.enemies)
                if (!Flies(e)) Avoid(MonsterFoot(e), MonsterGirth[(int)e.type]);
            foreach (var o in bots)
                if (o != bot) Avoid(o.pos + o.drift, BotGirth);
            foreach (var o in transit)
                if (o != bot && !o.inside && !o.leaving) Avoid(o.pos + o.drift, BotGirth);
            dt = Mathf.Min(dt, 0.05f);
            var back = bot.drift * (1f - 1.5f * dt);
            var next = Vector3.ClampMagnitude(back + push * (20f * dt), BotDriftMax);
            PointToCell(bot.pos + next, out int x, out int y);
            return Standable(new Vector2Int(x, y)) ? next : back;
        }

        void SetWalking(Bot bot, bool walking)
        {
            if (walking == bot.walking) return;
            bot.walking = walking;
            bot.animator.speed = walking ? s.Config.workerSpeed * bot.pace * 0.54f : 1f;
            bot.animator.CrossFadeInFixedTime(walking ? WalkState : IdleState, 0.13f);
        }

        void StepBot(Bot bot, float dt)
        {
            if (bot.route.Count > 0 && !Standable(bot.route.Peek()))
            {
                bot.route.Clear();
                bot.planned = false;
            }
            bool retry = bot.job != null ? !bot.servicing : bot.cell != workerHome;
            if (bot.route.Count == 0 && (!bot.planned ||
                ((retry || Occupied(bot.cell.x, bot.cell.y)) && s.State.time >= bot.nextCheck)))
            {
                PlanRoute(bot);
                bot.nextCheck = s.State.time + 0.5f;
            }
            bool moving = bot.route.Count > 0;
            var before = bot.drift;
            bot.drift = StepAside(bot, dt);
            var shift = bot.drift - before;
            bool walking = moving || shift.magnitude > 0.4f * dt;
            SetWalking(bot, walking);
            var facing = Quaternion.Euler(0, 164, 0);
            var jolt = Vector3.zero;
            if (moving)
            {
                var step = bot.route.Peek();
                var target = Cell(step.x, step.y);
                var delta = target - bot.pos;
                if (delta.sqrMagnitude > 0.0001f) facing = Quaternion.LookRotation(delta);
                bot.pos = Vector3.MoveTowards(bot.pos, target, s.Config.workerSpeed * bot.pace * dt);
                if (bot.pos == target) bot.cell = bot.route.Dequeue();
            }
            else if (bot.servicing)
            {
                var (w, h) = bot.siteSize;
                var look = AreaCenter(bot.site.x, bot.site.y, w, h) - bot.pos - bot.drift;
                look.y = 0f;
                if (look.sqrMagnitude > 0.0001f) facing = Quaternion.LookRotation(look);
                if (bot.auger && !bot.carrying) bot.auger.Rotate(Vector3.up, dt * 820f, Space.Self);
                if (Digs(bot)) jolt = Dig(bot, look, dt);
            }
            else if (walking) facing = Quaternion.LookRotation(shift);
            bot.t.position = bot.pos + bot.drift + jolt;
            bot.t.rotation = Quaternion.RotateTowards(bot.t.rotation, facing, 540f * dt);
        }
    }
}

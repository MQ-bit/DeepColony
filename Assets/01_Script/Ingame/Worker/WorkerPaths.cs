using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 작업 로봇의 길찾기
    public class WorkerPaths
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly WorkerRoster roster;

        public WorkerPaths(ViewStage stage, WorkerRoster roster)
        {
            this.stage = stage;
            s = stage.Session;
            this.roster = roster;
        }

        public bool Standable(Vector2Int p) => Walkable(p) && !stage.Occupied(p.x, p.y);

        // 둘레에 시설이 들어서도 갇히지 않게 시설과 채굴기는 지나가고, 본부와 돌은 돌아간다
        bool Walkable(Vector2Int p) => s.Map.InGrid(p.x, p.y) && s.Map.LevelAt(p.x, p.y) == 0 && !IsHq(p) &&
            (stage.Occupied(p.x, p.y) || s.Ore.DepositAt(p.x, p.y) == Deposit.None) && s.State.regions[s.Map.RegionOfCell(p.x, p.y)].claimed;

        bool IsHq(Vector2Int p) => s.Map.IsReservedCell(p.x, p.y) || s.Map.BuildingAt(p.x, p.y)?.type == BuildingType.Hq;

        // 서 있던 자리에 추가 본부가 들어서면 빠져나올 수 있게 본부 칸끼리는 지나게 둔다
        public bool CanStep(Vector2Int from, Vector2Int to) => Walkable(to) || (IsHq(from) && IsHq(to));

        // 현장 바로 옆 또는 본부 앞 가장 가까운 빈 칸에서 멈춘다.
        bool BesideSite(WorkerBot bot, Vector2Int p)
        {
            var (w, h) = bot.siteSize;
            // 메카 공장 정면 가운데에는 조립물이 놓인다
            if (bot.bay != null && p.x == bot.site.x + w / 2) return false;
            int dx = p.x - Mathf.Clamp(p.x, bot.site.x, bot.site.x + w - 1);
            int dy = p.y - Mathf.Clamp(p.y, bot.site.y, bot.site.y + h - 1);
            return Mathf.Abs(dx) + Mathf.Abs(dy) == 1;
        }

        // 평지를 걸어서 가까운 순서로 훑는다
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
                    if (previous.ContainsKey(q) || !CanStep(p, q)) continue;
                    previous[q] = p;
                    frontier.Enqueue(q);
                }
            }
        }

        bool Parked(WorkerBot bot, Vector2Int p) => roster.Bots.Exists(o => o != bot && !o.servicing && o.planned && o.end == p);

        // 쉬는 로봇은 0.5초마다 자리를 다시 고르므로, 로봇 쪽이 아니라 본부 앞에서부터 훑어 몇 칸 만에 끝낸다
        Vector2Int RestSpot(WorkerBot bot)
        {
            foreach (var p in Spread(roster.Home, new Dictionary<Vector2Int, Vector2Int>()))
                if (Standable(p) && !Parked(bot, p)) return p;
            return roster.Home;
        }

        public void Plan(WorkerBot bot)
        {
            bot.route.Clear();
            bot.servicing = false;
            bot.planned = true;
            bool job = bot.job != null;
            var rest = RestSpot(bot);
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            var end = bot.cell;
            int best = int.MaxValue;
            Vector2Int? inside = null;
            foreach (var p in Spread(bot.cell, previous))
            {
                bool free = Standable(p);
                if (job && (free || Walkable(p)) && BesideSite(bot, p) && !roster.Bots.Exists(o => o != bot && o.servicing && o.end == p))
                {
                    if (free)
                    {
                        bot.servicing = true;
                        end = p;
                        break;
                    }
                    inside ??= p;
                }
                if (!free) continue;
                int distance = (p - rest).sqrMagnitude;
                if (distance >= best || Parked(bot, p)) continue;
                best = distance;
                end = p;
                if (!job && distance == 0) break;
            }
            // 현장이 시설로 둘러싸여 빈 옆 칸이 없으면 옆 시설 칸에서라도 일한다. 메카 공장은 문이 막히면 곧장 들어간다
            if (job && !bot.servicing && bot.bay == null && inside is Vector2Int spot)
            {
                bot.servicing = true;
                end = spot;
            }
            bot.end = end;
            var steps = new Stack<Vector2Int>();
            for (var p = end; p != bot.cell; p = previous[p]) steps.Push(p);
            foreach (var p in steps) bot.route.Enqueue(p);
        }
    }
}

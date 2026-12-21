using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 작업 로봇은 현장의 가동 상태를 보여준다. 실제 생산과 건설 시간은 GameSession이 관리한다.
        Transform worker, auger;
        Animator workerAnimator;
        readonly Queue<Vector2Int> route = new Queue<Vector2Int>();
        Vector2Int workerCell, workerHome, workSite;
        float nextCheck;
        bool walking, servicing;
        static readonly int WalkState = Animator.StringToHash("Base Layer.Walking");
        static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");

        void CreateWorker()
        {
            var prefab = Resources.Load<GameObject>("ColonyWorker");
            if (!prefab) return;
            PointToCell(Hq, out int x, out int y);
            var dock = new Vector2Int(x, y - GameSession.HqSize / 2 - 1);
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
            workerCell = workerHome;
            worker = Object.Instantiate(prefab, SurfaceRoot).transform;
            worker.name = "ColonyWorker";
            workerAnimator = worker.GetComponent<Animator>();
            foreach (var part in worker.GetComponentsInChildren<Transform>())
                if (part.name == "Auger") auger = part;
            if (!Application.isPlaying)
                foreach (var clip in workerAnimator.runtimeAnimatorController.animationClips)
                    if (clip.name.EndsWith("_Idle")) clip.SampleAnimation(worker.gameObject, 0f);
            worker.position = Cell(workerHome.x, workerHome.y);
            worker.rotation = Quaternion.Euler(0f, 164f, 0f);
        }

        bool Standable(Vector2Int p) => s.InGrid(p.x, p.y) && s.LevelAt(p.x, p.y) == 0
            && !s.IsReservedCell(p.x, p.y) && !Occupied(p.x, p.y) &&
            s.DepositAt(p.x, p.y) == Deposit.None && s.State.regions[s.RegionOfCell(p.x, p.y)].claimed;

        Vector2Int? WorkTarget()
        {
            foreach (var b in s.State.buildings)
                if (!b.Built) return new Vector2Int(b.gx, b.gy);
            foreach (var m in s.State.miners)
                if (!m.Built) return new Vector2Int(m.gx, m.gy);
            int rock = s.HarvestCell;
            if (rock >= 0 && s.IdleCrew > 0) return new Vector2Int(rock % s.GridSide, rock / s.GridSide);
            foreach (var m in s.State.miners)
                if (m.Active) return new Vector2Int(m.gx, m.gy);
            return null;
        }

        (int w, int h) SiteSize()
        {
            var b = s.BuildingAt(workSite.x, workSite.y);
            if (b != null) return GameSession.SizeOf(b.type);
            return s.MinerAt(workSite.x, workSite.y) != null ? (GameSession.MinerSize, GameSession.MinerSize) : (1, 1);
        }

        // 평지의 빈 칸만 지나며, 현장 바로 옆 또는 본부 앞 가장 가까운 빈 칸에서 멈춘다.
        bool BesideSite(Vector2Int p)
        {
            var (w, h) = SiteSize();
            int dx = p.x - Mathf.Clamp(p.x, workSite.x, workSite.x + w - 1);
            int dy = p.y - Mathf.Clamp(p.y, workSite.y, workSite.y + h - 1);
            return Mathf.Abs(dx) + Mathf.Abs(dy) == 1;
        }

        void PlanWorkerRoute(Vector2Int? job)
        {
            route.Clear();
            servicing = false;
            workSite = job ?? workerHome;
            var frontier = new Queue<Vector2Int>();
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            frontier.Enqueue(workerCell);
            previous[workerCell] = workerCell;
            var end = workerCell;
            int best = int.MaxValue;
            while (frontier.Count > 0)
            {
                var p = frontier.Dequeue();
                if (Standable(p))
                {
                    if (job.HasValue && BesideSite(p))
                    {
                        servicing = true;
                        end = p;
                        break;
                    }
                    int distance = (p - workerHome).sqrMagnitude;
                    if (distance < best) { best = distance; end = p; }
                    if (!job.HasValue && distance == 0) break;
                }
                for (int d = 0; d < 4; d++)
                {
                    var q = p + new Vector2Int((int)Dirs.X[d], (int)Dirs.Z[d]);
                    if (previous.ContainsKey(q) || !Standable(q)) continue;
                    previous[q] = p;
                    frontier.Enqueue(q);
                }
            }
            var steps = new Stack<Vector2Int>();
            for (var p = end; p != workerCell; p = previous[p]) steps.Push(p);
            foreach (var p in steps) route.Enqueue(p);
        }

        void UpdateWorker()
        {
            if (!worker || !Application.isPlaying || s.Over) return;
            var job = WorkTarget();
            if (route.Count > 0 && !Standable(route.Peek()))
            {
                route.Clear();
                nextCheck = 0;
            }
            bool retry = job.HasValue ? !servicing : workerCell != workerHome;
            if (route.Count == 0 && (workSite != (job ?? workerHome) ||
                ((retry || Occupied(workerCell.x, workerCell.y)) && s.State.time >= nextCheck)))
            {
                PlanWorkerRoute(job);
                nextCheck = s.State.time + 0.5f;
            }
            bool moving = route.Count > 0;
            if (moving != walking)
            {
                walking = moving;
                workerAnimator.speed = moving ? 1.4f : 1f;
                workerAnimator.CrossFadeInFixedTime(moving ? WalkState : IdleState, 0.13f);
            }
            float dt = Time.deltaTime;
            var facing = Quaternion.Euler(0, 164, 0);
            if (moving)
            {
                var step = route.Peek();
                var target = Cell(step.x, step.y);
                var delta = target - worker.position;
                if (delta.sqrMagnitude > 0.0001f) facing = Quaternion.LookRotation(delta);
                worker.position = Vector3.MoveTowards(worker.position, target, 2.6f * dt);
                if (worker.position == target)
                {
                    workerCell = route.Dequeue();
                    if (workSite != (job ?? workerHome)) route.Clear();
                }
            }
            else if (servicing)
            {
                var (w, h) = SiteSize();
                facing = Quaternion.LookRotation(AreaCenter(workSite.x, workSite.y, w, h) - worker.position);
                if (auger) auger.Rotate(Vector3.up, dt * 820f, Space.Self);
            }
            worker.rotation = Quaternion.RotateTowards(worker.rotation, facing, 540f * dt);
        }
    }
}

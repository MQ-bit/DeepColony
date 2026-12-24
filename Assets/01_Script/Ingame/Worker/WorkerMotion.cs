using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 작업 로봇의 걸음과 비켜서기
    public class WorkerMotion
    {
        readonly GameSession s;
        readonly ViewStage stage;
        readonly WorkerRoster roster;
        readonly WorkerPaths paths;
        readonly WorkerCargo cargo;
        readonly MonsterView monsters;

        static readonly int WalkState = Animator.StringToHash("Base Layer.Walking");
        static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        const float BotGirth = 0.62f, BotDriftMax = 2f;

        public WorkerMotion(ViewStage stage, WorkerRoster roster, WorkerPaths paths, WorkerCargo cargo, MonsterView monsters)
        {
            this.stage = stage;
            s = stage.Session;
            this.roster = roster;
            this.paths = paths;
            this.cargo = cargo;
            this.monsters = monsters;
        }

        public void Step(WorkerBot bot, float dt)
        {
            if (bot.route.Count > 0 && !paths.CanStep(bot.cell, bot.route.Peek()))
            {
                bot.route.Clear();
                bot.planned = false;
            }
            bool retry = bot.job != null ? !bot.servicing : bot.cell != roster.Home;
            if (bot.route.Count == 0 && (!bot.planned ||
                ((retry || stage.Occupied(bot.cell.x, bot.cell.y)) && s.State.time >= bot.nextCheck)))
            {
                paths.Plan(bot);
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
                var target = stage.Cell(step.x, step.y);
                var delta = target - bot.pos;
                if (delta.sqrMagnitude > 0.0001f) facing = Quaternion.LookRotation(delta);
                bot.pos = Vector3.MoveTowards(bot.pos, target, s.Lab.WorkerSpeed * bot.pace * dt);
                if (bot.pos == target) bot.cell = bot.route.Dequeue();
            }
            else if (bot.servicing)
            {
                var (w, h) = bot.siteSize;
                var look = stage.AreaCenter(bot.site.x, bot.site.y, w, h) - bot.pos - bot.drift;
                look.y = 0f;
                if (look.sqrMagnitude > 0.0001f) facing = Quaternion.LookRotation(look);
                if (bot.auger && !bot.carrying) bot.auger.Rotate(Vector3.up, dt * 820f, Space.Self);
                if (WorkerCargo.Digs(bot)) jolt = cargo.Dig(bot, look, dt);
                else if (WorkerCargo.Builds(bot))
                {
                    jolt = cargo.Weld(bot, look);
                    facing *= Quaternion.Euler(jolt.magnitude * 110f, 0f, 0f);
                }
            }
            else if (walking) facing = Quaternion.LookRotation(shift);
            bot.t.position = bot.pos + bot.drift + jolt;
            bot.t.rotation = Quaternion.RotateTowards(bot.t.rotation, facing, 540f * dt);
        }

        // 로봇이 메카와 몬스터에게 길을 내주고, 지나가면 제자리로 돌아온다
        Vector3 StepAside(WorkerBot bot, float dt)
        {
            var push = Vector3.zero;
            void Avoid(Vector3 other, float girth, bool aside = true)
            {
                var away = bot.pos + bot.drift - other;
                away.y = 0f;
                float overlap = BotGirth + girth - away.magnitude;
                if (overlap <= 0f) return;
                // 똑같은 자리에 겹치면 밀 방향이 없으므로 로봇마다 다른 쪽을 고른다
                if (away.sqrMagnitude < 1e-4f) away = Quaternion.Euler(0f, bot.t.GetInstanceID() * 37f, 0f) * Vector3.forward;
                // 곧장 뒤로만 밀리면 걷는 메카 앞에서 계속 떠밀려 가므로 옆으로 흘린다. 로봇끼리 이러면 서로를 빙빙 돈다
                push += (aside ? away + new Vector3(away.z, 0f, -away.x) : away).normalized * overlap;
            }
            foreach (var m in s.State.mechs) Avoid(V(m.x, m.z), s.Config.mechs[(int)m.type].radius);
            foreach (var e in s.State.enemies)
                if (!MonsterView.Flies(e)) Avoid(monsters.FootOf(e), MonsterView.GirthOf(e));
            foreach (var o in roster.Bots)
                if (o != bot) Avoid(o.pos + o.drift, BotGirth, false);
            foreach (var o in roster.Transit)
                if (o != bot && !o.inside && !o.leaving) Avoid(o.pos + o.drift, BotGirth, false);
            dt = Mathf.Min(dt, 0.05f);
            var back = bot.drift * (1f - 1.5f * dt);
            var next = Vector3.ClampMagnitude(back + push * (20f * dt), BotDriftMax);
            stage.PointToCell(bot.pos + next, out int x, out int y);
            return paths.Standable(new Vector2Int(x, y)) ? next : back;
        }

        void SetWalking(WorkerBot bot, bool walking)
        {
            if (walking == bot.walking) return;
            bot.walking = walking;
            bot.animator.speed = walking ? s.Lab.WorkerSpeed * bot.pace * 0.54f : 1f;
            bot.animator.CrossFadeInFixedTime(walking ? WalkState : IdleState, 0.13f);
        }

        public bool WalkStraight(WorkerBot bot, Vector3 to, float dt)
        {
            SetWalking(bot, true);
            to.y = bot.pos.y;
            var delta = to - bot.pos;
            if (delta.sqrMagnitude > 0.0001f) bot.t.rotation = Quaternion.RotateTowards(bot.t.rotation, Quaternion.LookRotation(delta), 540f * dt);
            bot.pos = Vector3.MoveTowards(bot.pos, to, s.Lab.WorkerSpeed * bot.pace * dt);
            bot.t.position = bot.pos;
            return bot.pos == to;
        }
    }
}

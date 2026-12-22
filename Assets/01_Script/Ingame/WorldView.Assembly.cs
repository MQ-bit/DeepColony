using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 작업 로봇이 메카 공장으로 걸어 들어가 메카가 되어 나오는 연출.
    // 인원은 주문하는 순간 GameSession이 빼므로, 로봇이 늦게 닿아도 생산은 기다리지 않는다
    public partial class WorldView
    {
        const float RushTime = 3.5f;

        /// <summary>메카 공장마다 지난번에 본, 대기열에 묶인 인원.</summary>
        readonly Dictionary<Building, int> aboard = new Dictionary<Building, int>();
        /// <summary>메카 공장을 드나드는 중이라 다른 일을 맡지 않는 로봇.</summary>
        readonly List<Bot> transit = new List<Bot>();
        /// <summary>방금 완성돼 아직 메카 공장 안에 있는 메카와 그 메카 공장.</summary>
        readonly Dictionary<Mech, Building> launching = new Dictionary<Mech, Building>();

        int CrewIn(Building b)
        {
            int n = 0;
            foreach (var t in b.queue) n += s.Config.mechs[(int)t].crew;
            return n;
        }

        Vector3 BayCenter(Building b)
        {
            var (x, z) = s.BuildingCenter(b);
            return V(x, z);
        }

        void SyncTransit()
        {
            // 새 메카의 인원을 먼저 빼 두어야 남은 감소분이 취소나 파괴로 나온 인원이 된다
            foreach (var m in s.State.mechs)
            {
                if (mechViews.ContainsKey(m) || launching.ContainsKey(m)) continue;
                int crew = s.Config.mechs[(int)m.type].crew;
                Building home = null;
                foreach (var kv in aboard)
                    if (kv.Value >= crew && (home == null ||
                        (BayCenter(kv.Key) - V(m.x, m.z)).sqrMagnitude < (BayCenter(home) - V(m.x, m.z)).sqrMagnitude)) home = kv.Key;
                if (home == null) continue;
                aboard[home] -= crew;
                launching[m] = home;
            }
            foreach (var b in new List<Building>(aboard.Keys))
                if (!s.State.buildings.Contains(b))
                {
                    Disembark(b, aboard[b]);
                    aboard.Remove(b);
                }
            foreach (var b in s.State.buildings)
            {
                if (b.type != BuildingType.RepairBay) continue;
                int now = CrewIn(b);
                aboard.TryGetValue(b, out int before);
                aboard[b] = now;
                if (now > before) Embark(b, now - before);
                else if (now < before) Disembark(b, before - now);
            }
        }

        // 건설과 채굴기를 맡은 로봇은 두고, 노는 로봇 중 가까운 쪽부터 보낸다
        void Embark(Building b, int count)
        {
            for (; count > 0; count--)
            {
                Bot best = null;
                float bestD = float.MaxValue;
                foreach (var bot in bots)
                {
                    float d = (bot.pos - BayCenter(b)).sqrMagnitude + (bot.job == null || bot.job is string ? 0f : 1e6f);
                    if (d < bestD) { bestD = d; best = bot; }
                }
                if (best == null) return;
                bots.Remove(best);
                transit.Add(best);
                if (best.carrying) DropCargo(best);
                SetOff(best, false);
                best.bay = b;
                best.job = b;
                best.site = new Vector2Int(b.gx, b.gy);
                // 아랫줄만 현장으로 잡아 화면에 보이는 정면으로 들어가게 한다
                best.siteSize = (GameSession.SizeOf(b.type).w, 1);
                best.planned = best.servicing = best.inside = best.leaving = false;
                best.wait = 0f;
                best.route.Clear();
            }
        }

        // 아직 들어가지 않은 로봇은 그 자리에서 돌아서고, 이미 들어간 로봇은 문 앞으로 걸어 나온다
        void Disembark(Building b, int count)
        {
            for (int i = transit.Count - 1; i >= 0 && count > 0; i--)
            {
                var bot = transit[i];
                if (bot.bay != b || bot.inside || bot.leaving) continue;
                transit.RemoveAt(i);
                Release(bot);
                count--;
            }
            int room = Mathf.Min(s.State.crew, MaxBots) - bots.Count - Leaving;
            for (int i = 0; i < Mathf.Min(count, room); i++)
            {
                var bot = AddBot();
                bots.Remove(bot);
                transit.Add(bot);
                bot.leaving = true;
                bot.end = DoorCell(b, i);
                bot.t.position = bot.pos = BayCenter(b);
            }
        }

        void Release(Bot bot)
        {
            bot.pace = 1f;
            bot.walking = false;
            bot.bay = null;
            bot.job = null;
            bot.leaving = bot.planned = bot.servicing = false;
            bot.route.Clear();
            bots.Add(bot);
        }

        int Leaving
        {
            get
            {
                int n = 0;
                foreach (var bot in transit) if (bot.leaving) n++;
                return n;
            }
        }

        Vector2Int DoorCell(Building b, int nth)
        {
            var door = new Vector2Int(b.gx + nth % 2 * (GameSession.SizeOf(b.type).w - 1), b.gy - 1);
            var best = workerHome;
            int bestD = int.MaxValue;
            for (int j = -4; j <= 4; j++)
                for (int i = -4; i <= 4; i++)
                {
                    var p = door + new Vector2Int(i, j);
                    int d = i * i + j * j;
                    if (d >= bestD || !Standable(p)) continue;
                    bestD = d;
                    best = p;
                }
            return best;
        }

        void StepTransit(float dt)
        {
            for (int i = transit.Count - 1; i >= 0; i--)
            {
                var bot = transit[i];
                if (bot.leaving)
                {
                    if (!WalkStraight(bot, Cell(bot.end.x, bot.end.y), dt)) continue;
                    bot.cell = bot.end;
                    transit.RemoveAt(i);
                    Release(bot);
                    continue;
                }
                if (!bot.inside)
                {
                    int left = bot.route.Count;
                    StepBot(bot, dt);
                    // 메카가 먼저 완성되면 합체로 보이지 않으므로 멀수록 빨리 뛰어 RushTime 안에 닿게 한다
                    if (bot.route.Count > left)
                    {
                        bot.pace = Mathf.Clamp(bot.route.Count * s.Config.cellSize / (s.Config.workerSpeed * RushTime), 1f, 3f);
                        bot.walking = false;
                    }
                    if (bot.route.Count > 0 || !bot.planned) continue;
                    // 정면이 막혔으면 옆과 뒤도 찾아보고, 거기도 막혔으면 잠깐 기다렸다가 곧장 들어간다
                    if (!bot.servicing && bot.siteSize.h == 1)
                    {
                        bot.siteSize = GameSession.SizeOf(bot.bay.type);
                        bot.planned = false;
                        continue;
                    }
                    bot.wait += dt;
                    if (!bot.servicing && bot.wait < 2f) continue;
                    bot.inside = true;
                    bot.pos += bot.drift;
                    bot.drift = Vector3.zero;
                }
                if (!WalkStraight(bot, BayCenter(bot.bay), dt)) continue;
                Kill(bot.t.gameObject);
                transit.RemoveAt(i);
            }
        }

        bool WalkStraight(Bot bot, Vector3 to, float dt)
        {
            SetWalking(bot, true);
            to.y = bot.pos.y;
            var delta = to - bot.pos;
            if (delta.sqrMagnitude > 0.0001f) bot.t.rotation = Quaternion.RotateTowards(bot.t.rotation, Quaternion.LookRotation(delta), 540f * dt);
            bot.pos = Vector3.MoveTowards(bot.pos, to, s.Config.workerSpeed * bot.pace * dt);
            bot.t.position = bot.pos;
            return bot.pos == to;
        }

        // 메카는 이미 메카 공장 옆에 서 있다. 화면에서만 안쪽에서 출발시켜 걸어 나오게 한다
        void Launch(Mech m, MechView v)
        {
            if (!launching.TryGetValue(m, out var bay)) return;
            launching.Remove(m);
            v.last = BayCenter(bay);
            v.emerging = true;
            var door = Vector3.Lerp(v.last, V(m.x, m.z), 0.6f) + Vector3.up * 1.2f;
            Blow(glow, door, Vector3.zero, 7f, 0.5f, WeldColor);
            Blow(glow, door, Vector3.zero, 4f, 0.7f, FlashColor);
            Sparks(door, 16, 7f, FlashColor);
            for (int i = 0; i < 6; i++) Blow(smoke, door + Vector3.down, Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 2f, 1.6f, 1.1f, SteamColor);
        }
    }
}

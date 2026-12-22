using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 채광과 운반 연출. 광물은 GameSession이 캐는 즉시 더하므로, 여기서 늦거나 빨라도 수입은 달라지지 않는다
    public partial class WorldView
    {
        static readonly Color StoneChip = new Color(0.8f, 0.74f, 0.62f);
        static readonly Color OreChip = new Color(1f, 0.74f, 0.2f);
        static readonly Color ChargeColor = new Color(0.35f, 0.8f, 1f);
        const float DigTime = 4f, UnloadTime = 0.6f, ChargeTime = 1.4f;
        static readonly Color PitColor = new Color(0.36f, 0.17f, 0.11f), PitDeepColor = new Color(0.15f, 0.07f, 0.05f);

        readonly Dictionary<Miner, GameObject> spoilObjs = new Dictionary<Miner, GameObject>();
        readonly Dictionary<Miner, float> crystalSeen = new Dictionary<Miner, float>();
        readonly List<GameObject> pitObjs = new List<GameObject>();

        static bool Every(float period, float offset) => Mathf.Repeat(Time.time + offset, period) < Time.deltaTime;

        // 로봇 등에 얹는 돌무더기. 미터 단위로 놓이게 부모의 배율을 지운다
        GameObject Load(Transform parent, Vector3 offset, float width)
        {
            var pile = new GameObject("Load").transform;
            pile.SetParent(parent, false);
            pile.localScale = Vector3.one / Mathf.Max(0.001f, parent.lossyScale.x);
            pile.localPosition = offset * pile.localScale.x;
            for (int i = 0; i < 3; i++)
            {
                var stone = Rock(art.rocksLarge, Vector3.zero, width * (i == 0 ? 0.75f : 0.55f), 11 + i * 37);
                if (stone == null) continue;
                stone.transform.SetParent(pile, false);
                stone.transform.localPosition += i == 0 ? Vector3.zero : new Vector3((i == 1 ? 0.3f : -0.3f) * width, 0f, (i == 1 ? 0.12f : -0.1f) * width);
            }
            pile.gameObject.SetActive(false);
            return pile.gameObject;
        }

        // 공 하나로는 먼지가 아니라 구슬로 보여서 작은 덩어리 여럿으로 피운다
        void Puff(Vector3 at, float size)
        {
            for (int i = 0; i < 4; i++)
                Spawn(FxKind.Flash, at + Random.insideUnitSphere * size * 0.6f, Random.Range(0.35f, 0.65f), size * Random.Range(0.35f, 0.6f), DustColor);
        }

        void Toss(Vector3 from, Vector3 to, int count, Color color)
        {
            for (int i = 0; i < count; i++)
                Shoot(FxKind.Ore, from, to + Random.insideUnitSphere * 0.25f, Random.Range(4f, 6f), null, color, Random.Range(0.22f, 0.34f));
        }

        // 돌을 캐는 로봇과 채굴기를 맡은 로봇이 캔 것을 나른다
        static bool Digs(Bot bot) => bot.job is string || (bot.job is Miner m && m.Built);

        static (Color chip, Color tint) OreOf(Bot bot) =>
            !(bot.job is Miner m) ? (StoneChip, StoneTint) : m.crystal ? (CrystalColor, CrystalTint) : (OreChip, OreTint);

        // 본부 정면에서만 받는다. 아무 벽이나 받으면 바로 옆 돌은 나르는 모습 없이 던져 넣게 된다
        (Vector2Int site, (int w, int h) size) HqSite()
        {
            PointToCell(Hq, out int x, out int y);
            return (new Vector2Int(x - ColonyMap.HqSize / 2, y - ColonyMap.HqSize / 2), (ColonyMap.HqSize, 1));
        }

        Building DepotOf(Bot bot) => bot.job is Miner m ? s.Mining.DepotFor(m) : null;

        (Vector2Int site, (int w, int h) size) DropSite(Bot bot) =>
            DepotOf(bot) is Building d ? (new Vector2Int(d.gx, d.gy), ColonyMap.SizeOf(d.type)) : HqSite();

        // 다른 일을 맡으면 들고 있던 돌은 내려놓는다
        void DropCargo(Bot bot)
        {
            bot.carrying = false;
            bot.dig = 0f;
            bot.cargo.SetActive(false);
            Sparks(bot.cargo.transform.position, 4, 2.5f, StoneChip);
        }

        /// <summary>돌이나 광석을 파서 등에 싣거나, 본부 앞이나 채굴 가속기에서 내려놓는다. 가속기에서는 충전도 한다. 몸이 떨리는 만큼을 돌려준다.</summary>
        Vector3 Dig(Bot bot, Vector3 look, float dt)
        {
            var (chip, tint) = OreOf(bot);
            bot.dig += dt;
            var pack = bot.cargo.transform.position;
            if (bot.carrying)
            {
                bool charging = DepotOf(bot) != null;
                if (charging && Every(0.15f, bot.t.GetInstanceID() * 0.07f)) Sparks(pack, 2, 2.5f, ChargeColor);
                if (bot.dig < (charging ? ChargeTime : UnloadTime)) return Vector3.zero;
                bot.dig = 0f;
                bot.carrying = false;
                bot.cargo.SetActive(false);
                Toss(pack, bot.t.position + look.normalized * 2.2f + Vector3.up, 3, chip);
                return Vector3.zero;
            }
            Chip(bot.auger ? bot.auger.position : pack, look, chip, bot.t.GetInstanceID() * 0.07f);
            if (bot.dig >= DigTime)
            {
                bot.dig = 0f;
                bot.carrying = true;
                if (art.depositMaterial != null)
                    foreach (var r in bot.cargo.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = Recolored(art.depositMaterial, tint);
                bot.cargo.SetActive(true);
                Toss(bot.t.position + look + Vector3.up * 0.6f, pack, 3, chip);
            }
            return look.normalized * (0.03f * Mathf.Sin(Time.time * 42f));
        }

        // 드릴 끝에서 튀는 파편과 먼지
        void Chip(Vector3 tip, Vector3 look, Color color, float offset)
        {
            tip += look.normalized * 0.3f;
            if (Every(0.2f, offset)) Sparks(tip, 3, 4.5f, color);
            if (Every(0.45f, offset)) Puff(tip, 0.6f);
        }

        Transform Rubble(string name, Vector3 at)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(SurfaceRoot, false);
            holder.position = at;
            return holder;
        }

        void AddRock(Transform holder, Vector3 offset, float size, int hash)
        {
            var stone = Rock(art.rocksSmall, holder.position + offset, size, hash);
            if (stone != null) stone.transform.SetParent(holder, true);
        }

        // 파낸 흙은 채굴기 앞 모서리에 쌓여 캔 만큼 커진다
        GameObject CreateSpoil(Miner m)
        {
            var holder = Rubble("Spoil", AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) + V(-1.95f, -1.95f));
            AddRock(holder, Vector3.zero, 1.3f, m.id * 7);
            AddRock(holder, V(0.75f, -0.2f), 0.8f, m.id * 7 + 3);
            AddRock(holder, V(-0.3f, 0.7f), 0.7f, m.id * 7 + 5);
            return holder.gameObject;
        }

        void SyncPits()
        {
            var pits = s.State.pits;
            for (int i = 0; i < pits.Count; i++)
            {
                int gx = pits[i] % s.Map.GridSide, gy = pits[i] / s.Map.GridSide;
                if (i == pitObjs.Count) pitObjs.Add(CreatePit(gx, gy));
                pitObjs[i].SetActive(!Occupied(gx, gy) && !Occupied(gx + 1, gy) && !Occupied(gx, gy + 1) && !Occupied(gx + 1, gy + 1));
            }
        }

        GameObject CreatePit(int gx, int gy)
        {
            var holder = Rubble("Pit", AreaCenter(gx, gy, ColonyMap.MinerSize, ColonyMap.MinerSize));
            Kill(Prim(PrimitiveType.Cylinder, holder, holder.position + Vector3.up * 0.02f, new Vector3(3.6f, 0.01f, 3.6f), PitColor).GetComponent<Collider>());
            Kill(Prim(PrimitiveType.Cylinder, holder, holder.position + Vector3.up * 0.035f, new Vector3(2.3f, 0.01f, 2.3f), PitDeepColor).GetComponent<Collider>());
            for (int i = 0; i < 11; i++)
            {
                int h = Hash(gx * 13 + i, gy * 7 + i);
                float a = (i + h % 10 * 0.05f) / 11f * Mathf.PI * 2f, r = 1.75f + h % 7 * 0.05f;
                AddRock(holder, V(Mathf.Cos(a) * r, Mathf.Sin(a) * r), 0.5f + h % 5 * 0.1f, h);
            }
            if (Application.isPlaying)
            {
                for (int i = 0; i < 5; i++) Puff(holder.position + V(Random.Range(-1.4f, 1.4f), Random.Range(-1.4f, 1.4f)) + Vector3.up * 0.2f, 0.8f);
                Sparks(holder.position + Vector3.up * 0.4f, 14, 6f, DustColor);
            }
            return holder.gameObject;
        }

        // 드릴 머리가 돌면서 내리찍는다. 캘수록, 강화하면 더 깊이 들어간다
        void DrillOre(Miner m, GameObject go)
        {
            if (!m.Active || !Application.isPlaying) return;
            var head = go.transform.Find("drill_structure(Clone)/drill_module");
            if (head != null)
            {
                head.Rotate(Vector3.up, 260f * Time.deltaTime, Space.World);
                // 1은 drill_structure 프리팹에서 드릴 머리가 달린 높이다
                float depth = 0.1f + 0.3f * s.Ore.DugOf(m) + (m.level > 1 ? 0.25f : 0f);
                head.localPosition = new Vector3(0f, 1f - depth + 0.08f * Mathf.Sin(Time.time * 6f + m.id), 0f);
            }
            var foot = go.transform.position + Vector3.up * 0.3f;
            var side = Quaternion.Euler(0f, Time.time * 200f, 0f) * Vector3.forward;
            Chip(foot + side * 1.7f, side, m.crystal ? CrystalColor : OreChip, m.id * 0.13f);
            if (m.level > 1 && Every(0.5f, m.id * 0.31f)) Sparks(foot - side * 1.7f, 4, 5f, CrystalColor);
            // 진행도가 되감기면 결정을 하나 찾은 것이다
            if (crystalSeen.TryGetValue(m, out float last) && m.crystalProgress < last)
            {
                var toHq = (Hq - foot).normalized;
                Toss(foot + Vector3.up * 1.5f, foot + toHq * 3.6f, 3, CrystalColor);
                Spawn(FxKind.Flash, foot + Vector3.up * 1.5f, 0.3f, 1.4f, CrystalColor);
            }
            crystalSeen[m] = m.crystalProgress;
        }
    }
}

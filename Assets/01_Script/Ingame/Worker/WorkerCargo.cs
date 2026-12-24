using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 채광과 운반 연출. 광물은 GameSession이 캐는 즉시 더하므로, 여기서 늦거나 빨라도 수입은 달라지지 않는다
    public class WorkerCargo
    {
        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;

        public const string RockJob = "rock", VeinJob = "vein";
        const float DigTime = 4f, UnloadTime = 0.6f;

        public WorkerCargo(ViewStage stage, FxPool fx, Bursts bursts)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.bursts = bursts;
        }

        // 로봇 등에 얹는 돌무더기. 미터 단위로 놓이게 부모의 배율을 지운다
        public GameObject Load(Transform parent, Vector3 offset, float width)
        {
            var pile = new GameObject("Load").transform;
            pile.SetParent(parent, false);
            pile.localScale = Vector3.one / Mathf.Max(0.001f, parent.lossyScale.x);
            pile.localPosition = offset * pile.localScale.x;
            for (int i = 0; i < 3; i++)
            {
                var stone = stage.Rock(art.rocksLarge, Vector3.zero, width * (i == 0 ? 0.75f : 0.55f), 11 + i * 37);
                if (stone == null) continue;
                stone.transform.SetParent(pile, false);
                stone.transform.localPosition += i == 0 ? Vector3.zero : new Vector3((i == 1 ? 0.3f : -0.3f) * width, 0f, (i == 1 ? 0.12f : -0.1f) * width);
            }
            pile.gameObject.SetActive(false);
            return pile.gameObject;
        }

        // 돌을 캐는 로봇과 채굴기를 맡은 로봇이 캔 것을 나른다
        public static bool Digs(WorkerBot bot) => bot.job is string || (bot.job is Miner m && m.Built);

        /// <summary>현장에 닿아 짓고 있는 로봇.</summary>
        public static bool Builds(WorkerBot bot) =>
            bot.job is Miner m ? !m.Built && m.builder && m.walk <= 0f : bot.job is Building b && !b.Built && b.builder && b.walk <= 0f;

        /// <summary>드릴 끝으로 현장을 지진다. 두 박자 지지고 한 박자 쉬며, 몸이 앞으로 쏠리는 만큼을 돌려준다.</summary>
        public Vector3 Weld(WorkerBot bot, Vector3 look)
        {
            float seed = bot.t.GetInstanceID() * 0.07f;
            if (Mathf.Repeat(Time.time + seed, 1.5f) > 1f) return Vector3.zero;
            var ahead = look.normalized;
            var tip = (bot.auger ? bot.auger.position : bot.t.position + Vector3.up * 0.6f) + ahead * 0.5f;
            if (Every(0.12f, seed)) fx.Sparks(tip, 2, 4f, FlashColor);
            if (Every(0.36f, seed)) fx.Spawn(FxKind.Flash, tip, 0.12f, 0.9f, WeldColor);
            if (Every(0.9f, seed)) bursts.Puff(bot.t.position + Vector3.up * 0.2f, 0.7f);
            return ahead * (0.06f + 0.06f * Mathf.Sin(Time.time * 18f));
        }

        static (Color chip, Color tint) OreOf(WorkerBot bot) =>
            bot.job is string dig && dig.StartsWith(VeinJob) ? (OreChip, OreTint) : !(bot.job is Miner m) ? (StoneChip, StoneTint) : m.crystal && m.level > 1 ? (CrystalColor, CrystalTint) : (OreChip, OreTint);

        // 본부 정면에서만 받는다. 아무 벽이나 받으면 바로 옆 돌은 나르는 모습 없이 던져 넣게 된다
        public (Vector2Int site, (int w, int h) size) DropSite()
        {
            stage.PointToCell(stage.Hq, out int x, out int y);
            return (new Vector2Int(x - ColonyMap.HqSize / 2, y - ColonyMap.HqSize / 2), (ColonyMap.HqSize, 1));
        }

        // 다른 일을 맡으면 들고 있던 돌은 내려놓는다
        public void Drop(WorkerBot bot)
        {
            bot.carrying = false;
            bot.dig = 0f;
            bot.cargo.SetActive(false);
            fx.Sparks(bot.cargo.transform.position, 4, 2.5f, StoneChip);
        }

        /// <summary>돌이나 광석을 파서 등에 싣거나, 본부 앞에서 내려놓는다. 몸이 떨리는 만큼을 돌려준다.</summary>
        public Vector3 Dig(WorkerBot bot, Vector3 look, float dt)
        {
            var (chip, tint) = OreOf(bot);
            bot.dig += dt;
            var pack = bot.cargo.transform.position;
            if (bot.carrying)
            {
                if (bot.dig < UnloadTime) return Vector3.zero;
                bot.dig = 0f;
                bot.carrying = false;
                bot.cargo.SetActive(false);
                bursts.Toss(pack, bot.t.position + look.normalized * 2.2f + Vector3.up, 3, chip);
                return Vector3.zero;
            }
            bursts.Chip(bot.auger ? bot.auger.position : pack, look, chip, bot.t.GetInstanceID() * 0.07f);
            if (bot.dig >= DigTime)
            {
                bot.dig = 0f;
                bot.carrying = true;
                if (art.depositMaterial != null)
                    foreach (var r in bot.cargo.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = Recolored(art.depositMaterial, tint);
                bot.cargo.SetActive(true);
                bursts.Toss(bot.t.position + look + Vector3.up * 0.6f, pack, 3, chip);
            }
            return look.normalized * (0.03f * Mathf.Sin(Time.time * 42f));
        }
    }
}

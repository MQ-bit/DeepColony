using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 오른쪽 위에 늘 떠 있는 채굴 등급과 업그레이드
    public class UpgradePanel : HudPanel
    {
        static readonly Research[] All = (Research[])Enum.GetValues(typeof(Research));

        const long HoldDelayMs = 400, HoldRepeatMs = 120;

        Research? cheapest;
        bool folded;

        public UpgradePanel(GameHud hud) : base(hud) => Build(hud.Root.Q("upgrades"));

        // 살 수 있는 것이 모두 빛나면 눈에 띄지 않아서 가장 싼 하나만 강조한다
        public override void Refresh()
        {
            cheapest = null;
            foreach (var r in All)
                if (CanBuy(r) && (cheapest == null || S.Lab.CostOf(r) < S.Lab.CostOf(cheapest.Value))) cheapest = r;
            base.Refresh();
        }

        void Build(VisualElement panel)
        {
            var rank = Slot(panel, "upgrade rank", () => folded = !folded);
            Gauge(rank, "upgrade-fill", () => St.totalOreMined / S.Lab.NextRankOre);
            Text(rank, "upgrade-name rank-title", () => $"채굴 등급 {St.mineRank}");
            Text(rank, "upgrade-effect", () => Times(S.Lab.RankBonus));
            Icon(rank, "arrow");
            Bind(() => rank.EnableInClassList("folded", folded));
            Tip(rank, () => $"지금까지 캔 광물 {Num(St.totalOreMined)} / {Num(S.Lab.NextRankOre)}\n다 채우면 등급이 올라 얻는 광물이 ×{C.rankBonus} 늘어납니다\n<color=#a3adc8>누르면 목록을 {(folded ? "펼칩니다" : "접습니다")}</color>");

            var list = Box(panel, "upgrade-list");
            Bind(() => Show(list, !folded));
            // 등급이 올라 줄이 늘어도 제조 버튼이 밀리지 않게 목록보다 위에 둔다
            CraftRow(list);
            foreach (var r in All) Row(list, r);

            var next = Text(panel, "upgrade-next", () => folded && St.HasHq ? $"살 수 있는 업그레이드 {Array.FindAll(All, CanBuy).Length}개" : NextText());
            Bind(() => Show(next, next.text != ""));
        }

        void Row(VisualElement panel, Research r)
        {
            Button b = null;
            b = Slot(panel, "upgrade", () => Buy(r, b), () => St.HasHq && !S.Over);
            Gauge(b, "upgrade-fill", () => Saved(r));
            Text(b, "upgrade-name", () => $"{Names.Of(r)} <color=#a3adc8>{S.Lab.LevelOf(r)}</color>");
            Price(b, "ore", () => S.Lab.CostOf(r), () => St.ore < S.Lab.CostOf(r));
            Price(b, "crystal", () => S.Lab.CrystalsOf(r), () => St.crystals < S.Lab.CrystalsOf(r));
            Bind(() => b.EnableInClassList("affordable", CanBuy(r)));
            Bind(() => b.EnableInClassList("ready", cheapest == r));
            Bind(() => Show(b, S.Lab.IsOpen(r)));
            Tip(b, () => $"<color=#62e67c>{Times(S.Lab.BonusOf(r))} → {Times(S.Lab.BonusOf(r) * S.Lab.StepOf(r))}</color>\n{About(r)}");
        }

        void Buy(Research r, VisualElement row)
        {
            string err = S.Lab.BuyResearch(r);
            Do(err);
            if (err == null) Pulse(row);
        }

        void CraftRow(VisualElement panel)
        {
            Button b = null;
            bool held = false;
            b = Slot(panel, "upgrade", () =>
            {
                // 누르고 있다가 뗀 클릭으로 한 번 더 사지 않는다
                if (!held) Craft(b);
            }, () => St.HasHq && !S.Over);
            Text(b, "upgrade-name", () => $"결정 {C.crystalCraftCount}개 제조");
            Price(b, "ore", () => S.Lab.CrystalCraftCost, () => St.ore < S.Lab.CrystalCraftCost);
            Tip(b, () => $"광물을 결정으로 바꿉니다. 할 때마다 가격이 {100f * (C.crystalCraftMul - 1f):0}% 오릅니다\n누르고 있으면 계속 제조합니다");

            IVisualElementScheduledItem repeat = null;
            repeat = b.schedule.Execute(() =>
            {
                if (Game.Paused || St.ore < S.Lab.CrystalCraftCost) { repeat.Pause(); return; }
                held = true;
                Craft(b);
                SoundManager.Play(Sfx.Click);
                hud.Refresh();
            }).Every(HoldRepeatMs);
            repeat.Pause();
            // Button이 누름 이벤트를 먼저 가로채므로 내려가는 단계에서 받는다
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                held = false;
                if (e.button == 0) repeat.ExecuteLater(HoldDelayMs);
            }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(_ => repeat.Pause(), TrickleDown.TrickleDown);
            b.RegisterCallback<PointerLeaveEvent>(_ => repeat.Pause());
            b.RegisterCallback<PointerCaptureOutEvent>(_ => repeat.Pause());
        }

        void Craft(VisualElement row)
        {
            string err = S.Lab.CraftCrystals();
            Do(err);
            if (err == null) Pulse(row);
        }

        bool CanBuy(Research r) => St.HasHq && !S.Over && S.Lab.IsOpen(r) && Saved(r) >= 1f;

        // 광물과 결정 가운데 덜 모인 쪽
        float Saved(Research r)
        {
            int crystals = S.Lab.CrystalsOf(r);
            return Mathf.Min(St.ore / S.Lab.CostOf(r), crystals > 0 ? (float)St.crystals / crystals : 1f);
        }

        string NextText()
        {
            if (!St.HasHq) return "<color=#ff5544>본부가 없어 살 수 없습니다</color>";
            foreach (var r in All)
                if (!S.Lab.IsOpen(r)) return $"채굴 등급 {C.researchRank[(int)r]}에 열림: {Names.Of(r)}";
            return "";
        }

        string About(Research r) => r switch
        {
            Research.Mining => "같은 자리에서 광물을 더 많이 얻습니다",
            Research.Turret => $"기관포와 본부 포가 강해집니다. 지금 기관포 초당 {S.Lab.GunDps(1):0.#} 피해",
            Research.Mech => "모든 메카의 체력과 피해가 늘어납니다",
            Research.Armor => $"본부, 시설, 채굴기의 체력이 늘어납니다. 지금 본부 {S.Lab.HqMaxHp:0}",
            Research.Work => "로봇이 돌을 더 빨리 캐고 건물을 더 빨리 짓습니다",
            Research.Solar => $"태양광 전력이 늘어납니다(반올림). 지금 한 대에 낮 +{S.Power.SolarPower(1, false)} · 밤 +{S.Power.SolarPower(1, true)}",
            Research.Barrage => $"긴급 사격이 강해집니다. 지금 피해 {S.Lab.EmergencyDamage:0}",
            _ => $"침공을 막아 내면 받는 광물이 늘어납니다. 지금 +{S.WaveReward:N0}"
        };
    }
}

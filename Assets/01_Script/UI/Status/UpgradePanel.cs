using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 오른쪽 위에 늘 떠 있는 채굴 등급과 업그레이드
    public class UpgradePanel : HudPanel
    {
        // 유닛 업그레이드는 UnitPanel에 있다
        static readonly Research[] All = Array.FindAll((Research[])Enum.GetValues(typeof(Research)), r => r != Research.Mech && r != Research.Work);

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
            Tip(rank, () => $"지금까지 캔 광물 {Num(St.totalOreMined)} / {Num(S.Lab.NextRankOre)}\n다 채우면 등급이 올라 얻는 광물이 ×{C.rankBonus} 늘어납니다\n<color=#a3adc8>누르면 목록을 {(folded ? "펼칩니다" : "접습니다")}</color>", panel);

            var list = Box(panel, "upgrade-list");
            Bind(() => Show(list, !folded));
            foreach (var r in All) Row(list, r, panel);

            var next = Text(panel, "upgrade-next", () => folded && St.HasHq ? $"살 수 있는 업그레이드 {Array.FindAll(All, CanBuy).Length}개" : NextText());
            Bind(() => Show(next, next.text != ""));
        }

        void Row(VisualElement list, Research r, VisualElement panel)
        {
            var b = UpgradeRow(list, () => $"{Names.Of(r)} <color=#a3adc8>{S.Lab.LevelOf(r)}</color>", () => S.Lab.CostOf(r), () => S.Lab.CrystalsOf(r), () => S.Lab.BuyResearch(r));
            Bind(() => b.EnableInClassList("ready", cheapest == r));
            Bind(() => Show(b, S.Lab.IsOpen(r)));
            Tip(b, () => $"<color=#9ade4f>{Times(S.Lab.BonusOf(r))} → {Times(S.Lab.BonusOf(r) * S.Lab.StepOf(r))}</color>\n{About(r)}", panel);
        }

        bool CanBuy(Research r) => St.HasHq && !S.Over && S.Lab.IsOpen(r) && Saved(S.Lab.CostOf(r), S.Lab.CrystalsOf(r)) >= 1f;

        string NextText()
        {
            if (!St.HasHq) return "<color=#ff5544>본부가 없어 살 수 없습니다</color>";
            foreach (Research r in Enum.GetValues(typeof(Research)))
                if (!S.Lab.IsOpen(r)) return $"채굴 등급 {C.researchRank[(int)r]}에 열림: {Names.Of(r)}";
            return "";
        }

        string About(Research r) => r switch
        {
            Research.Mining => "같은 자리에서 광물을 더 많이 얻습니다",
            Research.Turret => $"기관포, 박격포, 레이저포, 본부 포가 강해집니다. 지금 기관포 초당 {S.Lab.GunDps(1):0.#} 피해",
            Research.Armor => $"본부, 시설, 채굴기의 체력이 늘어납니다. 지금 본부 {S.Lab.HqMaxHp:0}",
            Research.Solar => $"태양광 전력이 늘어납니다(반올림). 지금 한 대에 낮 +{S.Power.SolarPower(1, false)} · 밤 +{S.Power.SolarPower(1, true)}",
            Research.Barrage => $"긴급 사격이 강해집니다. 지금 피해 {S.Lab.EmergencyDamage:0}",
            _ => $"침공을 막아 내면 받는 광물이 늘어납니다. 지금 +{S.WaveReward:N0}"
        };
    }
}

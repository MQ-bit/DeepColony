using System;
using System.Collections.Generic;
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

        const long GlowMs = 3000;

        readonly Dictionary<Research, VisualElement> rows = new Dictionary<Research, VisualElement>();
        VisualElement rank;
        Research? cheapest;
        bool folded;
        GameSession seen;
        int shownRank;

        public UpgradePanel(GameHud hud) : base(hud) => Build(hud.Root.Q("upgrades"));

        // 살 수 있는 것이 모두 빛나면 눈에 띄지 않아서 가장 싼 하나만 강조한다
        public override void Refresh()
        {
            cheapest = null;
            foreach (var r in All)
                if (CanBuy(r) && (cheapest == null || S.Lab.CostOf(r) < S.Lab.CostOf(cheapest.Value))) cheapest = r;
            base.Refresh();
            if (seen == S && St.mineRank > shownRank) AnnounceRank();
            seen = S;
            shownRank = St.mineRank;
        }

        void AnnounceRank()
        {
            var facts = new List<string> { $"광물 {Times(S.Lab.RankBonus)}" };
            Glow(rank);
            foreach (Research r in Enum.GetValues(typeof(Research)))
            {
                if (C.researchRank[(int)r] <= shownRank || C.researchRank[(int)r] > St.mineRank) continue;
                facts.Add($"새 업그레이드: {Names.Of(r)}");
                if (rows.TryGetValue(r, out var row)) Glow(row);
            }
            hud.Toast(new Notice(NoticeKind.Boost, $"채굴 등급 {St.mineRank} 달성!", facts.ToArray()));
        }

        static void Glow(VisualElement e)
        {
            e.AddToClassList("glow");
            Pulse(e);
            e.schedule.Execute(() => e.RemoveFromClassList("glow")).StartingIn(GlowMs);
        }

        void Build(VisualElement panel)
        {
            rank = Slot(panel, "upgrade rank", () => folded = !folded);
            Gauge(rank, "upgrade-fill", () => St.totalOreMined / S.Lab.NextRankOre);
            Text(rank, "upgrade-name rank-title", () => $"채굴 등급 {St.mineRank}");
            Text(rank, "upgrade-effect", () => Times(S.Lab.RankBonus));
            Icon(rank, "arrow");
            Bind(() => rank.EnableInClassList("folded", folded));
            Tip(rank, () => $"광물을 캘수록 차오르고, 다 채우면 등급이 올라 얻는 광물이 늘어납니다\n<color=#a3adc8>누르면 목록을 {(folded ? "펼칩니다" : "접습니다")}</color>",
                () => new[] { Fact("캔 광물", $"{Num(St.totalOreMined)} / {Num(S.Lab.NextRankOre)}"), Fact("다음 등급", $"광물 ×{C.rankBonus}", "gain") }, panel);

            var list = Box(panel, "upgrade-list");
            Bind(() => Show(list, !folded));
            foreach (var r in All) Row(list, r, panel);

            var next = Text(panel, "upgrade-next", () => folded && St.HasHq ? $"살 수 있는 업그레이드 {Array.FindAll(All, CanBuy).Length}개" : NextText());
            Bind(() => Show(next, next.text != ""));
        }

        void Row(VisualElement list, Research r, VisualElement panel)
        {
            var b = UpgradeRow(list, () => $"{Names.Of(r)} <color=#a3adc8>{S.Lab.LevelOf(r)}</color>", () => S.Lab.CostOf(r), () => S.Lab.CrystalsOf(r), () => Buy(r));
            rows[r] = b;
            Bind(() => b.EnableInClassList("ready", cheapest == r));
            Bind(() => Show(b, S.Lab.IsOpen(r)));
            Tip(b, () => About(r), () => new[] { Fact("대상", r == Research.Turret ? "모든 포탑과 본부 포" : null), Fact("효과", $"{Times(S.Lab.BonusOf(r))} → {Times(S.Lab.NextBonusOf(r))}", "gain"), Now(r) }, panel);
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
            Research.Turret => "지어 둔 포탑과 새로 짓는 포탑, 본부 포가 모두 강해집니다\n포탑 한 대만 올리는 것은 그 포탑을 눌러 강화합니다",
            Research.Armor => "본부, 시설, 채굴기의 체력이 늘어납니다",
            Research.Solar => "태양광 전력이 늘어납니다(반올림)",
            Research.Barrage => "궤도 폭격이 강해집니다",
            _ => "침공을 막아 내면 받는 광물이 늘어납니다"
        };

        // 그 업그레이드로 지금 얼마가 되어 있는지
        (string, string, string) Now(Research r) => r switch
        {
            Research.Mining => Fact("지금", null),
            Research.Turret => Fact("지금 기관포", $"{S.Lab.GunDps(1):0.#}/초"),
            Research.Armor => Fact("지금 본부 체력", $"{S.Lab.HqMaxHp:0}"),
            Research.Solar => Fact("지금 한 대", $"낮 +{S.Power.SolarPower(1, false)}, 밤 +{S.Power.SolarPower(1, true)}"),
            Research.Barrage => Fact("지금 폭격 피해", Num(S.Battle.StrikeDamage)),
            _ => Fact("지금 방어 보상", $"+{S.WaveReward:N0}")
        };
    }
}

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

        public UpgradePanel(GameHud hud) : base(hud) => Build(hud.Root.Q("upgrades"));

        void Build(VisualElement panel)
        {
            var rank = Box(panel, "screen rank");
            var head = Box(rank, "upgrade-row");
            Text(head, "rank-title", () => $"채굴 등급 {St.mineRank}");
            Text(head, "upgrade-effect", () => $"광물 {Times(S.Lab.RankBonus)}");
            Gauge(rank, "", () => St.totalOreMined / S.Lab.NextRankOre, () => $"{Num(St.totalOreMined)} / {Num(S.Lab.NextRankOre)}");
            Tip(rank, () => $"지금까지 캔 광물이 {S.Lab.NextRankOre:N0}이 되면 등급이 올라 얻는 광물이 ×{C.rankBonus} 늘어납니다");

            foreach (var r in All) Row(panel, r);

            var next = Text(panel, "upgrade-next", NextText);
            Bind(() => Show(next, next.text != ""));
        }

        void Row(VisualElement panel, Research r)
        {
            Button b = null;
            b = Slot(panel, "upgrade", () => Buy(r, b), () => St.HasHq && !S.Over);
            var top = Box(b, "upgrade-row");
            Text(top, "upgrade-name", () => $"{Names.Of(r)} <color=#a3adc8>Lv{S.Lab.LevelOf(r)}</color>");
            Text(top, "upgrade-effect", () => $"{Times(S.Lab.BonusOf(r))} → {Times(S.Lab.BonusOf(r) * S.Lab.StepOf(r))}");
            var bottom = Box(b, "upgrade-row");
            Gauge(bottom, "gauge-thin", () => Saved(r));
            Price(bottom, "ore", () => S.Lab.CostOf(r), () => St.ore < S.Lab.CostOf(r));
            Price(bottom, "crystal", () => S.Lab.CrystalsOf(r), () => St.crystals < S.Lab.CrystalsOf(r));
            Bind(() => b.EnableInClassList("ready", St.HasHq && !S.Over && Saved(r) >= 1f));
            Bind(() => Show(b, S.Lab.IsOpen(r)));
            Tip(b, () => About(r));
        }

        void Buy(Research r, VisualElement row)
        {
            string err = S.Lab.BuyResearch(r);
            Do(err);
            if (err == null) Pulse(row);
        }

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

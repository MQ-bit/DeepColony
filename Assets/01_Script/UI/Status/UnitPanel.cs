using System;
using DeepColony.Core;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 화면 아래 가운데에 늘 떠 있는 유닛 업그레이드
    public class UnitPanel : HudPanel
    {
        public UnitPanel(GameHud hud) : base(hud) => Build(hud.Root.Q("units"), hud.Root.Q("menu"));

        void Build(VisualElement units, VisualElement menu)
        {
            // 건설 메뉴가 같은 자리에 뜬다
            Bind(() => Show(units, menu.ClassListContains("hidden") && !S.Over));
            var work = Unit(units, "icon icon-crew", () => $"엔지니어 <color=#a3adc8>{S.Lab.LevelOf(Research.Work)}{(S.Lab.WorkerTrait < ResearchLab.MaxTrait ? $"/{(S.Lab.WorkerTrait + 1) * ResearchLab.TraitEvery}" : "")}</color>",
                () => S.Lab.CostOf(Research.Work), () => S.Lab.CrystalsOf(Research.Work), () => Buy(Research.Work));
            Bind(() => Show(work, S.Lab.IsOpen(Research.Work)));
            Tip(work, () => $"캐기, 짓기, 고치기 속도 <color=#9ade4f>{Times(S.Lab.BonusOf(Research.Work))} → {Times(S.Lab.BonusOf(Research.Work) * S.Lab.StepOf(Research.Work))}</color>\n{TraitText(S.Lab.LevelOf(Research.Work), S.Lab.WorkerTrait, $"이동속도와 채굴기 수입이 오릅니다. 지금 초속 {S.Lab.WorkerSpeed:0.#}, 수입 {Times(S.Lab.DriverBonus)}")}");
            foreach (MechType t in Enum.GetValues(typeof(MechType)))
            {
                var up = Unit(units, $"thumb thumb-{t}", () => $"{Names.Of(t)} <color=#a3adc8>{S.Lab.LevelOf(t)}/{NextBreak(t)}</color>", () => S.Lab.CostOf(t), () => S.Lab.CrystalsOf(t), () => BuyMech(t));
                Bind(() => Show(up, HasMechs));
                Tip(up, () => $"{Names.Of(t)} 체력 {Num(S.Lab.MaxHpOf(t))}, 초당 피해 {Rate(S.Lab.DpsOf(t))}\n<color=#9ade4f>올리면 둘 다 ×{S.Lab.StepOf(Research.Mech):0.##}</color>\n"
                    + $"<color=#ffc82e>{NextBreak(t)}단계 돌파: 피해 ×{ResearchLab.BreakStep} ({NextBreak(t) - S.Lab.LevelOf(t)}단계 남음)</color>\n"
                    + $"셋 다 {(S.Lab.LowestMech / ResearchLab.SquadEvery + 1) * ResearchLab.SquadEvery}단계: 모든 메카 피해 ×{ResearchLab.SquadStep}\n"
                    + $"{TraitText(S.Lab.LevelOf(t), S.Lab.TraitOf(t), MechTrait(t))}");
            }
        }

        // 공장이 부서져도 남은 메카는 올릴 수 있어야 한다
        bool HasMechs => St.mechs.Count > 0 || Array.Exists(St.mechLevel, level => level > 0) || St.buildings.Exists(b => b.type == BuildingType.RepairBay && b.Built);

        Button Unit(VisualElement parent, string picture, Func<string> name, Func<float> cost, Func<int> crystals, Func<string> buy)
        {
            var b = UpgradeRow(parent, name, cost, crystals, buy);
            b.AddToClassList("unit");
            Box(b, picture);
            return b;
        }

        int NextBreak(MechType t) => (S.Lab.LevelOf(t) / ResearchLab.BreakEvery + 1) * ResearchLab.BreakEvery;

        string BuyMech(MechType t)
        {
            float squad = S.Lab.SquadBonus;
            string err = S.Lab.BuyMech(t);
            if (err != null) return err;
            bool broke = S.Lab.LevelOf(t) % ResearchLab.BreakEvery == 0, joined = S.Lab.SquadBonus > squad;
            if (broke) S.Notices.Add($"{Names.Of(t)} 돌파! 피해 ×{ResearchLab.BreakStep}");
            if (joined) S.Notices.Add($"혼성 편대! 모든 메카 피해 ×{ResearchLab.SquadStep}");
            SoundManager.Play(broke || joined ? Sfx.Breakthrough : Sfx.Upgrade);
            return null;
        }

        string MechTrait(MechType t) => t switch
        {
            MechType.Kestrel => $"사거리가 늘어납니다. 지금 {S.Lab.RangeOf(t):0.#}",
            MechType.Bastion => $"거리 {ResearchLab.GuardRadius:0} 안의 메카가 받는 피해가 줄어듭니다. 지금 -{100f * S.Lab.GuardShare:0}%",
            _ => $"화염이 넓어집니다. 지금 반경 {S.Lab.SplashOf(t):0.#}"
        };

        static string TraitText(int level, int trait, string what) =>
            $"{ResearchLab.TraitEvery}단계마다 {what}\n<color=#a3adc8>{(trait >= ResearchLab.MaxTrait ? "이 특성은 다 올렸습니다" : $"{ResearchLab.TraitEvery - level % ResearchLab.TraitEvery}단계 더 올리면 강해집니다")}</color>";
    }
}

using System.Linq;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 일시정지 화면과 게임이 끝난 화면
    public class GameScreens : HudPanel
    {
        readonly VisualElement pauseScreen, endScreen;
        readonly Label endStats, endTip;
        string tip;

        public GameScreens(GameHud hud) : base(hud)
        {
            pauseScreen = hud.Root.Q("pauseScreen");
            endScreen = hud.Root.Q("endScreen");
            endStats = hud.Root.Q<Label>("endStats");
            endTip = hud.Root.Q<Label>("endTip");
            Act(hud.Root.Q("pauseActions"), "play", () => "계속하기 (P)", () => Game.SetPaused(false));
            Act(hud.Root.Q("endActions"), "play", () => "새 게임", Game.NewGame);
        }

        /// <summary>끝난 뒤에는 건물이 하나도 없어서, 본부가 맞을 때의 기지를 보고 조언을 정해 둔다.</summary>
        public void RememberTip() => tip = DefeatTip();

        public override void Refresh()
        {
            base.Refresh();
            Show(pauseScreen, Game.Paused);
            Show(endScreen, S.Over);
            if (!S.Over) return;
            endStats.text = $"생존 {TopBar.Clock(St.survived)}   ·   채굴량 {Num(St.totalOreMined)}   ·   방어 {St.defenses}회\n최고 수입 {Rate(St.bestIncome)}/초   ·   채굴 등급 {St.mineRank}   ·   업그레이드 {St.research.Sum()}단계";
            endTip.text = $"마지막 피해: {St.lastDamageCause}\n다음 판에는: {tip}";
        }

        string DefeatTip()
        {
            if (!St.buildings.Exists(b => b.type == BuildingType.Gun)) return "첫 경보가 울리면 그 방향 본부 앞에 기관포를 지으세요";
            if (St.buildings.Exists(b => b.type == BuildingType.Gun && b.Built && !b.enabled)) return "전력이 모자라면 '방어 우선'으로 포탑을 켜세요";
            if (St.buildings.FindAll(b => b.type == BuildingType.Gun).Count < 3) return "적은 사방에서 옵니다. 본부 둘레에 기관포를 고르게 두세요";
            return "정비 시간에 본부를 수리하고 긴급 사격을 아껴 두세요";
        }
    }
}

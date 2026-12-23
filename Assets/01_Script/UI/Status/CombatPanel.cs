using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 궤도 폭격과 총력전 버튼
    public class CombatPanel : HudPanel
    {
        public CombatPanel(GameHud hud) : base(hud) => Build(hud.Root.Q("combat"));

        void Build(VisualElement combat)
        {
            var fire = Slot(combat, "act", () => Game.AimingFire = !Game.AimingFire, () => St.emergencyCooldown <= 0f);
            var cooldown = Box(fire, "cooldown");
            Bind(() => cooldown.style.width = Length.Percent(96f * Mathf.Clamp01(St.emergencyCooldown / C.emergencyCooldown)));
            Bind(() => fire.EnableInClassList("on", Game.AimingFire));
            Icon(fire, "target");
            var lines = Box(fire, "card-lines");
            Text(lines, "line", () => Game.AimingFire ? "목표 지점을 클릭" : "궤도 폭격");
            Text(lines, "sub", () => St.emergencyCooldown > 0f ? $"{Mathf.CeilToInt(St.emergencyCooldown)}초 뒤 다시 사용" : $"반경 {C.emergencyRadius} · 피해 {Num(S.Battle.StrikeDamage)}");
            Tip(fire, () => $"고른 자리에 포탑과 메카의 {MonsterBattle.StrikeSeconds:0}초치 화력을 한 번에 떨어뜨립니다\n기지가 강해질수록 폭격도 강해집니다", combat);

            var push = Slot(combat, "act", () => Do(S.Battle.AllOut()), () => St.allOut > 0f || (St.phase == Phase.Combat && St.allOutCooldown <= 0f));
            var wait = Box(push, "cooldown");
            Bind(() => wait.style.width = Length.Percent(96f * Mathf.Clamp01(St.allOutCooldown / MonsterBattle.AllOutCooldown)));
            Bind(() => push.EnableInClassList("on", St.allOut > 0f));
            Icon(push, "turret");
            lines = Box(push, "card-lines");
            Text(lines, "line", () => "총력전");
            Text(lines, "sub", () => St.allOut > 0f ? $"{Mathf.CeilToInt(St.allOut)}초 동안 피해 ×{ResearchLab.AllOutPower:0}"
                : St.allOutCooldown > 0f ? $"{Mathf.CeilToInt(St.allOutCooldown)}초 뒤 다시 사용" : $"채굴을 멈추고 피해 ×{ResearchLab.AllOutPower:0}");
            Tip(push, () => $"침공 중 {MonsterBattle.AllOutTime:0}초 동안 채굴기를 멈추고 포탑과 메카의 피해를 {ResearchLab.AllOutPower:0}배로 올립니다\n끝나면 채굴기는 저절로 다시 돕니다", combat);
        }
    }
}

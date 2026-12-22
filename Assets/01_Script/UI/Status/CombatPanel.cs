using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 긴급 사격과 방어 우선 버튼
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
            Text(lines, "line", () => Game.AimingFire ? "목표 지점을 클릭" : "긴급 사격");
            Text(lines, "sub", () => St.emergencyCooldown > 0f ? $"{Mathf.CeilToInt(St.emergencyCooldown)}초 뒤 다시 사용" : $"반경 {C.emergencyRadius} · 피해 {S.Lab.EmergencyDamage:0}");
            var guard = Slot(combat, "act", () => S.Power.DefensePriority());
            Icon(guard, "turret");
            lines = Box(guard, "card-lines");
            Text(lines, "line", () => "방어 우선");
            Text(lines, "sub", () => "채굴기를 끄고 포탑을 켭니다");
        }
    }
}

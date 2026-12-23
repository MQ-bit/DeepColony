using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 위쪽의 자원, 본부 체력, 시계와 침공 막대
    public class TopBar : HudPanel
    {
        readonly VisualElement threat, threatFill, toasts;
        readonly Label threatText, threatValue;

        public TopBar(GameHud hud) : base(hud)
        {
            threat = hud.Root.Q("threat");
            threatFill = hud.Root.Q("threatFill");
            toasts = hud.Root.Q("toasts");
            threatText = hud.Root.Q<Label>("threatText");
            threatValue = hud.Root.Q<Label>("threatValue");
            Build();
        }

        void Build()
        {
            var left = hud.Root.Q("resources");
            var ore = Cell(left, "ore", () => Num(St.ore), () => $"광물 {St.ore:N0} · 초당 +{S.Mining.OreIncome:N1}\n이번 판 최고 수입 초당 +{St.bestIncome:N1}");
            var income = Text(ore, "income", () => $"+{Rate(S.Mining.OreIncome)}/초");
            float shown = float.MaxValue;
            Bind(() =>
            {
                float now = S.Mining.OreIncome;
                if (now > shown + 0.05f) Pulse(income);
                shown = now;
            });
            var crystal = Cell(left, "crystal", () => $"{St.crystals}", () => $"결정 {St.crystals} · 1분에 +{S.Mining.CrystalsPerMinute:0.#}\n스피터·브루트·글라이더를 잡거나 제노 결정맥에서 얻고, 결정 정제소가 광물로 만듭니다");
            Text(crystal, "income", () => S.Mining.CrystalsPerMinute > 0f ? $"+{S.Mining.CrystalsPerMinute:0.#}/분" : "");
            Cell(left, "power", () => $"{S.Power.PowerUsed}/{S.Power.PowerSupply}", () => $"전력 {S.Power.PowerSupply} 가운데 {S.Power.PowerUsed}을 쓰고 있습니다", () => S.Power.PowerUsed >= S.Power.PowerSupply);
            var battery = Cell(left, "battery", () => $"{Mathf.FloorToInt(St.stored)}", () => $"저장한 전력 {Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0}");
            Bind(() => Show(battery, S.Power.BatteryCapacity > 0f));
            Cell(left, "crew", () => $"{S.Crew.CrewTotal}/{S.Crew.CrewCap}",
                () => $"엔지니어와 메카 {S.Crew.CrewTotal}/{S.Crew.CrewCap}\n페라이트 {S.Crew.IdleCrew} · 채굴기 {S.Crew.CrewUsed} · 건설 {S.Crew.Builders} · 수리 {St.repairs.Count} · 메카 {S.Crew.CrewInMechs}" +
                      (St.crewOff > 0 ? $"\n<color=#ffa838>전력 부족으로 멈춤 {St.crewOff}</color>" : ""), () => St.crewOff > 0);

            var right = hud.Root.Q("clock");
            var hqCell = Box(right, "screen cell");
            Icon(hqCell, "hq");
            Gauge(hqCell, "hq-gauge", () => St.hqLost ? 0f : St.hp / S.Lab.HqMaxHp, () => St.hqLost ? "파괴됨" : $"{Mathf.CeilToInt(St.hp)}/{S.Lab.HqMaxHp}");
            Bind(() => hqCell.EnableInClassList("hurt", hud.HqHurt));
            Tip(hqCell, () => St.hqLost ? $"본부가 부서졌습니다. 남은 건물 {St.buildings.Count + St.miners.Count}채가 모두 부서지면 끝납니다" : "본부 체력. 본부를 누르면 수리할 수 있습니다");
            Cell(right, "clock", () => Clock(St.survived), () => "생존 시간");
            var day = Cell(right, "sun", () => Clock(Mathf.Ceil(S.Day.SecondsToSwitch)), () => S.Day.IsNight ? "밤. 태양광 전력이 줄어듭니다" : "낮. 끝나면 태양광 전력이 줄어듭니다");
            var sky = day[0];
            Bind(() => { sky.EnableInClassList("icon-sun", !S.Day.IsNight); sky.EnableInClassList("icon-moon", S.Day.IsNight); });
            Cell(right, "shield", () => $"{St.defenses}", () => $"막아 낸 침공 {St.defenses}회");
            var speed = Slot(right, "square cell", Game.ToggleSpeed, () => !S.Over);
            Text(speed, "cell-text", () => $"×{Game.Speed}");
            Bind(() => speed.EnableInClassList("on", Game.Speed > 1));
            Tip(speed, () => "게임 속도를 1배와 2배로 바꿉니다 (F)");
            var pause = Slot(right, "square cell", () => Game.SetPaused(!Game.Paused), () => !S.Over);
            var mark = Icon(pause, "pause");
            Bind(() => { mark.EnableInClassList("icon-pause", !Game.Paused); mark.EnableInClassList("icon-play", Game.Paused); });
        }

        VisualElement Cell(VisualElement parent, string icon, Func<string> text, Func<string> about, Func<bool> warn = null)
        {
            var cell = Box(parent, "screen cell");
            Icon(cell, icon);
            Text(cell, "cell-text", text);
            Tip(cell, about);
            if (warn != null) Bind(() => cell.EnableInClassList("warn", warn()));
            return cell;
        }

        public override void Refresh()
        {
            base.Refresh();
            threat.EnableInClassList("danger", Threatened);
            toasts.EnableInClassList("toasts-low", Threatened);
            float fill = Mathf.Clamp01(St.vibration / C.alarmThreshold);
            threatFill.style.width = Length.Percent(100f * fill);
            threatFill.style.backgroundColor = Color.Lerp(new Color(0.49f, 0.76f, 0.24f), new Color(1f, 0.33f, 0.27f), fill);
            threatValue.text = Threatened ? "" : $"진동 {Mathf.FloorToInt(St.vibration)}/{C.alarmThreshold}";
            string radar = S.Invasion.HasRadar ? $", 다음은 {Dirs.Text(S.Invasion.NextDirs)}쪽" : "";
            threatText.text = St.phase switch
            {
                Phase.Mining => (float.IsInfinity(S.Invasion.SecondsToAlarm) ? "경보 대기" : $"경보까지 {Mathf.CeilToInt(S.Invasion.SecondsToAlarm)}초") + radar,
                Phase.Alarm => $"경보 {Mathf.CeilToInt(S.Invasion.PhaseRemaining)}초, {Stage} 무리 {Dirs.Text(St.waveDirs)}쪽 {St.waveSize}마리",
                Phase.Combat => $"{Stage} 무리 침공 중, 남은 적 {St.enemies.Count + St.spawnQueue.Count}",
                Phase.Maintenance => $"<color=#9ade4f>정비 {Mathf.CeilToInt(S.Invasion.PhaseRemaining)}초</color>" + radar,
                _ => ""
            };
        }

        string Stage => Evolution.NameOf(Evolution.StageOf(St.waveNumber));

        public static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    }
}

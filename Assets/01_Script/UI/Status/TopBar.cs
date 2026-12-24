using System;
using System.Text.RegularExpressions;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 위쪽의 자원, 본부 체력, 시계와 침공 막대
    public class TopBar : HudPanel
    {
        readonly VisualElement threat, threatFill, threatCounter, wave;
        readonly Label threatText, threatValue, threatCount, threatUnit;
        (GameSession game, int number) shownWave;

        public TopBar(GameHud hud) : base(hud)
        {
            threat = hud.Root.Q("threat");
            threatFill = hud.Root.Q("threatFill");
            wave = hud.Root.Q("wave");
            threatText = hud.Root.Q<Label>("threatText");
            threatValue = hud.Root.Q<Label>("threatValue");
            threatCounter = hud.Root.Q("threatCounter");
            threatCount = hud.Root.Q<Label>("threatCount");
            threatUnit = hud.Root.Q<Label>("threatUnit");
            Build();
            foreach (var label in hud.Root.Q("topBar").Query<Label>(className: "cell-text").ToList()) Steady(label);
            foreach (var label in hud.Root.Q("topBar").Query<Label>(className: "income").ToList()) Steady(label);
        }

        // 숫자가 바뀔 때마다 칸 폭이 달라지면 옆 칸까지 흔들린다. 이번 판에서 가장 길었던 글자만큼 자리를 잡아 둔다
        void Steady(Label label)
        {
            string last = null;
            float widest = 0f;
            GameSession seen = null;
            Bind(() =>
            {
                if (seen != S) widest = 0f;
                else if (label.text == last) return;
                // 숫자마다 폭이 달라 가장 넓은 4로 잰다
                float width = Mathf.Ceil(label.MeasureTextSize(Regex.Replace(label.text, "[0-9]", "4"), 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x);
                // 화면에 붙기 전에는 글꼴이 없어 잴 수 없다
                if (label.text != "" && !(width > 0f)) return;
                seen = S;
                last = label.text;
                label.style.minWidth = widest = Mathf.Max(width, widest);
            });
        }

        void Build()
        {
            var left = hud.Root.Q("resources");
            var ore = Cell(left, "ore", () => Num(St.ore), () => "건설과 업그레이드에 쓰는 광물입니다",
                () => new[] { Fact("가진 것", $"{St.ore:N0}"), Fact("수입", $"+{S.Mining.OreIncome:N1}/초", "gain"), Fact("이번 판 최고 수입", $"+{St.bestIncome:N1}/초") });
            var income = Text(ore, "income", () => $"+{Rate(S.Mining.OreIncome)}/초");
            float shown = float.MaxValue;
            Bind(() =>
            {
                float now = S.Mining.OreIncome;
                if (now > shown + 0.05f) Pulse(income);
                shown = now;
            });
            var crystal = Cell(left, "crystal", () => $"{St.crystals}", () => "스피터·브루트·글라이더를 잡거나 깊이 판 채굴기에서 얻고, 결정 정제소가 광물로 만듭니다\n제노 결정맥 위의 채굴기는 훨씬 빨리 캡니다",
                () => new[] { Fact("가진 것", $"{St.crystals}", "rare"), Fact("수입", $"+{S.Mining.CrystalsPerMinute:0.#}/분", "gain") });
            Text(crystal, "income", () => S.Mining.CrystalsPerMinute > 0f ? $"+{S.Mining.CrystalsPerMinute:0.#}/분" : "");
            // 돌 캐는 엔지니어는 남는 전력을 끝까지 쓰므로, 그것까지 세면 늘 꽉 찬 것처럼 보인다
            Cell(left, "power", () => $"{S.Power.PowerCommitted()}/{S.Power.PowerSupply}", PowerTip, PowerFacts, () => S.Power.PowerCommitted() >= S.Power.PowerSupply);
            var battery = Cell(left, "battery", () => $"{Mathf.FloorToInt(St.stored)}", () => "남는 전력을 모아 두었다가 모자랄 때 씁니다", () => new[] { Fact("저장", $"{Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0}") });
            Bind(() => Show(battery, S.Power.BatteryCapacity > 0f));
            Cell(left, "crew", () => $"{S.Crew.CrewTotal}/{S.Crew.CrewCap}",
                () => "엔지니어와 메카가 함께 쓰는 인구입니다. 아래는 지금 맡은 일입니다",
                () => new[]
                {
                    Fact("인구", $"{S.Crew.CrewTotal}/{S.Crew.CrewCap}"), Fact("돌 캐기", $"{S.Crew.IdleCrew}"), Fact("채굴기", $"{S.Crew.CrewUsed}"), Fact("건설", $"{S.Crew.Builders}"),
                    Fact("수리", $"{St.repairs.Count}"), Fact("메카", $"{S.Crew.CrewInMechs}"), Fact("전력 부족으로 멈춤", St.crewOff > 0 ? $"{St.crewOff}" : null, "cost"),
                }, () => St.crewOff > 0);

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
            Cell(right, "shield", () => $"{St.defenses}", () => "지금까지 막아 낸 침공입니다. 칸을 개척하려면 이 횟수가 필요합니다", () => new[] { Fact("방어", $"{St.defenses}회", "gain") });
            var speed = Slot(right, "square cell", Game.ToggleSpeed, () => !S.Over);
            Text(speed, "cell-text", () => $"×{Game.Speed}");
            Bind(() => speed.EnableInClassList("on", Game.Speed > 1));
            Tip(speed, () => "게임 속도를 1배와 2배로 바꿉니다 (F)");
            var pause = Slot(right, "square cell", () => Game.SetPaused(!Game.Paused), () => !S.Over);
            var mark = Icon(pause, "pause");
            Bind(() => { mark.EnableInClassList("icon-pause", !Game.Paused); mark.EnableInClassList("icon-play", Game.Paused); });
        }

        string PowerTip()
        {
            int digging = S.Power.PowerUsed - S.Power.PowerCommitted();
            return "시설과 채굴기를 돌리는 전력입니다. 모자라면 꺼지는 것이 생깁니다" +
                (digging > 0 ? "\n돌 캐는 엔지니어는 남는 전력을 빌려 쓰고, 시설을 지으면 내줍니다" : "");
        }

        (string, string, string)[] PowerFacts()
        {
            int used = S.Power.PowerCommitted(), supply = S.Power.PowerSupply, digging = S.Power.PowerUsed - used;
            return new[]
            {
                Fact("만드는 전력", $"{supply}", "gain"), Fact("시설과 채굴기", $"{used}", "cost"), Fact("남는 전력", $"{Mathf.Max(0, supply - used)}"),
                Fact("돌 캐기에 빌려 줌", digging > 0 ? $"{digging}" : null),
            };
        }

        VisualElement Cell(VisualElement parent, string icon, Func<string> text, Func<string> about, Func<bool> warn = null) => Cell(parent, icon, text, about, null, warn);

        VisualElement Cell(VisualElement parent, string icon, Func<string> text, Func<string> about, Func<(string, string, string)[]> facts, Func<bool> warn = null)
        {
            var cell = Box(parent, "screen cell");
            Icon(cell, icon);
            Text(cell, "cell-text", text);
            Tip(cell, about, facts);
            if (warn != null) Bind(() => cell.EnableInClassList("warn", warn()));
            return cell;
        }

        public override void Refresh()
        {
            base.Refresh();
            threat.EnableInClassList("danger", Threatened);
            threat.EnableInClassList("calm", St.phase == Phase.Maintenance);
            DrawWave();
            int enemies = St.enemies.Count + St.spawnQueue.Count;
            // 막대는 글자가 말하는 것을 따라간다: 진동이 차오르고, 경보와 정비는 남은 시간이, 전투는 남은 적이 줄어든다
            float fill = Mathf.Clamp01(St.phase switch
            {
                Phase.Mining => St.vibration / C.alarmThreshold,
                Phase.Alarm => S.Invasion.PhaseRemaining / S.Invasion.AlarmDuration,
                Phase.Combat => (float)enemies / Mathf.Max(1, St.waveSize),
                Phase.Maintenance => S.Invasion.PhaseRemaining / C.maintenanceDuration,
                _ => 0f
            });
            threatFill.style.width = Length.Percent(100f * fill);
            threatFill.style.backgroundColor = Color.Lerp(new Color(0.49f, 0.76f, 0.24f), new Color(1f, 0.33f, 0.27f), St.phase == Phase.Mining ? fill : Threatened ? 1f : 0f);
            // 네 단계가 같은 틀로 읽히게 한다: 큰 숫자 하나, 그 숫자가 세는 것, 곁에 둘 사실 하나
            float toAlarm = S.Invasion.SecondsToAlarm;
            bool counting = St.phase == Phase.Mining ? !float.IsInfinity(toAlarm) : St.phase != Phase.Lost;
            Show(threatCounter, counting);
            threatCount.text = St.phase switch
            {
                Phase.Mining => counting ? $"{Mathf.CeilToInt(toAlarm)}" : "",
                Phase.Combat => $"{enemies}",
                _ => $"{Mathf.CeilToInt(S.Invasion.PhaseRemaining)}"
            };
            threatUnit.text = St.phase == Phase.Combat ? "마리" : "초";
            threatText.text = St.phase switch
            {
                Phase.Mining => counting ? "경보까지" : "경보 대기",
                Phase.Alarm => "침공까지",
                Phase.Combat => "남은 적",
                Phase.Maintenance => "정비 시간",
                _ => ""
            };
            string next = S.Invasion.HasRadar ? $"다음 {Dirs.Text(S.Invasion.NextDirs)}쪽" : "";
            threatValue.text = St.phase switch
            {
                Phase.Mining => next,
                Phase.Alarm => $"{Dirs.Text(St.waveDirs)}쪽 · {St.waveSize}마리",
                Phase.Combat => CombatNote(),
                Phase.Maintenance => next,
                _ => ""
            };
        }

        // 방향과 마리 수는 막대에 있으므로, 경보 동안 그 아래에 무엇이 오는지만 붙인다
        void DrawWave()
        {
            bool alarm = St.phase == Phase.Alarm;
            wave.EnableInClassList("wave-off", !alarm);
            if (!alarm || shownWave == (S, St.waveNumber)) return;
            shownWave = (S, St.waveNumber);
            wave.Clear();
            int stage = Evolution.StageOf(St.waveNumber);
            if (stage > Evolution.StageOf(St.waveNumber - 1)) Box(wave, "stat wave-stage").Add(new Label($"적 강화: {Evolution.NameOf(stage)}") { pickingMode = PickingMode.Ignore });
            NoticeStack.Facts(wave, S.Invasion.WaveFacts());
            Pulse(threat);
        }

        // 시간 안에 다 잡지 못하면 다음 무리가 겹쳐 온다. 절반이 지나면 남은 시간을 보여 준다.
        // 나올 적이 아직 남아 있으면 겹치지 않으므로 그때는 세지 않는다
        // 그때가 아니면 적이 얼마나 세졌는지를 적는다
        string CombatNote()
        {
            float toNext = C.combatLimit - St.phaseTimer;
            if (St.spawnQueue.Count == 0 && toNext <= C.combatLimit * 0.5f) return $"다음 무리 {Mathf.CeilToInt(toNext)}초";
            return S.Invasion.HpScale >= 1.05f ? $"체력 ×{Times(S.Invasion.HpScale)}" : "";
        }

        /// <summary>몇 배인지를 짧게 쓴다. 3.7, 51.2, 2620, 3.6만.</summary>
        public static string Times(float v) => v < 100f ? $"{v:0.#}" : Num(v);

        public static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    }
}

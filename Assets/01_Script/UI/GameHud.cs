using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 배치는 Hud.uxml, 모양은 Hud.tss에 있다. 여기서는 상태를 읽어 채우고 명령을 보낸다
    public partial class GameHud : MonoBehaviour
    {
        const long ToastMs = 3500;
        const int MaxToasts = 4;
        // 매 프레임 글자를 새로 만들면 웹 빌드에서 GC가 잦아진다
        const float RefreshSeconds = 0.1f;
        // 방향 표시의 중심에서 글자 아래까지의 길이
        const float MarkerRoom = 40f;

        GameBootstrap Game;
        VisualElement root, markers, dragBox, map, mapPanel, combat, topBar, threat, threatFill, toasts, tooltip, endScreen, pauseScreen, hqCell;
        Label groundTip, goal, hint, threatText, threatValue, endStats, endTip;

        readonly MiniMap miniMap = new MiniMap();
        readonly List<Action> barBinds = new List<Action>(), cardBinds = new List<Action>(), menuBinds = new List<Action>();
        List<Action> binds;
        readonly (VisualElement box, VisualElement turn, Label text)[] dirMarkers = new (VisualElement, VisualElement, Label)[Dirs.Count];

        GameSession shown;
        float nextRefresh, lastHp, hurtUntil;
        string tip;
        int look;
        VisualElement tipAt;
        Func<string> tipText;

        GameSession S => Game.Session;
        GameState St => Game.Session.State;
        GameConfig C => Game.Session.Config;
        bool Threatened => St.phase == Phase.Alarm || St.phase == Phase.Combat;

        public void Open(GameBootstrap game, PanelSettings panel, VisualTreeAsset layout)
        {
            Game = game;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = layout;
            root = doc.rootVisualElement.Q("hud");
            markers = root.Q("markers");
            dragBox = root.Q("dragBox");
            groundTip = root.Q<Label>("groundTip");
            map = root.Q("map");
            mapPanel = root.Q("mapPanel");
            combat = root.Q("combat");
            topBar = root.Q("topBar");
            threat = root.Q("threat");
            threatFill = root.Q("threatFill");
            threatText = root.Q<Label>("threatText");
            threatValue = root.Q<Label>("threatValue");
            goal = root.Q<Label>("goal");
            toasts = root.Q("toasts");
            hint = root.Q<Label>("hint");
            tooltip = root.Q("tooltip");
            // 글자가 바뀐 말풍선의 크기는 배치가 끝난 뒤에야 알 수 있다
            tooltip.RegisterCallback<GeometryChangedEvent>(_ => PlaceTooltip());
            pauseScreen = root.Q("pauseScreen");
            endScreen = root.Q("endScreen");
            endStats = root.Q<Label>("endStats");
            endTip = root.Q<Label>("endTip");
            card = root.Q("card");
            menu = root.Q("menu");
            tabs = root.Q("tabs");
            items = root.Q("items");
        }

        // 묶음 함수들이 게임 상태를 바로 읽으므로 첫 판이 만들어진 뒤에 부른다
        void Build()
        {
            binds = barBinds;
            BuildTopBar();
            BuildMap();
            BuildAlerts();
            BuildCombat();
            BuildMarkers();
            BuildTabs();
            Act(root.Q("pauseActions"), "play", () => "계속하기 (P)", () => Game.SetPaused(false));
            Act(root.Q("endActions"), "play", () => "새 게임", Game.NewGame);
        }

        public void Toast(string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("toast");
            toasts.Add(label);
            if (toasts.childCount > MaxToasts) toasts.RemoveAt(0);
            label.schedule.Execute(label.RemoveFromHierarchy).StartingIn(ToastMs);
        }

        public bool IsPointerOver(Vector2 screenPos) => root.panel?.Pick(ToPanel(screenPos)) != null;

        // 화면 픽셀(아래가 0)을 HUD 좌표(위가 0)로 바꾼다
        Vector2 ToPanel(Vector2 screen) => RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));

        void LateUpdate()
        {
            if (S == null) return;
            if (shown == null) Build();
            if (shown != S)
            {
                shown = S;
                lastHp = St.hp;
                hurtUntil = 0f;
                toasts.Clear();
                ForgetSelection();
            }
            if (St.hp < lastHp)
            {
                hurtUntil = Time.unscaledTime + 1f;
                // 끝난 뒤에는 건물이 하나도 없어서 본부가 맞을 때의 기지를 보고 조언한다
                tip = DefeatTip();
            }
            lastHp = St.hp;

            DrawDragBox();
            DrawGroundTip();
            DrawDirMarkers();
            PreviewPlan();
            if (Time.unscaledTime >= nextRefresh || SelectionChanged()) Refresh();
        }

        void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            foreach (var bind in barBinds) bind();
            RefreshThreat();
            RefreshSelection();
            RefreshTooltip();
            map.style.backgroundImage = miniMap.Paint(Game);
            Show(goal, S.Goals.GoalText != null && !S.Over);
            goal.text = $"<color=#f5d327>목표 {St.goal + 1}/{Goals.GoalCount}</color>   {S.Goals.GoalText}";
            hint.text = Game.AimingFire ? "긴급 사격: 지상의 목표 지점을 클릭 (우클릭 취소)"
                : "좌클릭 선택  ·  드래그 메카 선택  ·  메카 선택 후 우클릭 이동·적 공격  ·  우클릭/Esc 취소  ·  WASD 이동, 휠 확대·축소, Space 본부  ·  P 일시정지";
            hint.EnableInClassList("hint-aim", Game.AimingFire);
            Show(pauseScreen, Game.Paused);
            Show(endScreen, S.Over);
            if (!S.Over) return;
            endStats.text = $"생존 {Clock(St.survived)}   ·   채굴량 {Mathf.FloorToInt(St.totalOreMined)}   ·   방어 {St.defenses}회";
            endTip.text = $"마지막 피해: {St.lastDamageCause}\n다음 판에는: {tip}";
        }

        // ───── 요소 만들기 ─────

        static VisualElement Box(VisualElement parent, string classes, PickingMode picking = PickingMode.Ignore)
        {
            var e = new VisualElement { pickingMode = picking };
            foreach (var c in classes.Split(' ')) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        static VisualElement Icon(VisualElement parent, string name) => Box(parent, $"icon icon-{name}");
        static VisualElement Thumb(VisualElement parent, string name) => Box(parent, $"thumb thumb-{name}");
        static void Show(VisualElement e, bool on) => e.EnableInClassList("hidden", !on);

        /// <summary>지금 한 번 실행하고, 갱신할 때마다 다시 실행한다.</summary>
        void Bind(Action update)
        {
            binds.Add(update);
            update();
        }

        Label Text(VisualElement parent, string classes, Func<string> text)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) label.AddToClassList(c);
            parent.Add(label);
            Bind(() => label.text = text());
            return label;
        }

        Button Slot(VisualElement parent, string classes, Action click, Func<bool> can = null)
        {
            var b = new Button();
            // Button.clicked는 보조키가 눌려 있으면 오지 않는다. Shift는 메카 추가 선택에 쓰는 키다
            b.RegisterCallback<ClickEvent>(_ => { click(); Refresh(); });
            // 포커스가 남으면 카메라용 Space 키가 방금 누른 버튼을 다시 누른다
            b.focusable = false;
            b.ClearClassList();
            b.AddToClassList("slot");
            foreach (var c in classes.Split(' ')) b.AddToClassList(c);
            parent.Add(b);
            if (can != null) Bind(() => b.SetEnabled(can()));
            return b;
        }

        Button Act(VisualElement parent, string icon, Func<string> text, Action click, Func<bool> can = null)
        {
            var b = Slot(parent, "act", click, can);
            Icon(b, icon);
            Text(b, "act-text", text);
            return b;
        }

        void Gauge(VisualElement parent, string classes, Func<float> ratio, Func<string> text = null)
        {
            var gauge = Box(parent, "gauge " + classes);
            var fill = Box(gauge, "gauge-fill");
            if (text != null) Text(gauge, "gauge-text", text);
            Bind(() =>
            {
                float r = Mathf.Clamp01(ratio());
                fill.style.width = Length.Percent(100f * r);
                gauge.EnableInClassList("low", text != null && r < 0.35f);
            });
        }

        void Tip(VisualElement e, Func<string> text)
        {
            e.pickingMode = PickingMode.Position;
            e.RegisterCallback<PointerEnterEvent>(_ => { tipAt = e; tipText = text; RefreshTooltip(); });
            e.RegisterCallback<PointerLeaveEvent>(_ => { if (tipAt == e) tipAt = null; RefreshTooltip(); });
        }

        void RefreshTooltip()
        {
            string text = tipAt?.panel != null && tipAt.resolvedStyle.display == DisplayStyle.Flex ? tipText() : null;
            Show(tooltip, text != null);
            if (text == null) return;
            ((Label)tooltip).text = text;
            PlaceTooltip();
        }

        void PlaceTooltip()
        {
            if (tipAt == null) return;
            Rect at = tipAt.worldBound, area = root.worldBound;
            Vector2 size = tooltip.layout.size;
            tooltip.style.left = Mathf.Min(at.x, area.width - size.x - 8f);
            tooltip.style.top = at.yMax + 4f + size.y > area.height ? at.y - size.y - 4f : at.yMax + 4f;
        }

        // ───── 상단 바 ─────

        void BuildTopBar()
        {
            var left = root.Q("resources");
            Cell(left, "ore", () => $"{Mathf.FloorToInt(St.ore)} <color=#62e67c>+{S.Mining.OreIncome:0.#}</color>", () => $"광물 {Mathf.FloorToInt(St.ore)} · 초당 +{S.Mining.OreIncome:0.#}");
            Cell(left, "crystal", () => $"{St.crystals}", () => "결정. 스피터·브루트·글라이더를 잡거나 제노 결정맥에서 얻습니다");
            Cell(left, "power", () => $"{S.Power.PowerUsed}/{S.Power.PowerSupply}", () => $"전력 {S.Power.PowerSupply} 가운데 {S.Power.PowerUsed}을 쓰고 있습니다", () => S.Power.PowerUsed >= S.Power.PowerSupply);
            var battery = Cell(left, "battery", () => $"{Mathf.FloorToInt(St.stored)}", () => $"저장한 전력 {Mathf.FloorToInt(St.stored)}/{S.Power.BatteryCapacity:0}");
            Bind(() => Show(battery, S.Power.BatteryCapacity > 0f));
            Cell(left, "crew", () => $"{S.Crew.CrewTotal}/{S.Crew.CrewCap}",
                () => $"작업 로봇과 메카 {S.Crew.CrewTotal}/{S.Crew.CrewCap}\n페라이트 {S.Crew.IdleCrew} · 채굴기 {S.Crew.CrewUsed} · 건설 {S.Crew.Builders} · 메카 {S.Crew.CrewInMechs}" +
                      (St.crewOff > 0 ? $"\n<color=#ffae3b>전력 부족으로 멈춤 {St.crewOff}</color>" : ""), () => St.crewOff > 0);

            var right = root.Q("clock");
            hqCell = Box(right, "screen cell");
            Icon(hqCell, "hq");
            Gauge(hqCell, "hq-gauge", () => St.hqLost ? 0f : St.hp / S.Lab.HqMaxHp, () => St.hqLost ? "파괴됨" : $"{Mathf.CeilToInt(St.hp)}/{S.Lab.HqMaxHp}");
            Bind(() => hqCell.EnableInClassList("hurt", Time.unscaledTime < hurtUntil));
            Tip(hqCell, () => St.hqLost ? $"본부가 부서졌습니다. 남은 건물 {St.buildings.Count + St.miners.Count}채가 모두 부서지면 끝납니다" : "본부 체력. 본부를 누르면 수리할 수 있습니다");
            Cell(right, "clock", () => Clock(St.survived), () => "생존 시간");
            var day = Cell(right, "sun", () => Clock(Mathf.Ceil(S.Day.SecondsToSwitch)), () => S.Day.IsNight ? "밤. 태양광 전력이 줄어듭니다" : "낮. 끝나면 태양광 전력이 줄어듭니다");
            var sky = day[0];
            Bind(() => { sky.EnableInClassList("icon-sun", !S.Day.IsNight); sky.EnableInClassList("icon-moon", S.Day.IsNight); });
            Cell(right, "shield", () => $"{St.defenses}", () => $"막아 낸 침공 {St.defenses}회");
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

        void RefreshThreat()
        {
            threat.EnableInClassList("danger", Threatened);
            toasts.EnableInClassList("toasts-low", Threatened);
            float fill = Mathf.Clamp01(St.vibration / C.alarmThreshold);
            threatFill.style.width = Length.Percent(100f * fill);
            threatFill.style.backgroundColor = Color.Lerp(new Color(0.25f, 0.75f, 0.36f), new Color(1f, 0.33f, 0.27f), fill);
            threatValue.text = Threatened ? "" : $"진동 {Mathf.FloorToInt(St.vibration)}/{C.alarmThreshold}";
            string radar = S.Invasion.HasRadar ? $" · 다음은 {Dirs.Text(S.Invasion.NextDirs)}쪽" : "";
            threatText.text = St.phase switch
            {
                Phase.Mining => (float.IsInfinity(S.Invasion.SecondsToAlarm) ? "경보 대기" : $"경보까지 {Mathf.CeilToInt(S.Invasion.SecondsToAlarm)}초") + radar,
                Phase.Alarm => $"경보 {Mathf.CeilToInt(S.Invasion.PhaseRemaining)}초 · {Dirs.Text(St.waveDirs)}쪽 {St.waveSize}마리",
                Phase.Combat => $"침공 중 · 남은 적 {St.enemies.Count + St.spawnQueue.Count}",
                Phase.Maintenance => $"<color=#62e67c>정비 {Mathf.CeilToInt(S.Invasion.PhaseRemaining)}초</color>" + radar,
                _ => ""
            };
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        // ───── 미니맵과 알림 ─────

        void BuildMap()
        {
            map.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                map.CapturePointer(e.pointerId);
                Focus(e.localPosition);
            });
            // 월드에서 시작한 드래그가 미니맵 위를 지나도 카메라가 튀지 않게, 여기서 누른 것만 받는다
            map.RegisterCallback<PointerMoveEvent>(e => { if (map.HasPointerCapture(e.pointerId)) Focus(e.localPosition); });
            map.RegisterCallback<PointerUpEvent>(e => map.ReleasePointer(e.pointerId));

            void Focus(Vector2 at) => miniMap.Focus(Game, new Vector2(at.x / map.layout.width, 1f - at.y / map.layout.height));
        }

        void BuildAlerts()
        {
            Alert("skull", () => Threatened && St.waveDirs.Length > 0 ? $"{Dirs.Text(St.waveDirs)}쪽에서 침공합니다" : null,
                () => Game.FocusDir(St.waveDirs[look++ % St.waveDirs.Length])).AddToClassList("alert-red");
            Alert("wave", () => S.Invasion.DisasterActive ? $"지반 진동으로 채굴기 진동이 {C.disasterNoiseMul}배입니다"
                : S.Invasion.DisasterWarning ? $"{Mathf.CeilToInt(C.disasterDelay - St.sinceMaintenance)}초 뒤 지반 진동" : null, null);
            SiteAlert("power", s => s.built && s.starved && s.linked, n => $"전력이나 로봇이 모자라 멈춘 시설 {n}곳");
            SiteAlert("unlink", s => s.built && !s.linked, n => $"전력 영역 밖이라 꺼진 시설 {n}곳. 중계기로 이으세요");
            SiteAlert("crew", s => !s.built && !s.builder && S.Crew.IdleCrew == 0, n => $"로봇을 기다리는 현장 {n}곳. 채굴기를 세우면 로봇이 빠져나옵니다");
        }

        Button Alert(string icon, Func<string> text, Action go)
        {
            var b = Slot(root.Q("alerts"), "alert", go ?? (() => { }));
            Icon(b, icon);
            Bind(() => Show(b, text() != null));
            Tip(b, () => go == null ? text() : text() + "\n<color=#a3adc8>누르면 그곳을 봅니다</color>");
            return b;
        }

        void SiteAlert(string icon, Predicate<Site> match, Func<int, string> text)
        {
            Alert(icon, () =>
            {
                int n = Sites().FindAll(match).Count;
                return n > 0 ? text(n) : null;
            }, () =>
            {
                var found = Sites().FindAll(match);
                if (found.Count == 0) return;
                var at = found[look++ % found.Count].at;
                Game.FocusAt(at.x, at.z);
            });
        }

        struct Site
        {
            public bool built, starved, linked, builder;
            public Vector3 at;
        }

        List<Site> Sites()
        {
            var list = new List<Site>();
            foreach (var m in St.miners)
                list.Add(new Site { built = m.Built, starved = m.starved, linked = m.linked, builder = m.builder, at = Game.View.AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) });
            foreach (var b in St.buildings)
            {
                var size = ColonyMap.SizeOf(b.type);
                list.Add(new Site { built = b.Built, starved = b.starved, linked = b.linked, builder = b.builder, at = Game.View.AreaCenter(b.gx, b.gy, size.w, size.h) });
            }
            return list;
        }

        // ───── 긴급 사격 ─────

        void BuildCombat()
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

        // ───── 화면 위 표시 ─────

        void BuildMarkers()
        {
            for (int i = 0; i < Dirs.Count; i++)
            {
                var box = Box(markers, "marker hidden");
                var turn = Box(box, "marker-turn");
                turn.style.rotate = new Rotate(90f * i);
                box.EnableInClassList("marker-south", i == 2);
                Icon(turn, "arrow");
                Icon(box, "skull");
                var text = new Label { pickingMode = PickingMode.Ignore };
                text.AddToClassList("marker-text");
                box.Add(text);
                dirMarkers[i] = (box, turn, text);
            }
        }

        // 화면 밖 방향은 가장자리에 화살표를 붙여 알린다
        void DrawDirMarkers()
        {
            var cam = Camera.main;
            var area = root.worldBound;
            for (int i = 0; i < Dirs.Count; i++)
            {
                var (box, turn, text) = dirMarkers[i];
                bool hot = Threatened && Array.IndexOf(St.waveDirs, i) >= 0;
                Show(box, hot);
                if (!hot) continue;
                var sp = cam.WorldToScreenPoint(Game.View.SpawnCenter(i) + Vector3.up);
                var p = ToPanel(sp);
                if (sp.z < 0f) p = area.size - p;
                var at = new Vector2(Mathf.Clamp(p.x, 40f, area.width - 40f), Mathf.Clamp(p.y, 130f, area.height - 80f));
                Show(turn, sp.z < 0f || at != p);
                at.y = ClearOfPanels(at);
                box.style.translate = new Translate(at.x, at.y);
                int count = 0;
                foreach (var e in St.enemies) if (e.dir == i) count++;
                text.text = count > 0 ? $"{Dirs.Names[i]} {count}" : Dirs.Names[i];
            }
        }

        // 패널에 가리는 표시는 그 패널의 위나 아래로 비켜 놓는다
        float ClearOfPanels(Vector2 at)
        {
            var map = mapPanel.worldBound;
            if (Near(map)) return map.yMax + MarkerRoom;
            foreach (var panel in new[] { card, menu, combat })
                if (panel.resolvedStyle.display == DisplayStyle.Flex && Near(panel.worldBound)) return panel.worldBound.y - MarkerRoom;
            return at.y;

            bool Near(Rect r) => at.x > r.x - 30f && at.x < r.xMax + 30f && at.y > r.y - MarkerRoom && at.y < r.yMax + 30f;
        }

        void DrawDragBox()
        {
            Show(dragBox, Game.DragBox != null);
            if (Game.DragBox is not Rect d) return;
            Vector2 a = ToPanel(new Vector2(d.x, d.yMax)), b = ToPanel(new Vector2(d.xMax, d.y));
            dragBox.style.left = a.x;
            dragBox.style.top = a.y;
            dragBox.style.width = b.x - a.x;
            dragBox.style.height = b.y - a.y;
        }

        // 채굴기를 놓을 자리를 고르는 동안 커서 옆에 그 자리의 매장량을 보여 준다
        void DrawGroundTip()
        {
            string text = null;
            if (Game.Hover is Vector2Int h && !Game.AimingFire && Game.View.MechSelection.Count == 0)
            {
                var miner = S.Map.MinerAt(h.x, h.y);
                if (miner != null) text = $"남은 양 {GroundText(miner.crystal, S.Ore.ReserveOf(miner))}";
                else if (S.Construction.CanPlaceMinerAt(h.x, h.y)) text = $"매장량 {GroundText(S.Ore.DepositAt(h.x, h.y) == Deposit.Crystal, S.Ore.ReserveAt(h.x, h.y))}";
            }
            Show(groundTip, text != null);
            if (text == null) return;
            groundTip.text = text;
            var at = ToPanel(Mouse.current.position.ReadValue());
            groundTip.style.left = at.x + 14f;
            groundTip.style.top = at.y + 10f;
        }

        static string GroundText(bool crystal, float amount) => crystal ? $"결정 {amount:0}" : $"{amount:0}";

        string DefeatTip()
        {
            if (!St.buildings.Exists(b => b.type == BuildingType.Gun)) return "첫 경보가 울리면 그 방향 본부 앞에 기관포를 지으세요";
            if (St.buildings.Exists(b => b.type == BuildingType.Gun && b.Built && !b.enabled)) return "전력이 모자라면 '방어 우선'으로 포탑을 켜세요";
            if (St.buildings.FindAll(b => b.type == BuildingType.Gun).Count < 3) return "적은 사방에서 옵니다. 본부 둘레에 기관포를 고르게 두세요";
            return "정비 시간에 본부를 수리하고 긴급 사격을 아껴 두세요";
        }
    }
}

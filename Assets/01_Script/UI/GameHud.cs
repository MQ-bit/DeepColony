using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 배치는 Hud.uxml, 모양은 Hud.tss에 있다. 여기서는 묶음들을 만들고 갱신 때를 정한다
    public class GameHud : MonoBehaviour
    {
        const long BannerMs = 3000;
        // 매 프레임 글자를 새로 만들면 웹 빌드에서 GC가 잦아진다
        const float RefreshSeconds = 0.1f;

        public GameBootstrap Game { get; private set; }
        public VisualElement Root { get; private set; }
        public HudTooltip Tooltip { get; private set; }

        VisualElement map, log;
        Label goal, hint, banner;
        readonly MiniMap miniMap = new MiniMap();
        NoticeStack news;
        RejectTip reject;
        TopBar topBar;
        AlertPanel alerts;
        CombatPanel combat;
        UpgradePanel upgrades;
        UnitPanel units;
        MapPopups popups;
        CombatOverlay overlay;
        WorldMarkers markers;
        BuildMenu menu;
        SelectionCard card;
        GameScreens screens;

        GameSession shown;
        int shownStage;
        IVisualElementScheduledItem hideBanner;
        float nextRefresh, lastHp, hurtUntil;

        GameSession S => Game.Session;
        GameState St => Game.Session.State;

        /// <summary>본부가 방금 맞아 체력 칸을 깜빡일 때인지.</summary>
        public bool HqHurt => Time.unscaledTime < hurtUntil;

        public void Open(GameBootstrap game, PanelSettings panel, VisualTreeAsset layout)
        {
            Game = game;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = layout;
            Root = doc.rootVisualElement.Q("hud");
            map = Root.Q("map");
            log = Root.Q("log");
            news = new NoticeStack(this);
            reject = new RejectTip(this);
            goal = Root.Q<Label>("goal");
            hint = Root.Q<Label>("hint");
            banner = Root.Q<Label>("banner");
            hideBanner = banner.schedule.Execute(() => banner.AddToClassList("banner-off"));
            Tooltip = new HudTooltip(Root);
        }

        // 묶음들이 게임 상태를 바로 읽으므로 첫 판이 만들어진 뒤에 부른다
        void Build()
        {
            topBar = new TopBar(this);
            BuildMap();
            alerts = new AlertPanel(this);
            combat = new CombatPanel(this);
            upgrades = new UpgradePanel(this);
            units = new UnitPanel(this);
            popups = new MapPopups(this);
            overlay = new CombatOverlay(this);
            markers = new WorldMarkers(this);
            menu = new BuildMenu(this);
            card = new SelectionCard(this, menu);
            screens = new GameScreens(this);
        }

        /// <summary>벌어진 자리가 있으면 그곳에, 본부가 부서지면 가운데에, 나머지는 업그레이드 판 아래에 띄운다.</summary>
        public void Toast(Notice notice)
        {
            if (notice.at != null)
            {
                // 결정은 위쪽 칸의 숫자로도 보이므로 화면 밖이면 알리지 않는다
                bool seen = popups != null && popups.Show(notice);
                if (!seen && notice.kind != NoticeKind.Crystal) news.Add(notice);
                return;
            }
            if (notice.kind == NoticeKind.Loss) ShowBanner(notice);
            else news.Add(notice);
        }

        /// <summary>명령이 거절된 이유를 알린다.</summary>
        public void Reject(string reason)
        {
            reject.Show(reason);
            SoundManager.Play(Sfx.Fail);
        }

        void AnnounceStage()
        {
            shownStage = Evolution.StageOf(St.waveNumber);
            news.Add(new Notice(NoticeKind.Muster, $"적 무리 강화: {Evolution.NameOf(shownStage)}", $"크고 단단한 정예 {100f * Evolution.EliteShare(shownStage):0}%"));
        }

        void ShowBanner(Notice notice)
        {
            // 그다음 어떻게 되는지는 바로 위 목표 줄이 말한다
            banner.text = notice.title;
            banner.RemoveFromClassList("hidden");
            banner.RemoveFromClassList("banner-off");
            HudPanel.Pulse(banner);
            hideBanner.ExecuteLater(BannerMs);
        }

        public bool Back() => screens != null && screens.Back();

        public bool IsPointerOver(Vector2 screenPos) => Root.panel?.Pick(ToPanel(screenPos)) != null;

        // 화면 픽셀(아래가 0)을 HUD 좌표(위가 0)로 바꾼다
        public Vector2 ToPanel(Vector2 screen) => RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(screen.x, Screen.height - screen.y));

        void LateUpdate()
        {
            if (S == null) return;
            if (shown == null) Build();
            if (shown != S)
            {
                shown = S;
                lastHp = St.hp;
                shownStage = Evolution.StageOf(St.waveNumber);
                hurtUntil = 0f;
                news.Clear();
                banner.AddToClassList("hidden");
                menu.Forget();
                card.Forget();
            }
            if (St.hp < lastHp)
            {
                hurtUntil = Time.unscaledTime + 1f;
                screens.RememberTip();
            }
            lastHp = St.hp;
            if (Evolution.StageOf(St.waveNumber) > shownStage) AnnounceStage();

            popups.Draw();
            overlay.Draw();
            markers.Draw();
            menu.Preview();
            if (Time.unscaledTime >= nextRefresh || card.Changed) Refresh();
        }

        public void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            topBar.Refresh();
            alerts.Refresh();
            combat.Refresh();
            upgrades.Refresh();
            card.Refresh();
            units.Refresh();
            Tooltip.Refresh();
            map.style.backgroundImage = miniMap.Paint(Game);
            bool ruined = !St.HasHq;
            goal.EnableInClassList("hidden", !ruined && S.Goals.GoalText == null || S.Over);
            goal.text = ruined ? "<color=#ff6a5a>본부 파괴</color>   남은 건물이 모두 부서지면 끝납니다" : $"<color=#ffc82e>목표 {St.goal + 1}/{Goals.GoalCount}</color>   {S.Goals.GoalText}";
            hint.text = Game.AimingFire ? "궤도 폭격: 지상의 목표 지점을 클릭 (우클릭 취소)"
                : "좌클릭 선택  ·  드래그 메카 선택  ·  메카 선택 후 우클릭 이동·적 공격  ·  우클릭/Esc 취소  ·  WASD 이동, 휠 확대·축소, Space 본부  ·  F 배속  ·  P 일시정지  ·  M 소리 끄기";
            hint.EnableInClassList("hint-aim", Game.AimingFire);
            // 끝 화면이 반투명이라 남은 알림이 제목 뒤로 비친다
            log.EnableInClassList("hidden", S.Over);
            if (S.Over) banner.AddToClassList("hidden");
            screens.Refresh();
        }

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
    }
}

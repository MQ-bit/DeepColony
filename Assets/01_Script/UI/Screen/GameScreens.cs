using System.Linq;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 일시정지 화면과 게임이 끝난 화면
    public class GameScreens : HudPanel
    {
        readonly VisualElement pauseScreen, endScreen;
        readonly SettingsScreen settings;
        readonly RankingScreen ranking;
        string tip;
        // 한 번 눌러 확인을 기다리는 버튼의 아이콘
        string asking;

        public GameScreens(GameHud hud) : base(hud)
        {
            pauseScreen = hud.Root.Q("pauseScreen");
            endScreen = hud.Root.Q("endScreen");
            settings = new SettingsScreen(hud.Root);
            ranking = new RankingScreen(hud.Root);
            var pause = hud.Root.Q("pauseActions");
            Act(pause, "play", () => "계속하기 (P)", () => Game.SetPaused(false)).AddToClassList("main");
            Act(pause, "gear", () => "설정", settings.Open);
            Leave(pause, "turret", () => "새 게임", () => "이 판을 버릴까요?", Game.NewGame);
            Leave(pause, "hq", () => CanSave ? "저장하고 나가기" : "시작 화면으로", () => RunSave.Exists ? "마지막 저장으로 돌아갑니다.\n나갈까요?" : "이 판을 버릴까요?", ToTitle, () => CanSave);
            Text(hud.Root.Q("endTime"), "end-time", () => TopBar.Clock(St.survived));
            var stats = hud.Root.Q("endStats");
            Stat(stats, "shield", "막아 낸 침공", () => $"{St.defenses}회");
            Stat(stats, "ore", "채굴량", () => Num(St.totalOreMined));
            Stat(stats, "upgrade", "최고 수입", () => $"+{Rate(St.bestIncome)}/초");
            Stat(stats, "arrow", "채굴 등급", () => $"{St.mineRank}");
            Stat(stats, "research", "업그레이드", () => $"{St.research.Sum()}단계");
            // 적이 세지는 만큼 내 피해가 따라갔는지를 나란히 놓고 본다
            var scaling = hud.Root.Q("endScaling");
            Stat(scaling, "skull", "적 체력", () => $"×{TopBar.Times(Mathf.Max(1f, S.Invasion.HpScale))}");
            Stat(scaling, "turret", "포탑 피해", () => $"×{TopBar.Times(S.Lab.BonusOf(Research.Turret))}");
            Stat(scaling, "target", "메카 피해", () => $"×{TopBar.Times(MechDamage)}");
            var notes = hud.Root.Q("endNotes");
            Note(notes, "마지막 피해", () => St.lastDamageCause);
            Note(notes, "다음 판에는", () => tip);
            var end = hud.Root.Q("endActions");
            Act(end, "play", () => "새 게임", Game.NewGame).AddToClassList("main");
            Act(end, "shield", () => "랭킹", ranking.Open);
            Act(end, "hq", () => "시작 화면으로", ToTitle);
        }

        void Stat(VisualElement parent, string icon, string name, System.Func<string> value)
        {
            var stat = Box(parent, "screen end-stat");
            var row = Box(stat, "end-stat-row");
            Icon(row, icon);
            Text(row, "end-stat-value", value);
            Text(stat, "end-stat-name", () => name);
        }

        void Note(VisualElement parent, string name, System.Func<string> text)
        {
            var note = Box(parent, "end-note");
            Text(note, "end-note-name", () => name);
            Text(note, "end-note-text", text);
        }

        bool CanSave => Account.AccessToken != null && St.Quiet && !S.Over;

        void ToTitle()
        {
            if (CanSave) RunSave.Save(St);
            SceneManager.LoadScene("LoginScene");
        }

        // 진행한 판이 사라지면 한 번 더 묻는다
        void Leave(VisualElement parent, string icon, System.Func<string> text, System.Func<string> question, System.Action leave, System.Func<bool> safe = null) =>
            Act(parent, icon, () => asking == icon ? question() : text(), () =>
            {
                if (asking == icon || (safe != null && safe())) leave();
                else asking = icon;
            });

        /// <summary>Esc로 한 단계 물러난다. 열린 창이나 되묻던 버튼이 있었는지 돌려준다.</summary>
        public bool Back()
        {
            bool open = settings.IsOpen || ranking.IsOpen || asking != null;
            settings.Close();
            ranking.Close();
            asking = null;
            return open;
        }

        /// <summary>끝난 뒤에는 건물이 하나도 없어서, 본부가 맞을 때의 기지를 보고 조언을 정해 둔다.</summary>
        public void RememberTip() => tip = DefeatTip();

        public override void Refresh()
        {
            base.Refresh();
            // 덮개가 반투명이라 그 아래의 알림과 배너가 제목 자리에 비친다
            hud.Root.EnableInClassList("covered", Game.Paused || S.Over);
            Show(pauseScreen, Game.Paused);
            if (!Game.Paused)
            {
                settings.Close();
                asking = null;
            }
            Show(endScreen, S.Over);
        }

        float MechDamage => Mathf.Max(S.Lab.DamageBonusOf(MechType.Kestrel), S.Lab.DamageBonusOf(MechType.Bastion), S.Lab.DamageBonusOf(MechType.Cinder));

        string DefeatTip()
        {
            if (!St.buildings.Exists(b => b.type == BuildingType.Gun)) return "첫 경보가 울리면 그 방향 본부 앞에 기관포를 지으세요";
            if (St.buildings.Exists(b => b.type == BuildingType.Gun && b.Built && b.starved)) return "전력이 모자라 기관포가 꺼졌습니다. 태양광 패널을 더 지으세요";
            if (St.buildings.FindAll(b => b.type == BuildingType.Gun).Count < 3) return "적은 사방에서 옵니다. 본부 둘레에 기관포를 고르게 두세요";
            float mine = Mathf.Max(S.Lab.BonusOf(Research.Turret), MechDamage);
            if (S.Invasion.HpScale >= 2f * mine) return $"적 체력이 {TopBar.Times(S.Invasion.HpScale)}배가 되는 동안 내 피해 업그레이드는 {TopBar.Times(mine)}배였습니다. 포탑 피해와 메카 업그레이드를 올리세요";
            return "정비 시간에 본부를 수리하고 궤도 폭격을 아껴 두세요";
        }
    }
}

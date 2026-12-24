using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 잠깐 떴다 사라지는 알림 묶음. 꼭 볼 것은 가운데에 크게, 나머지는 미니맵 아래에 작은 줄로 쌓는다
    public class NoticeStack : HudPanel
    {
        // 글이 길수록 오래 띄운다
        const long MsPerLetter = 30, LeaveMs = 220;

        // 인덱스 = NoticeKind
        static readonly (string icon, string tone)[] Looks =
        {
            ("alert", "info"), ("skull", "danger"), ("alert", "danger"), ("wave", "warn"), ("shield", "good"), ("hq", "good"), ("sun", "info"), ("moon", "info"),
            ("crew", "info"), ("crew", "info"), ("crystal", "rare"), ("turret", "warn"), ("ore", "good"), ("upgrade", "good"), ("close", "blocked")
        };

        sealed class Shown
        {
            public Notice notice;
            public VisualElement box;
            public IVisualElementScheduledItem leave;
            public int times = 1;
            public bool Danger => Looks[(int)notice.kind].tone == "danger";
        }

        readonly VisualElement layer;
        readonly bool small;
        readonly int max;
        readonly long ms;
        readonly List<Shown> shown = new List<Shown>();

        public static NoticeStack Center(GameHud hud) => new NoticeStack(hud, "toasts", false, 2, 1500);

        public static NoticeStack Log(GameHud hud) => new NoticeStack(hud, "log", true, 3, 3000);

        NoticeStack(GameHud hud, string layer, bool small, int max, long ms) : base(hud)
        {
            this.layer = hud.Root.Q(layer);
            this.small = small;
            this.max = max;
            this.ms = ms;
        }

        public static (string icon, string tone) LookOf(NoticeKind kind) => Looks[(int)kind];

        public void Add(Notice notice)
        {
            long stay = ms + MsPerLetter * notice.ToString().Length;
            var same = shown.Find(x => x.notice.title == notice.title);
            if (same != null)
            {
                same.notice = notice;
                if (notice.kind != NoticeKind.Blocked) same.times++;
                Fill(same);
                Pulse(same.box);
                same.leave.ExecuteLater(stay);
                return;
            }
            var next = new Shown { notice = notice };
            if (shown.Count >= max)
            {
                // 경보와 파괴는 예사 알림에 밀려나지 않는다
                var old = shown.Find(x => !x.Danger) ?? (next.Danger ? shown[0] : null);
                if (old != null) Leave(old);
            }
            next.box = Box(layer, $"toast toast-{LookOf(notice.kind).tone} toast-off" + (small ? " toast-small" : ""));
            Fill(next);
            shown.Add(next);
            next.box.schedule.Execute(() => next.box.RemoveFromClassList("toast-off")).StartingIn(20);
            next.leave = next.box.schedule.Execute(() => Leave(next));
            next.leave.ExecuteLater(stay);
        }

        public void Clear()
        {
            shown.Clear();
            layer.Clear();
        }

        void Leave(Shown old)
        {
            if (!shown.Remove(old)) return;
            var box = old.box;
            box.AddToClassList("toast-off");
            // 자리가 천천히 닫혀야 아랫줄이 튀어 오르지 않는다. 아직 배치되지 않았으면 높이가 없다
            if (box.layout.height > 0f) box.style.marginBottom = -box.layout.height;
            box.schedule.Execute(box.RemoveFromHierarchy).StartingIn(LeaveMs);
        }

        static void Fill(Shown to)
        {
            var (box, notice, times) = (to.box, to.notice, to.times);
            box.Clear();
            Icon(box, LookOf(notice.kind).icon);
            var body = Box(box, "toast-body");
            var head = Box(body, "toast-head");
            Word(head, "toast-title", notice.title);
            if (times > 1) Word(head, "toast-times", $"×{times}");
            if (notice.facts.Length == 0) return;
            var row = Box(body, "stats toast-facts");
            foreach (var fact in notice.facts)
            {
                var chip = Box(row, "stat");
                // "광물 +110"처럼 숫자로 끝나면 숫자를 도드라지게 한다
                int cut = fact.LastIndexOf(' ') + 1;
                bool number = cut > 0 && fact.IndexOfAny("0123456789".ToCharArray(), cut) >= 0;
                Word(chip, number ? "stat-name" : "stat-name toast-note", number ? fact.Substring(0, cut - 1) : fact);
                if (number) Word(chip, "stat-value", fact.Substring(cut));
            }
        }

        static void Word(VisualElement parent, string classes, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) label.AddToClassList(c);
            parent.Add(label);
        }
    }
}

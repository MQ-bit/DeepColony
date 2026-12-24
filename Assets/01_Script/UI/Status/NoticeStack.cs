using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 위쪽 가운데에 잠깐 뜨는 알림. 무슨 일인지 먼저 크게 쓰고 수치는 칩으로 붙인다
    public class NoticeStack : HudPanel
    {
        // 글이 길수록 오래 띄운다
        const long Ms = 1500, MsPerLetter = 30, FadeMs = 150;
        const int Max = 2;

        // 인덱스 = NoticeKind
        static readonly (string icon, string tone)[] Looks =
        {
            ("alert", "info"), ("skull", "danger"), ("alert", "danger"), ("wave", "warn"), ("shield", "good"), ("hq", "good"), ("sun", "info"), ("moon", "info"),
            ("crew", "info"), ("target", "info"), ("crystal", "rare"), ("turret", "warn"), ("ore", "good"), ("upgrade", "good"), ("close", "blocked")
        };

        sealed class Shown
        {
            public Notice notice;
            public VisualElement box;
            public int times = 1;
            public bool Danger => Looks[(int)notice.kind].tone == "danger";
        }

        readonly VisualElement layer;
        readonly List<Shown> shown = new List<Shown>();

        public NoticeStack(GameHud hud) : base(hud) => layer = hud.Root.Q("toasts");

        public void Add(Notice notice)
        {
            var next = new Shown { notice = notice };
            var same = shown.Find(x => x.notice.title == notice.title);
            if (same != null)
            {
                if (notice.kind != NoticeKind.Blocked) next.times = same.times + 1;
                Remove(same);
            }
            if (shown.Count >= Max)
            {
                // 경보와 파괴는 예사 알림에 밀려나지 않는다
                var old = shown.Find(x => !x.Danger) ?? (next.Danger ? shown[0] : null);
                if (old != null) Remove(old);
            }
            next.box = Draw(notice, next.times);
            shown.Add(next);
            next.box.schedule.Execute(() => next.box.RemoveFromClassList("toast-off")).StartingIn(20);
            long until = Ms + MsPerLetter * notice.ToString().Length;
            next.box.schedule.Execute(() => next.box.AddToClassList("toast-off")).StartingIn(until);
            next.box.schedule.Execute(() => Remove(next)).StartingIn(until + FadeMs);
        }

        public void Clear()
        {
            shown.Clear();
            layer.Clear();
        }

        void Remove(Shown old)
        {
            shown.Remove(old);
            old.box.RemoveFromHierarchy();
        }

        VisualElement Draw(Notice notice, int times)
        {
            var (icon, tone) = Looks[(int)notice.kind];
            var box = Box(layer, $"toast toast-{tone} toast-off");
            Icon(box, icon);
            var body = Box(box, "toast-body");
            var head = Box(body, "toast-head");
            Word(head, "toast-title", notice.title);
            if (times > 1) Word(head, "toast-times", $"×{times}");
            if (notice.facts.Length == 0) return box;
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
            return box;
        }

        static void Word(VisualElement parent, string classes, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) label.AddToClassList(c);
            parent.Add(label);
        }
    }
}

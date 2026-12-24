using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 마우스를 올린 요소 옆에 뜨는 말풍선
    public class HudTooltip
    {
        readonly VisualElement root;
        readonly VisualElement tip, stats;
        readonly Label label;
        VisualElement tipAt, beside;
        Func<string> tipText;
        Func<(string name, string value, string tone)[]> tipStats;

        public HudTooltip(VisualElement root)
        {
            this.root = root;
            tip = root.Q("tooltip");
            label = root.Q<Label>("tooltipText");
            stats = root.Q("tooltipStats");
            // 글자가 바뀐 말풍선의 크기는 배치가 끝난 뒤에야 알 수 있다
            tip.RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        /// <summary>설명 글 아래에 수치 칸을 늘어놓는다. 값이 null인 칸은 감춘다.</summary>
        public void Attach(VisualElement e, Func<string> text, VisualElement besides = null, Func<(string name, string value, string tone)[]> facts = null)
        {
            e.pickingMode = PickingMode.Position;
            e.RegisterCallback<PointerEnterEvent>(_ => { tipAt = e; beside = besides; tipText = text; tipStats = facts; Refresh(); });
            e.RegisterCallback<PointerLeaveEvent>(_ => { if (tipAt == e) tipAt = null; Refresh(); });
        }

        public void Refresh()
        {
            string text = tipAt?.panel != null && tipAt.resolvedStyle.display == DisplayStyle.Flex ? tipText() : null;
            tip.EnableInClassList("hidden", text == null);
            if (text == null) return;
            label.text = text;
            label.EnableInClassList("hidden", text == "");
            var facts = tipStats?.Invoke();
            int count = facts?.Length ?? 0, shown = 0;
            while (stats.childCount < count)
            {
                var stat = new VisualElement { pickingMode = PickingMode.Ignore };
                stat.AddToClassList("stat");
                stat.Add(new Label { pickingMode = PickingMode.Ignore });
                stat.Add(new Label { pickingMode = PickingMode.Ignore });
                stat[0].AddToClassList("stat-name");
                stats.Add(stat);
            }
            for (int i = 0; i < stats.childCount; i++)
            {
                bool on = i < count && facts[i].value != null;
                stats[i].EnableInClassList("hidden", !on);
                if (!on) continue;
                shown++;
                ((Label)stats[i][0]).text = facts[i].name;
                var value = (Label)stats[i][1];
                value.text = facts[i].value;
                value.ClearClassList();
                value.AddToClassList("stat-value");
                value.AddToClassList(facts[i].tone);
            }
            stats.EnableInClassList("hidden", shown == 0);
            Place();
        }

        void Place()
        {
            if (tipAt == null) return;
            Rect at = tipAt.worldBound, area = root.worldBound;
            Vector2 size = tip.layout.size;
            if (beside != null)
            {
                tip.style.left = beside.worldBound.x - size.x - 4f;
                tip.style.top = at.y;
                return;
            }
            tip.style.left = Mathf.Min(at.x, area.width - size.x - 8f);
            tip.style.top = at.yMax + 4f + size.y > area.height ? at.y - size.y - 4f : at.yMax + 4f;
        }
    }
}

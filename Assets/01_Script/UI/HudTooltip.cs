using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 마우스를 올린 요소 옆에 뜨는 말풍선
    public class HudTooltip
    {
        readonly VisualElement root;
        readonly Label label;
        VisualElement tipAt, beside;
        Func<string> tipText;

        public HudTooltip(VisualElement root)
        {
            this.root = root;
            label = root.Q<Label>("tooltip");
            // 글자가 바뀐 말풍선의 크기는 배치가 끝난 뒤에야 알 수 있다
            label.RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        public void Attach(VisualElement e, Func<string> text, VisualElement besides = null)
        {
            e.pickingMode = PickingMode.Position;
            e.RegisterCallback<PointerEnterEvent>(_ => { tipAt = e; beside = besides; tipText = text; Refresh(); });
            e.RegisterCallback<PointerLeaveEvent>(_ => { if (tipAt == e) tipAt = null; Refresh(); });
        }

        public void Refresh()
        {
            string text = tipAt?.panel != null && tipAt.resolvedStyle.display == DisplayStyle.Flex ? tipText() : null;
            label.EnableInClassList("hidden", text == null);
            if (text == null) return;
            label.text = text;
            Place();
        }

        void Place()
        {
            if (tipAt == null) return;
            Rect at = tipAt.worldBound, area = root.worldBound;
            Vector2 size = label.layout.size;
            if (beside != null)
            {
                label.style.left = beside.worldBound.x - size.x - 4f;
                label.style.top = at.y;
                return;
            }
            label.style.left = Mathf.Min(at.x, area.width - size.x - 8f);
            label.style.top = at.yMax + 4f + size.y > area.height ? at.y - size.y - 4f : at.yMax + 4f;
        }
    }
}

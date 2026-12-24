using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 명령이 거절된 이유. 방금 누른 자리를 보고 있으므로 마우스 바로 위에 띄운다
    public class RejectTip : HudPanel
    {
        const long Ms = 900, MsPerLetter = 40;
        const float Gap = 14f, TopBarRoom = 56f;

        readonly VisualElement box;
        readonly Label text;
        readonly IVisualElementScheduledItem hide;
        Vector2 at;

        public RejectTip(GameHud hud) : base(hud)
        {
            box = hud.Root.Q("reject");
            text = hud.Root.Q<Label>("rejectText");
            hide = box.schedule.Execute(() => box.AddToClassList("toast-off"));
            // 글자가 바뀐 상자의 크기는 배치가 끝난 뒤에야 알 수 있다
            box.RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        public void Show(string reason)
        {
            text.text = reason;
            at = hud.ToPanel(Mouse.current.position.ReadValue());
            Show(box, true);
            box.RemoveFromClassList("toast-off");
            Pulse(box);
            Place();
            hide.ExecuteLater(Ms + MsPerLetter * reason.Length);
        }

        void Place()
        {
            var size = box.layout.size;
            if (!(size.x > 0f)) return;
            box.style.left = Mathf.Clamp(at.x - size.x * 0.5f, 8f, Mathf.Max(8f, hud.Root.layout.width - size.x - 8f));
            float above = at.y - size.y - Gap;
            box.style.top = above < TopBarRoom ? at.y + 2f * Gap : above;
        }
    }
}

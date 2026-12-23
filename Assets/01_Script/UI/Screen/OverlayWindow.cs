using System;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 시작 화면과 게임 화면 위에 함께 쓰는 창
    public abstract class OverlayWindow
    {
        protected readonly VisualElement overlay, window;

        protected OverlayWindow(VisualElement root, string title)
        {
            overlay = Add(root, new VisualElement(), "fill overlay hidden");
            window = Add(overlay, new VisualElement(), "metal window");
            Add(window, new Label(title), "window-title");
        }

        protected void AddClose() => Press(window, "닫기", "slot main window-close", Close);

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public virtual void Open()
        {
            overlay.BringToFront();
            overlay.RemoveFromClassList("hidden");
        }

        public virtual void Close() => overlay.AddToClassList("hidden");

        protected static Button Press(VisualElement parent, string text, string classes, Action click)
        {
            var button = new Button { text = text, focusable = false };
            button.ClearClassList();
            button.RegisterCallback<ClickEvent>(_ =>
            {
                click();
                SoundManager.Play(Sfx.Click);
            });
            return Add(parent, button, classes);
        }

        protected static T Add<T>(VisualElement parent, T e, string classes) where T : VisualElement
        {
            foreach (var c in classes.Split(' ')) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }
    }
}

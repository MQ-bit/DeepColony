using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 시작 화면과 일시정지 화면이 함께 쓰는 설정 창
    public class SettingsScreen
    {
        static readonly (string key, string what)[] Keys =
        {
            ("좌클릭", "선택, 건설"), ("드래그", "메카 여러 기 선택"), ("우클릭", "메카 이동·공격, 취소"),
            ("WASD", "카메라 이동"), ("휠", "확대·축소"), ("Space", "본부로"), ("P", "일시정지"), ("F", "배속"), ("M", "소리 끄기"),
        };

        readonly VisualElement overlay;
        Action refresh;

        public SettingsScreen(VisualElement root)
        {
            overlay = Add(root, new VisualElement(), "fill overlay hidden");
            var window = Add(overlay, new VisualElement(), "metal window");
            Add(window, new Label("설정"), "window-title");

            Volume(window, "음악", () => GameOptions.Music, v => GameOptions.Music = v);
            Volume(window, "효과음", () => GameOptions.Effects, v => GameOptions.Effects = v);
            Toggle(window, "소리", () => !SoundManager.Muted, SoundManager.ToggleMute);
            Toggle(window, "화면 끝에서 카메라 이동", () => GameOptions.EdgeScroll, () => GameOptions.EdgeScroll = !GameOptions.EdgeScroll);
            Toggle(window, "전체 화면", () => Screen.fullScreen, () => Screen.fullScreen = !Screen.fullScreen);

            var keys = Add(window, new VisualElement(), "screen keys");
            foreach (var (key, what) in Keys)
            {
                var row = Add(keys, new VisualElement(), "key-row");
                Add(row, new Label(key), "key");
                Add(row, new Label(what), "key-what");
            }
            Press(window, "닫기", "slot main window-close", Close);
            // 전체 화면은 누른 뒤에 늦게 바뀌고 Esc로도 풀린다
            overlay.schedule.Execute(() => refresh()).Every(200);
        }

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public void Open()
        {
            refresh();
            overlay.BringToFront();
            overlay.RemoveFromClassList("hidden");
        }

        public void Close()
        {
            if (!IsOpen) return;
            overlay.AddToClassList("hidden");
            // 웹에서는 저장을 부르지 않으면 탭을 닫을 때 사라진다
            PlayerPrefs.Save();
        }

        void Volume(VisualElement parent, string name, Func<int> get, Action<int> set)
        {
            var row = Row(parent, name);
            Press(row, "-", "slot step", () => set(get() - 1));
            var gauge = Add(row, new VisualElement(), "gauge volume");
            var fill = Add(gauge, new VisualElement(), "gauge-fill");
            Press(row, "+", "slot step", () => set(get() + 1));
            refresh += () => fill.style.width = Length.Percent(100f * get() / GameOptions.MaxVolume);
        }

        void Toggle(VisualElement parent, string name, Func<bool> get, Action flip)
        {
            var button = Press(Row(parent, name), "", "slot toggle", flip);
            refresh += () =>
            {
                button.text = get() ? "켜짐" : "꺼짐";
                button.EnableInClassList("on", get());
            };
        }

        static VisualElement Row(VisualElement parent, string name)
        {
            var row = Add(parent, new VisualElement(), "option");
            Add(row, new Label(name), "option-name");
            return row;
        }

        Button Press(VisualElement parent, string text, string classes, Action click)
        {
            var button = new Button { text = text, focusable = false };
            button.ClearClassList();
            button.RegisterCallback<ClickEvent>(_ =>
            {
                click();
                refresh();
                SoundManager.Play(Sfx.Click);
            });
            return Add(parent, button, classes);
        }

        static T Add<T>(VisualElement parent, T e, string classes) where T : VisualElement
        {
            foreach (var c in classes.Split(' ')) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }
    }
}

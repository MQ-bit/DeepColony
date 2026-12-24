using System;
using DeepColony.Core;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 화면 맨 아래 조작 안내. 지금 쓸 수 있는 것만 보이고, 나머지는 설정 화면의 목록에 있다
    public class KeyHints : HudPanel
    {
        readonly VisualElement bar;

        public KeyHints(GameHud hud) : base(hud)
        {
            bar = hud.Root.Q("hints");
            bool Aim() => Game.AimingFire;
            bool Squad() => !Aim() && Game.View.Mechs.Picked.Count > 0;
            bool Free() => !Aim() && !Squad();
            bool Chosen() => Free() && Game.Sel.kind != SelKind.None;
            bool Idle() => Free() && Game.Sel.kind == SelKind.None;

            Hint("target", "<color=#ffc82e>궤도 폭격</color>", Aim);
            Hint("mouse-left", "목표 지점 고르기", Aim);
            Hint("mouse-right", "취소", Aim);
            Hint("mouse-right", "이동, 적 공격", Squad);
            Hint("Shift + mouse-left", "메카 더하기, 빼기", Squad);
            Hint("Esc", "선택 취소", Squad);
            Hint("mouse-left", "선택", Free);
            Hint("mouse-drag", "메카 선택", () => Free() && St.mechs.Count > 0);
            Hint("mouse-right", "선택 취소", Chosen);
            Hint("W A S D", "화면 이동", () => !Aim());
            Hint("mouse-wheel", "확대, 축소", Free);
            Hint("Space", "본부로", () => !Aim());
            Hint("F", "배속", Idle);
            Hint("P", "일시정지", Idle);
        }

        /// <summary>keys는 빈칸으로 나눈다. 소문자로 시작하면 그림 이름이고 나머지는 자판에 적힌 글자다.</summary>
        void Hint(string keys, string what, Func<bool> on)
        {
            var hint = Box(bar, "hint");
            foreach (var key in keys.Split(' '))
            {
                if (char.IsLower(key[0])) Icon(hint, key);
                else Text(hint, key == "+" ? "hint-plus" : "key-cap", () => key);
            }
            Text(hint, "hint-what", () => what);
            Bind(() => Show(hint, on()));
        }
    }
}

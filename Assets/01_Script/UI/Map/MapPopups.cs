using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 전장 위로 떠오르는 글자: 방금 캔 광물과 그 자리에서 벌어진 일
    public class MapPopups : HudPanel
    {
        const float Every = 2f, Life = 1.1f, Rise = 34f, Height = 3f;
        const float NoticeLife = 2.2f, NoticeHeight = 1.5f;
        // 처치 숫자가 먼저 뜬 뒤에 결정이 나온다
        const float CrystalDelay = 0.3f;

        readonly VisualElement layer;
        readonly List<(VisualElement label, Vector3 at, float born, float life)> shown = new List<(VisualElement, Vector3, float, float)>();
        float next;

        public MapPopups(GameHud hud) : base(hud) => layer = hud.Root.Q("popups");

        // 카메라를 따라가야 하므로 매 프레임 그린다
        public void Draw()
        {
            // 새 판은 시계가 0으로 돌아간다
            if (St.time >= next || St.time < next - Every)
            {
                next = St.time + Every;
                Spawn();
            }
            var cam = Camera.main;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                var (label, at, born, life) = shown[i];
                float age = Time.time - born;
                if (age >= life)
                {
                    label.RemoveFromHierarchy();
                    shown.RemoveAt(i);
                    continue;
                }
                var sp = cam.WorldToScreenPoint(at);
                if (age >= 0f && sp.z > 0f) FloatMotion.Pose(label, hud.ToPanel(sp), age, life, Rise);
                else label.style.opacity = 0f;
            }
        }

        /// <summary>일이 벌어진 자리에 띄운다. 화면 밖이면 아무것도 하지 않고 false.</summary>
        public bool Show(Notice notice)
        {
            var (x, z) = notice.at.Value;
            var at = new Vector3(x, 0f, z);
            at.y = Game.View.Stage.TopAt(at) + NoticeHeight;
            var sp = Camera.main.WorldToViewportPoint(at);
            if (sp.z <= 0f || sp.x < 0f || sp.x > 1f || sp.y < 0f || sp.y > 0.92f) return false;
            var (icon, tone) = NoticeStack.LookOf(notice.kind);
            bool crystal = notice.kind == NoticeKind.Crystal;
            var label = Box(layer, $"popup popup-notice popup-{tone}");
            Icon(label, icon);
            string text = crystal ? notice.facts[0].Substring(notice.facts[0].LastIndexOf(' ') + 1) : notice.title;
            if (!crystal && notice.facts.Length > 0) text += $"\n<size=14><color=#ffffff>{string.Join(", ", notice.facts)}</color></size>";
            label.Add(new Label(text) { pickingMode = PickingMode.Ignore });
            label.style.opacity = 0f;
            shown.Add((label, at, Time.time + (crystal ? CrystalDelay : 0f), crystal ? Life : NoticeLife));
            return true;
        }

        void Spawn()
        {
            if (St.allOut > 0f) return;
            foreach (var m in St.miners)
            {
                if (!m.Active) continue;
                var label = Box(layer, "popup");
                Icon(label, "ore");
                label.Add(new Label($"+{Rate(S.Mining.OreRateOf(m) * Every)}") { pickingMode = PickingMode.Ignore });
                label.style.opacity = 0f;
                var c = S.Map.CellCenter(m.gx, m.gy);
                // 채굴기마다 조금씩 어긋나게 띄운다
                shown.Add((label, new Vector3(c.x + C.cellSize * 0.5f, Height, c.z + C.cellSize * 0.5f), Time.time + m.id * 0.37f % (Every - Life), Life));
            }
        }
    }
}

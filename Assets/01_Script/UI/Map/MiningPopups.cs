using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 채굴기 위로 떠오르는, 방금 캔 광물
    public class MiningPopups : HudPanel
    {
        const float Every = 2f, Life = 1.1f, Rise = 34f, Height = 3f;

        readonly VisualElement layer;
        readonly List<(VisualElement label, Vector3 at, float born)> shown = new List<(VisualElement, Vector3, float)>();
        float next;

        public MiningPopups(GameHud hud) : base(hud) => layer = hud.Root.Q("popups");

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
                var (label, at, born) = shown[i];
                float age = Time.time - born;
                if (age >= Life)
                {
                    label.RemoveFromHierarchy();
                    shown.RemoveAt(i);
                    continue;
                }
                var sp = cam.WorldToScreenPoint(at);
                if (age >= 0f && sp.z > 0f) FloatMotion.Pose(label, hud.ToPanel(sp), age, Life, Rise);
                else label.style.opacity = 0f;
            }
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
                shown.Add((label, new Vector3(c.x + C.cellSize * 0.5f, Height, c.z + C.cellSize * 0.5f), Time.time + m.id * 0.37f % (Every - Life)));
            }
        }
    }
}

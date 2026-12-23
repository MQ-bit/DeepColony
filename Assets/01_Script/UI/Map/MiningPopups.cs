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
        readonly List<(Label label, Vector3 at, float born)> shown = new List<(Label, Vector3, float)>();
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
                float age = (Time.time - born) / Life;
                if (age >= 1f)
                {
                    label.RemoveFromHierarchy();
                    shown.RemoveAt(i);
                    continue;
                }
                var sp = cam.WorldToScreenPoint(at);
                bool visible = age >= 0f && sp.z > 0f;
                label.style.opacity = visible ? 1f - age * age : 0f;
                if (!visible) continue;
                var p = hud.ToPanel(sp);
                label.style.translate = new Translate(p.x, p.y - Rise * age);
            }
        }

        void Spawn()
        {
            if (St.allOut > 0f) return;
            foreach (var m in St.miners)
            {
                if (!m.Active || m.crystal) continue;
                var label = new Label($"+{Rate(S.Mining.OreRateOf(m) * Every)}") { pickingMode = PickingMode.Ignore };
                label.AddToClassList("popup");
                label.style.opacity = 0f;
                layer.Add(label);
                var c = S.Map.CellCenter(m.gx, m.gy);
                // 채굴기마다 조금씩 어긋나게 띄운다
                shown.Add((label, new Vector3(c.x + C.cellSize * 0.5f, Height, c.z + C.cellSize * 0.5f), Time.time + m.id * 0.37f % (Every - Life)));
            }
        }
    }
}

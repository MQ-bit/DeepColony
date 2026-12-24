using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 월드 위에 겹쳐 그리는 표시: 침공 방향, 선택 상자, 커서 옆 채굴 속도
    public class WorldMarkers : HudPanel
    {
        // 방향 표시의 중심에서 글자 아래까지의 길이
        const float MarkerRoom = 40f;
        // 경보 때 내려온 목표 줄에 닿지 않는 높이
        const float TopRoom = 166f;

        readonly VisualElement dragBox, mapPanel, upgrades, log;
        readonly VisualElement[] panels;
        readonly Label groundTip;
        readonly (VisualElement box, VisualElement turn, Label text)[] dirMarkers = new (VisualElement, VisualElement, Label)[Dirs.Count];

        public WorldMarkers(GameHud hud) : base(hud)
        {
            dragBox = hud.Root.Q("dragBox");
            mapPanel = hud.Root.Q("mapPanel");
            upgrades = hud.Root.Q("upgrades");
            log = hud.Root.Q("log");
            panels = new[] { hud.Root.Q("card"), hud.Root.Q("units"), hud.Root.Q("menu"), hud.Root.Q("combat") };
            groundTip = hud.Root.Q<Label>("groundTip");
            Build(hud.Root.Q("markers"));
        }

        // 카메라와 마우스를 따라가야 하므로 HUD 글자와 달리 매 프레임 그린다
        public void Draw()
        {
            DrawDragBox();
            DrawGroundTip();
            DrawDirMarkers();
        }

        void Build(VisualElement markers)
        {
            for (int i = 0; i < Dirs.Count; i++)
            {
                var box = Box(markers, "marker hidden");
                var turn = Box(box, "marker-turn");
                turn.style.rotate = new Rotate(90f * i);
                box.EnableInClassList("marker-south", i == 2);
                Icon(turn, "arrow");
                Icon(box, "skull");
                var text = new Label { pickingMode = PickingMode.Ignore };
                text.AddToClassList("marker-text");
                box.Add(text);
                dirMarkers[i] = (box, turn, text);
            }
        }

        // 화면 밖 방향은 가장자리에 화살표를 붙여 알린다
        void DrawDirMarkers()
        {
            var cam = Camera.main;
            var area = hud.Root.worldBound;
            for (int i = 0; i < Dirs.Count; i++)
            {
                var (box, turn, text) = dirMarkers[i];
                bool hot = Threatened && Array.IndexOf(St.waveDirs, i) >= 0;
                Show(box, hot);
                if (!hot) continue;
                var sp = cam.WorldToScreenPoint(Game.View.Stage.SpawnCenter(i) + Vector3.up);
                var p = hud.ToPanel(sp);
                if (sp.z < 0f) p = area.size - p;
                var at = new Vector2(Mathf.Clamp(p.x, 40f, area.width - 40f), Mathf.Clamp(p.y, TopRoom, area.height - 80f));
                at = ClearOfPanels(at);
                // 오른쪽 업그레이드 판과 그 아래 소식은 길어서 옆으로 비킨다
                var side = upgrades.worldBound;
                if (at.x > side.x - MarkerRoom && at.y < (log.childCount > 0 ? log.worldBound.yMax : side.yMax) + MarkerRoom) at.x = side.x - MarkerRoom;
                at = ClearOfPanels(at);
                Show(turn, sp.z < 0f || at != p);
                box.style.translate = new Translate(at.x, at.y);
                int count = 0;
                foreach (var e in St.enemies) if (e.dir == i) count++;
                text.text = count > 0 ? $"{Dirs.Names[i]} {count}" : Dirs.Names[i];
            }
        }

        // 패널에 가리는 표시는 그 패널의 위나 아래로 비켜 놓는다
        Vector2 ClearOfPanels(Vector2 at)
        {
            var map = mapPanel.worldBound;
            if (Near(map, at)) at.y = map.yMax + MarkerRoom;
            foreach (var panel in panels)
            {
                var r = panel.worldBound;
                if (panel.resolvedStyle.display != DisplayStyle.Flex || r.width <= 0f || !Near(r, at)) continue;
                // 긴 카드는 위로 비키면 미니맵에 다시 걸리므로 옆으로 비킨다
                if (Near(map, new Vector2(at.x, r.y - MarkerRoom))) at.x = r.xMax + MarkerRoom;
                else at.y = r.y - MarkerRoom;
            }
            return at;

            static bool Near(Rect r, Vector2 p) => p.x > r.x - 30f && p.x < r.xMax + 30f && p.y > r.y - MarkerRoom && p.y < r.yMax + 30f;
        }

        void DrawDragBox()
        {
            Show(dragBox, Game.DragBox != null);
            if (Game.DragBox is not Rect d) return;
            Vector2 a = hud.ToPanel(new Vector2(d.x, d.yMax)), b = hud.ToPanel(new Vector2(d.xMax, d.y));
            dragBox.style.left = a.x;
            dragBox.style.top = a.y;
            dragBox.style.width = b.x - a.x;
            dragBox.style.height = b.y - a.y;
        }

        // 채굴기를 놓을 자리를 고르는 동안 커서 옆에 그 자리의 채굴 속도를 보여 준다
        void DrawGroundTip()
        {
            string text = null;
            if (Game.Hover is Vector2Int h && !Game.AimingFire && Game.View.Mechs.Picked.Count == 0)
                text = CanMineAround(h.x, h.y) ? YieldText(h.x, h.y) : null;
            Show(groundTip, text != null);
            if (text == null) return;
            groundTip.text = text;
            var at = hud.ToPanel(Mouse.current.position.ReadValue());
            groundTip.style.left = at.x + 14f;
            groundTip.style.top = at.y + 10f;
        }
    }
}

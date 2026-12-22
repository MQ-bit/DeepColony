using System;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 적이 수백 마리여도 그리기 한 번으로 끝나게, 점을 GUI로 하나씩 그리지 않고 텍스처 한 장에 찍는다
    public sealed class MiniMap
    {
        const int Side = 192;

        public const string Legend =
            "<color=#6eff78>■</color>아군 <color=#ff4638>■</color>적 <color=#ffd23c>■</color>광물 <color=#d078ff>■</color>결정";

        // 건물 위에 선 메카·일꾼도 보이게 건물만 조금 어두운 초록으로 둔다
        static readonly Color32 EnemyColor = new Color32(255, 70, 56, 255), UnitColor = new Color32(140, 255, 150, 255),
            BuildingColor = new Color32(56, 190, 84, 255), OreColor = new Color32(255, 210, 60, 255),
            CrystalColor = new Color32(208, 120, 255, 255), ViewColor = new Color32(255, 255, 255, 255),
            SoilColor = new Color32(104, 62, 44, 255), SoilStep = new Color32(26, 18, 14, 0);

        Texture2D texture;
        Color32[] ground, pixels;
        GameSession session;
        float nextPaint;
        int claimed;
        float left, bottom, span;

        /// <summary>미니맵을 그리고, 누르거나 끈 지점으로 카메라를 옮긴다.</summary>
        public void Draw(Rect r, GameBootstrap game)
        {
            var e = Event.current;
            // 월드에서 시작한 드래그가 미니맵 위를 지나도 카메라가 튀지 않게, 여기서 누른 것만 받는다
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) GUIUtility.hotControl = id;
            if (GUIUtility.hotControl == id)
            {
                if (e.rawType == EventType.MouseUp) GUIUtility.hotControl = 0;
                else if (e.type == EventType.MouseDown || e.type == EventType.MouseDrag)
                {
                    game.FocusAt(left + (e.mousePosition.x - r.x) / r.width * span, bottom + (r.yMax - e.mousePosition.y) / r.height * span);
                    e.Use();
                }
            }
            if (e.type != EventType.Repaint) return;
            // 적이 많을 때 시야 계산이 매 프레임 쌓이지 않게 초당 20번만 다시 그린다
            if (Time.unscaledTime >= nextPaint)
            {
                nextPaint = Time.unscaledTime + 0.05f;
                Paint(game.Session, game.View, Camera.main);
            }
            GUI.DrawTexture(r, texture);
        }

        void Paint(GameSession s, WorldView view, Camera cam)
        {
            int now = 0;
            foreach (var region in s.State.regions) if (region.claimed) now++;
            if (session != s || claimed != now)
            {
                session = s;
                claimed = now;
                FrameBase();
                BakeGround();
            }
            Array.Copy(ground, pixels, ground.Length);
            DrawResources();
            DrawView(cam);

            var st = s.State;
            foreach (var m in st.miners) FillCells(m.gx, m.gy, GameSession.MinerSize, GameSession.MinerSize, BuildingColor, m.Built);
            foreach (var b in st.buildings)
            {
                var size = GameSession.SizeOf(b.type);
                FillCells(b.gx, b.gy, size.w, size.h, BuildingColor, b.Built);
            }
            if (!st.hqLost) Dot(s.HqPos.x, s.HqPos.z, Mathf.RoundToInt(GameSession.HqSize * s.Config.cellSize * Side / span), BuildingColor);
            foreach (var p in view.WorkerPositions) Dot(p.x, p.z, 3, UnitColor);
            foreach (var m in st.mechs) Dot(m.x, m.z, 5, UnitColor);
            foreach (var e in st.enemies)
                if (s.IsSpotted(e)) Dot(e.x, e.z, e.type == MonsterType.Stomper ? 8 : 4, EnemyColor);

            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        // 맵 전체를 담으면 기지가 점이 되므로, 개척한 칸과 그 둘레 한 칸까지만 정사각형으로 담는다
        void FrameBase()
        {
            int n = session.Config.regionsPerSide, x0 = n, y0 = n, x1 = 0, y1 = 0;
            foreach (var region in session.State.regions)
            {
                if (!region.claimed) continue;
                x0 = Mathf.Min(x0, region.x);
                y0 = Mathf.Min(y0, region.y);
                x1 = Mathf.Max(x1, region.x);
                y1 = Mathf.Max(y1, region.y);
            }
            int size = Mathf.Min(n, Mathf.Max(x1 - x0, y1 - y0) + 3);
            float meters = session.Config.cellsPerRegion * session.Config.cellSize;
            span = size * meters;
            left = Mathf.Clamp((x0 + x1 + 1 - size) / 2, 0, n - size) * meters - session.HalfWorld;
            bottom = Mathf.Clamp((y0 + y1 + 1 - size) / 2, 0, n - size) * meters - session.HalfWorld;
        }

        void BakeGround()
        {
            if (texture == null)
            {
                ground = new Color32[Side * Side];
                pixels = new Color32[Side * Side];
                texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            }
            float cells = span / Side / session.Config.cellSize;
            int left0 = Mathf.RoundToInt((left + session.HalfWorld) / session.Config.cellSize), bottom0 = Mathf.RoundToInt((bottom + session.HalfWorld) / session.Config.cellSize);
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int gx = left0 + (int)(x * cells), gy = bottom0 + (int)(y * cells), level = session.BlockLevel(gx / 2, gy / 2);
                // 개척하지 않은 칸은 어둡게 깔아 기지 범위를 드러낸다
                float light = session.State.regions[session.RegionOfCell(gx, gy)].claimed ? 1f : 0.5f;
                ground[y * Side + x] = new Color32((byte)((SoilColor.r + SoilStep.r * level) * light),
                    (byte)((SoilColor.g + SoilStep.g * level) * light), (byte)((SoilColor.b + SoilStep.b * level) * light), 255);
            }
        }

        void DrawResources()
        {
            float cell = session.Config.cellSize, half = session.HalfWorld;
            int x0 = Mathf.RoundToInt((left + half) / cell), y0 = Mathf.RoundToInt((bottom + half) / cell), n = Mathf.RoundToInt(span / cell);
            for (int gy = y0; gy < y0 + n; gy++)
            for (int gx = x0; gx < x0 + n; gx++)
            {
                // 아직 캘 수 없는 칸의 자원은 어둡게 해 적과 기지가 먼저 보이게 한다
                float light = session.State.regions[session.RegionOfCell(gx, gy)].claimed ? 1f : 0.5f;
                if (session.RockAt(gx, gy) > 0f) Dot((gx + 0.5f) * cell - half, (gy + 0.5f) * cell - half, 2, Color32.Lerp(SoilColor, OreColor, light));
                if (gx % GameSession.MinerSize != 0 || gy % GameSession.MinerSize != 0) continue;
                var deposit = session.DepositAt(gx, gy);
                if (deposit != Deposit.None) Dot((gx + 1) * cell - half, (gy + 1) * cell - half, 6, Color32.Lerp(SoilColor, deposit == Deposit.Crystal ? CrystalColor : OreColor, light));
            }
        }

        // 지금 화면에 보이는 땅. 카메라가 기울어 있어 사다리꼴이 된다
        void DrawView(Camera cam)
        {
            var corners = new Vector2Int[4];
            for (int i = 0; i < 4; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(i == 1 || i == 2 ? 1f : 0f, i < 2 ? 0f : 1f));
                var p = ray.GetPoint(-ray.origin.y / Mathf.Min(ray.direction.y, -0.05f));
                corners[i] = ToPixel(p.x, p.z);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector2Int a = corners[i], b = corners[(i + 1) % 4];
                int steps = Mathf.Max(1, Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
                for (int k = 0; k <= steps; k++) Fill(a.x + (b.x - a.x) * k / steps, a.y + (b.y - a.y) * k / steps, 1, 1, ViewColor);
            }
        }

        Vector2Int ToPixel(float x, float z) =>
            new Vector2Int(Mathf.FloorToInt((x - left) / span * Side), Mathf.FloorToInt((z - bottom) / span * Side));

        // 지도 밖에 있는 적은 가장자리에 붙여 오는 방향을 보여 준다
        void Dot(float x, float z, int size, Color32 c)
        {
            var p = ToPixel(x, z);
            Fill(Mathf.Clamp(p.x - size / 2, 0, Side - size), Mathf.Clamp(p.y - size / 2, 0, Side - size), size, size, c);
        }

        void FillCells(int gx, int gy, int w, int h, Color32 c, bool built)
        {
            if (!built) c = Color32.Lerp(SoilColor, c, 0.5f);
            float cell = session.Config.cellSize, half = session.HalfWorld;
            Vector2Int a = ToPixel(gx * cell - half, gy * cell - half), b = ToPixel((gx + w) * cell - half, (gy + h) * cell - half);
            // 한 칸짜리 시설도 눈에 띄게 최소 크기를 둔다
            Fill(a.x, a.y, Mathf.Max(4, b.x - a.x), Mathf.Max(4, b.y - a.y), c);
        }

        void Fill(int x, int y, int w, int h, Color32 c)
        {
            for (int j = Mathf.Max(0, y); j < Mathf.Min(Side, y + h); j++)
            for (int i = Mathf.Max(0, x); i < Mathf.Min(Side, x + w); i++)
                pixels[j * Side + i] = c;
        }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 고른 자리와 마우스 아래 칸, 사거리와 전력 범위, 침공 방향을 바닥에 표시한다
    public class MarkerView
    {
        static readonly Color ThreatColor = new Color(0.95f, 0.25f, 0.15f);
        static readonly Color HoverOk = new Color(0.6f, 1f, 0.6f);
        static readonly Color HoverBad = new Color(1f, 0.45f, 0.35f);
        static readonly Color HoverNoPower = new Color(1f, 0.8f, 0.3f);
        static readonly Color PowerRingColor = new Color(0.25f, 0.7f, 1f);

        readonly GameSession s;
        readonly ViewStage stage;

        readonly GameObject[] entryMarkers = new GameObject[Dirs.Count];
        readonly Renderer hoverMarker;
        readonly Renderer selectMarker;
        readonly LineRenderer rangeRing, minRing, aimRing;
        readonly List<Renderer> rockMarkers = new List<Renderer>();
        const float OutlineStep = 0.5f, OutlineWidth = 0.22f;
        readonly Mesh outlineMesh = new Mesh { name = "PowerOutline", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        readonly MeshRenderer powerOutline;
        int outlineKey;
        // IMGUI의 Repaint는 카메라 렌더 뒤라 다음 Sync에서 적용한다.
        (int x, int y, int w, int h, bool free, float range, float minRange)? previewArea;

        public MarkerView(ViewStage stage)
        {
            this.stage = stage;
            s = stage.Session;
            BuildEntries();
            hoverMarker = Flat(stage.Surface, "Hover", 0.06f, HoverOk);
            selectMarker = Flat(stage.Surface, "Selected", 0.07f, Selected);
            rangeRing = CreateRing(stage.Surface);
            minRing = CreateRing(stage.Surface);
            SetColor(minRing, ThreatColor, true);
            var outline = new GameObject("PowerOutline");
            outline.transform.SetParent(stage.Surface, false);
            outline.AddComponent<MeshFilter>().sharedMesh = outlineMesh;
            powerOutline = outline.AddComponent<MeshRenderer>();
            powerOutline.sharedMaterial = GlowMaterial;
            powerOutline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetColor(powerOutline, PowerRingColor, true);
            aimRing = CreateRing(stage.Surface);
            aimRing.startWidth = aimRing.endWidth = 0.25f;
            SetColor(aimRing, ThreatColor, true);
        }

        /// <summary>hover는 마우스 아래 격자 칸, aim은 긴급 사격을 조준하는 지점(없으면 null).</summary>
        public void Sync(Selection sel, Vector2Int? hover, Vector3? aim)
        {
            var st = s.State;
            bool threat = st.phase == Phase.Alarm || st.phase == Phase.Combat;
            for (int d = 0; d < Dirs.Count; d++)
                entryMarkers[d].SetActive(threat && System.Array.IndexOf(st.waveDirs, d) >= 0);

            aimRing.enabled = false;
            if (aim is Vector3 at) DrawRing(aimRing, V(at.x, at.z), s.Config.emergencyRadius);

            hoverMarker.enabled = hover.HasValue && aim == null;
            if (hoverMarker.enabled)
            {
                var h = hover.Value;
                hoverMarker.transform.position = stage.Cell(h.x, h.y) + Vector3.up * 0.06f;
                bool ok = s.Construction.CanBuildAt(h.x, h.y) || s.Construction.CanPlaceMinerAt(h.x, h.y) || stage.Occupied(h.x, h.y);
                SetColor(hoverMarker, ok ? HoverOk : HoverBad);
            }
            selectMarker.enabled = sel.kind == SelKind.Cell;
            rangeRing.enabled = minRing.enabled = false;
            if (sel.kind == SelKind.Cell)
            {
                var b = s.Map.BuildingAt(sel.a, sel.b);
                var miner = s.Map.MinerAt(sel.a, sel.b);
                if (b != null)
                {
                    var size = ColonyMap.SizeOf(b.type);
                    ShowFootprint(b.gx, b.gy, size.w, size.h, Selected);
                }
                else if (miner != null) ShowFootprint(miner.gx, miner.gy, ColonyMap.MinerSize, ColonyMap.MinerSize, Selected);
                else if (s.Ore.DepositAt(sel.a, sel.b) != Deposit.None)
                    ShowFootprint(sel.a, sel.b, ColonyMap.MinerSize, ColonyMap.MinerSize, Selected);
                else ShowFootprint(sel.a, sel.b, 1, 1, Selected);
                if (b != null && s.Config.Of(b.type).range > 0f)
                {
                    var (x, z) = s.Map.BuildingCenter(b);
                    ShowRing(V(x, z), s.Config.Of(b.type).range, s.Config.Of(b.type).minRange);
                }
                else if (b == null && s.Construction.CanBuildAt(sel.a, sel.b)) ShowRing(stage.Cell(sel.a, sel.b), s.Config.Of(BuildingType.Gun).range);
            }
            else if (sel.kind == SelKind.Hq && !s.State.hqLost) ShowRing(stage.Hq, s.Config.hq.range);
            SyncPowerOutline(ShowsPower(sel));
            int rocks = 0;
            // 고른 칸이 바뀐 직후에는 지난 자리의 요청이 남아 있을 수 있다
            if (previewArea is { } p && sel.kind == SelKind.Cell && !stage.Occupied(sel.a, sel.b)
                && sel.a >= p.x && sel.a < p.x + p.w && sel.b >= p.y && sel.b < p.y + p.h)
            {
                ShowFootprint(p.x, p.y, p.w, p.h, !p.free ? HoverBad : s.Power.HasPowerAt(p.x, p.y, p.w, p.h) ? HoverOk : HoverNoPower);
                rangeRing.enabled = false;
                if (p.range > 0f) ShowRing(stage.AreaCenter(p.x, p.y, p.w, p.h), p.range, p.minRange);
                for (int cy = p.y; cy < p.y + p.h; cy++)
                    for (int cx = p.x; cx < p.x + p.w; cx++)
                    {
                        if (s.Ore.RockAt(cx, cy) <= 0f) continue;
                        if (rocks == rockMarkers.Count) rockMarkers.Add(Flat(stage.Surface, "RockBlock", 0.1f, ThreatColor));
                        rockMarkers[rocks].transform.position = stage.Cell(cx, cy) + Vector3.up * 0.1f;
                        rockMarkers[rocks++].enabled = true;
                    }
            }
            for (; rocks < rockMarkers.Count; rocks++) rockMarkers[rocks].enabled = false;
            previewArea = null;
        }

        void ShowFootprint(int x, int y, int w, int h, Color color)
        {
            selectMarker.transform.position = stage.AreaCenter(x, y, w, h) + Vector3.up * 0.07f;
            selectMarker.transform.localScale = new Vector3((w - 0.06f) * s.Config.cellSize, 0.04f, (h - 0.06f) * s.Config.cellSize);
            SetColor(selectMarker, color);
        }

        /// <summary>range는 지을 건물의 사거리, minRange는 그 안쪽의 못 쏘는 거리. 없으면 0.</summary>
        public void PreviewArea(int x, int y, int w, int h, bool free, float range = 0f, float minRange = 0f) => previewArea = (x, y, w, h, free, range, minRange);

        // 지을 자리를 고르거나, 전력을 보내는 건물 또는 전력이 안 닿는 건물을 골랐을 때만 보여 준다
        bool ShowsPower(Selection sel)
        {
            if (sel.kind == SelKind.Hq) return true;
            if (sel.kind != SelKind.Cell) return false;
            var b = s.Map.BuildingAt(sel.a, sel.b);
            if (b != null) return !b.linked || s.Power.PowerRangeOf(b.type) > 0f;
            var m = s.Map.MinerAt(sel.a, sel.b);
            return m != null ? !m.linked : s.Construction.CanBuildAt(sel.a, sel.b) || s.Construction.CanPlaceMinerAt(sel.a, sel.b);
        }

        void SyncPowerOutline(bool show)
        {
            powerOutline.enabled = show;
            if (!show) return;
            var areas = new List<(float x, float z, float range)>(s.Power.PowerAreas());
            int key = areas.Count;
            foreach (var a in areas) key = key * 31 + a.GetHashCode();
            if (key == outlineKey) return;
            outlineKey = key;

            // 원을 모두 그리면 건물이 늘수록 선이 겹치므로, 다른 원 안에 든 부분은 빼고 바깥 테두리만 남긴다
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i = 0; i < areas.Count; i++)
            {
                var (x, z, range) = areas[i];
                int n = Mathf.CeilToInt(Mathf.PI * 2f * range / OutlineStep);
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n, b = (k + 1) * Mathf.PI * 2f / n, mid = (a + b) * 0.5f;
                    if (InsideOther(areas, i, x + Mathf.Cos(mid) * range, z + Mathf.Sin(mid) * range)) continue;
                    int v = points.Count;
                    foreach (float t in new[] { a, b })
                        foreach (float r in new[] { range - OutlineWidth * 0.5f, range + OutlineWidth * 0.5f })
                            points.Add(new Vector3(x + Mathf.Cos(t) * r, 0.15f, z + Mathf.Sin(t) * r));
                    faces.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                }
            }
            outlineMesh.Clear();
            outlineMesh.SetVertices(points);
            outlineMesh.SetTriangles(faces, 0);
        }

        static bool InsideOther(List<(float x, float z, float range)> areas, int self, float x, float z)
        {
            for (int i = 0; i < areas.Count; i++)
            {
                if (i == self) continue;
                float dx = x - areas[i].x, dz = z - areas[i].z;
                if (dx * dx + dz * dz < areas[i].range * areas[i].range) return true;
            }
            return false;
        }

        public void Destroy() => Kill(outlineMesh);

        void ShowRing(Vector3 center, float radius, float inner = 0f)
        {
            DrawRing(rangeRing, center, radius);
            if (inner > 0f) DrawRing(minRing, center, inner);
        }

        static void DrawRing(LineRenderer ring, Vector3 center, float radius)
        {
            ring.enabled = true;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / ring.positionCount;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0.15f, Mathf.Sin(a) * radius));
            }
        }

        Renderer Flat(Transform parent, string name, float y, Color c)
        {
            var go = Prim(PrimitiveType.Cube, parent, Vector3.up * y, new Vector3(s.Config.cellSize * 0.92f, 0.04f, s.Config.cellSize * 0.92f), c);
            go.name = name;
            Kill(go.GetComponent<Collider>());
            return go.GetComponent<Renderer>();
        }

        static LineRenderer CreateRing(Transform parent)
        {
            var go = Prim(PrimitiveType.Cube, parent, Vector3.zero, Vector3.zero, Color.white);
            go.name = "RangeRing";
            Kill(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().enabled = false;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = GlowMaterial;
            lr.loop = true;
            lr.positionCount = 48;
            lr.startWidth = lr.endWidth = 0.12f;
            SetColor(lr, new Color(1f, 0.95f, 0.5f), true);
            lr.enabled = false;
            return lr;
        }

        void BuildEntries()
        {
            var cfg = s.Config;
            for (int d = 0; d < Dirs.Count; d++)
            {
                var marker = new GameObject("Entry " + Dirs.Names[d]);
                marker.transform.SetParent(stage.Surface, false);
                marker.transform.position = V(Dirs.X[d], Dirs.Z[d]) * s.Map.HalfWorld + Vector3.up * 0.04f;
                marker.transform.rotation = Quaternion.Euler(0, d * 90f, 0);
                for (int k = -2; k <= 2; k++)
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var arm = Prim(PrimitiveType.Cube, marker.transform, Vector3.zero,
                            new Vector3(1.65f, 0.035f, 0.26f), ThreatColor);
                        arm.transform.localPosition = new Vector3(k * cfg.spawnSpread * 0.45f + sign * 0.63f, 0, 0);
                        arm.transform.localRotation = Quaternion.Euler(0, -sign * 35f, 0);
                        Kill(arm.GetComponent<Collider>());
                        arm.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                entryMarkers[d] = marker;
                marker.SetActive(false);
            }
        }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 건물 종류와 강화 단계를 한 화면에 늘어놓는 확인용 씬. 시간은 흐르지 않아 웨이브가 오지 않는다.
    [ExecuteAlways]
    public class BuildingDemo : MonoBehaviour
    {
        public ArtSet art = new ArtSet();

        [SerializeField] Transform workerDisplay;

        GameSession session;
        WorldView view;
        readonly List<(string label, Vector3 pos)> labels = new List<(string, Vector3)>();

        const int Start = 12, Ox = 32, Oy = 32;

        static readonly (BuildingType type, int level, int lx, int ly)[] Layout =
        {
            (BuildingType.Gun, 1, 0, 13), (BuildingType.Gun, 2, 5, 13),
            (BuildingType.Generator, 1, 9, 13), (BuildingType.Generator, 2, 14, 13),
            (BuildingType.Cooler, 1, 0, 1), (BuildingType.Radar, 1, 4, 1),
            (BuildingType.RepairBay, 1, 9, 1), (BuildingType.Depot, 1, 14, 1),
            (BuildingType.LandingPad, 1, 0, 6),
        };

        void OnEnable() => Rebuild();
        void OnDisable() => Clear();

#if UNITY_EDITOR
        // OnValidate 안에서는 오브젝트를 만들 수 없어 다음 에디터 틱으로 미룬다
        void OnValidate() => UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled) Rebuild();
        };
#endif

        void Rebuild()
        {
            Clear();
            // 결정맥은 원래 먼 칸에만 생기지만, 한 화면에 보이도록 시작 칸에도 두게 한다
            session = new GameSession(new GameConfig { startRegion = Start, crystalMinTier = 0 });
            var st = session.State;
            st.ore = 99999f;
            st.defenses = 9;
            session.ClaimRegion(Start + 1);
            foreach (var (type, _, lx, ly) in Layout) session.Build(Ox + lx, Oy + ly, type);
            // 시드 0 고정 매장물: 광맥 (2,12) (12,12) (12,4), 결정맥 (14,8)
            session.PlaceMiner(Ox + 12, Oy + 4);
            session.PlaceMiner(Ox + 14, Oy + 8);
            session.PlaceMiner(Ox + 19, Oy + 6);
            Advance(2.1f);
            foreach (var (_, level, lx, ly) in Layout)
                if (level > 1) session.UpgradeBuilding(session.BuildingAt(Ox + lx, Oy + ly));
            Advance(2.1f);

            view = new WorldView(session, transform, art);
            if (!Application.isPlaying) view.MarkPreview();
            SyncView();

            labels.Clear();
            foreach (var (type, level, lx, ly) in Layout)
            {
                bool leveled = type == BuildingType.Gun || type == BuildingType.Generator;
                labels.Add(($"{GameHud.NameOf(type)}{(leveled ? $" Lv{level}" : "")}", view.AreaCenter(Ox + lx, Oy + ly, GameSession.SizeOf(type).w, GameSession.SizeOf(type).h)));
            }
            labels.Add(("본부", view.Hq));
            labels.Add(("채굴기 (광맥)", view.AreaCenter(Ox + 12, Oy + 4, 2, 2)));
            labels.Add(("결정 채굴기", view.AreaCenter(Ox + 14, Oy + 8, 2, 2)));
            labels.Add(("채굴기 · 트럭", view.AreaCenter(Ox + 19, Oy + 6, 2, 2)));
            labels.Add(("광맥", view.AreaCenter(Ox + 2, Oy + 12, 2, 2)));

            var cam = Camera.main;
            if (cam != null)
            {
                var c = view.RegionCenter(Start) + new Vector3(6f, 0f, 0f);
                cam.transform.position = c + new Vector3(0f, 51f, -34f);
                cam.transform.LookAt(c);
                cam.fieldOfView = 45f;
            }
        }

        // 건설과 강화만 끝내고 웨이브 경보 전에 멈춘다
        void Advance(float seconds)
        {
            for (float t = 0f; t < seconds; t += session.Config.tick) session.Tick(session.Config.tick);
        }

        void SyncView()
        {
            // 착륙선이 내려오는 도중 모습을 보이게 도착 2초 전에 고정한다
            session.State.crewProgress = session.Config.crewInterval - 2f;
            view.Sync(default, null);
        }

        void Update()
        {
            if (Application.isPlaying && view != null) SyncView();
        }

        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null || view == null) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            foreach (var (label, pos) in labels) DrawLabel(label, pos, label == "본부" ? 13f : label == "착륙장" ? 12.5f : label == "광맥" ? 4.2f : 8.3f);
            if (workerDisplay != null) DrawLabel("작업 로봇", workerDisplay.position + Vector3.back * 3.4f, 0f);

            void DrawLabel(string label, Vector3 pos, float height)
            {
                var p = cam.WorldToScreenPoint(pos + Vector3.up * height);
                if (p.z < 0f) return;
                var size = style.CalcSize(new GUIContent(label));
                GUI.Box(new Rect(p.x - size.x / 2f, Screen.height - p.y - size.y, size.x + 8f, size.y), label, style);
            }
        }

        void Clear()
        {
            view?.Destroy();
            view = null;
            // 도메인 리로드로 참조를 잃은 이전 미리보기도 치운다
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if ((child.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(child);
            }
        }
    }
}

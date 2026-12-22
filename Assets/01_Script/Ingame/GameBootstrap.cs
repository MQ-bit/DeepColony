using DeepColony.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // Cell: a,b = 격자 좌표 / Region: a = 칸 번호
    public enum SelKind { None, Cell, Region, Hq, Mech }

    public struct Selection
    {
        public SelKind kind;
        public int a, b, c;
    }

    // 한 판을 돌리는 진입점: 고정 틱, 입력, 카메라.
    public class GameBootstrap : MonoBehaviour
    {
        const float MaxFrameDelta = 0.25f;
        // 높이 720 기준 픽셀
        const float DragThreshold = 8f;
        const float EnemyPickRadius = 28f;

        [SerializeField] PanelSettings hudPanel;
        [SerializeField] VisualTreeAsset hudLayout;
        [SerializeField] ArtSet art = new ArtSet();
        [Tooltip("메카 스펙. 여기 없는 종류는 GameConfig 기본값을 쓴다")]
        [SerializeField] MechSpec[] mechSpecs = new MechSpec[0];
        [Tooltip("건물 스펙. 비워 두면 GameConfig 기본값을 쓴다")]
        [SerializeField] HqSpec hqSpec;
        [SerializeField] MinerSpec minerSpec;
        [SerializeField] MinerSpec crystalMinerSpec;
        [SerializeField] BuildingSpec[] buildingSpecs = new BuildingSpec[0];

        [Header("Camera")]
        [SerializeField] float camPitch = 58f;
        [SerializeField] float camFov = 38f;
        [SerializeField] float surfaceDistance = 43f;
        [SerializeField] float minDistance = 12f;
        [SerializeField] float maxDistance = 108f;
        [Tooltip("휠 한 칸에 바뀌는 거리 비율")]
        [SerializeField] float zoomStep = 0.12f;
        [SerializeField] float panSpeed = 34f;
        [SerializeField] float edgeScrollPixels = 10f;
        // 에디터에서는 마우스가 Game 뷰 가장자리에 머물면 카메라가 계속 밀려 기본으로 끈다
        [SerializeField] bool edgeScrollInEditor;

        public GameSession Session { get; private set; }
        public WorldView View { get; private set; }
        public bool AimingFire { get; set; }
        public bool Paused { get; private set; }
        public Selection Sel;

        Camera cam;
        GameHud hud;
        float accumulator;
        float distance, distanceTarget;
        uint mapSeed;
        bool unfocused;
        Vector3 pan;
        Vector3 panTarget;
        Vector2Int? hover;
        public Vector2Int? Hover => hover;
        Vector2? press;

        static float PixelScale => Screen.height / 720f;

        /// <summary>끌고 있는 선택 상자(화면 픽셀, 아래가 0). 끌고 있지 않으면 null.</summary>
        public Rect? DragBox { get; private set; }

        void Awake()
        {
            cam = Camera.main;
            hud = gameObject.AddComponent<GameHud>();
            hud.Open(this, hudPanel, hudLayout);
            distance = distanceTarget = surfaceDistance;
            NewGame();
        }

        /// <summary>새 지형을 만들고 가운데 칸에 기지를 세워 바로 시작한다.</summary>
        public void NewGame()
        {
            mapSeed = (uint)System.Environment.TickCount | 1u;
            View?.Destroy();
            var config = new GameConfig { mapSeed = mapSeed };
            foreach (var spec in mechSpecs) config.mechs[(int)spec.type] = spec.stats;
            if (hqSpec) config.hq = hqSpec.stats;
            if (minerSpec) config.miner = minerSpec.stats;
            if (crystalMinerSpec) config.crystalMiner = crystalMinerSpec.stats;
            foreach (var spec in buildingSpecs) config.buildings[(int)spec.type] = spec.stats;
            Session = new GameSession(config);
            View = new WorldView(Session, transform, art);
            Sel = default;
            AimingFire = false;
            press = null;
            DragBox = null;
            accumulator = 0f;
            pan = panTarget = View.Hq;
            SetPaused(false);
        }

        // 연출은 Time.deltaTime으로 움직이므로 시간 배율까지 멈춰야 화면이 함께 선다
        public void SetPaused(bool on)
        {
            Paused = on && !Session.Over;
            Time.timeScale = Paused ? 0f : 1f;
            press = null;
            DragBox = null;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            View?.Destroy();
        }

        void Update()
        {
            HandleInput();
            // 밀린 시간을 한꺼번에 적용하지 않도록 프레임당 시간을 자른다
            if (!unfocused && !Paused)
            {
                accumulator += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDelta);
                float tick = Session.Config.tick;
                while (accumulator >= tick)
                {
                    Session.Tick(tick);
                    accumulator -= tick;
                }
            }
            foreach (var n in Session.Notices) hud.Toast(n);
            Session.Notices.Clear();
            View.Sync(Sel, hover);
            UpdateCamera();
        }

#if !UNITY_EDITOR
        void OnApplicationFocus(bool focus) => unfocused = !focus;
        void OnApplicationPause(bool pause) => unfocused = pause;
#endif

        // 적이 들어올 방향이 보이게 카메라를 옮긴다
        public void FocusDir(int dir)
        {
            panTarget = ClampPan(View.SpawnCenter(dir));
        }

        public void FocusAt(float x, float z) => panTarget = ClampPan(new Vector3(x, 0f, z));

        void HandleInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.pKey.wasPressedThisFrame) SetPaused(!Paused);
            hover = null;
            if (Paused) return;
            // 메카를 골라 둔 채 우클릭하면 취소 대신 이동 명령이다
            bool order = mouse != null && mouse.rightButton.wasPressedThisFrame && !AimingFire && View.MechSelection.Count > 0;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame && !order))
                ClearSelection();
            HandlePan(kb, mouse);
            if (mouse == null || Session.Over)
            {
                press = null;
                DragBox = null;
                return;
            }

            var pos = mouse.position.ReadValue();
            bool add = kb != null && kb.shiftKey.isPressed;
            // 끌다가 HUD 위에서 놓아도 선택이 끝나도록 HUD 검사보다 먼저 처리한다
            if (DragSelect(mouse, pos, add) || hud.IsPointerOver(pos)) return;
            // 휠 한 칸 값이 플랫폼마다 달라(Windows 120, WebGL 등) 방향만 쓴다
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f)
                distanceTarget = Mathf.Clamp(distanceTarget * (1f - Mathf.Sign(wheel) * zoomStep), minDistance, maxDistance);
            bool hit = Physics.Raycast(cam.ScreenPointToRay(pos), out var info, 1000f);
            var click = hit ? info.collider.GetComponent<Clickable>() : null;
            if (click != null && click.kind == ClickKind.Ground && View.PointToCell(info.point, out int hx, out int hy) &&
                Session.State.regions[Session.Map.RegionOfCell(hx, hy)].claimed && !Session.Map.IsReservedCell(hx, hy))
                hover = new Vector2Int(hx, hy);

            if (order)
            {
                var enemy = View.EnemyAt(cam, pos, EnemyPickRadius * PixelScale);
                if (enemy != null) OrderAttack(enemy);
                else if (hit) OrderMove(info.point);
                return;
            }

            if (AimingFire)
            {
                if (!mouse.leftButton.wasPressedThisFrame) return;
                if (click == null) { ClearSelection(); return; }
                var err = Session.Battle.EmergencyFire(info.point.x, info.point.z);
                if (err != null) hud.Toast(err);
                else View.Explosion(info.point);
                AimingFire = false;
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame) press = pos;
            // 끌면 상자 선택이 되므로 클릭은 버튼을 뗄 때 처리한다
            if (press == null || !mouse.leftButton.wasReleasedThisFrame) return;
            press = null;
            if (click == null) { ClearSelection(); return; }

            if (click.kind == ClickKind.Mech)
            {
                ClickMech(click.id, add);
                return;
            }
            View.MechSelection.Clear();
            switch (click.kind)
            {
                case ClickKind.Hq:
                    Sel = new Selection { kind = SelKind.Hq };
                    break;
                case ClickKind.Ground:
                    ClickGround(info.point);
                    break;
            }
        }

        // 누른 자리에서 문턱보다 멀리 끌면 상자가 되고, 놓으면 그 안의 메카를 고른다
        bool DragSelect(Mouse mouse, Vector2 pos, bool add)
        {
            // 창이 포커스를 잃으면 버튼을 뗀 순간을 놓칠 수 있다
            if (!mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame)
            {
                press = null;
                DragBox = null;
            }
            if (press == null) return false;
            var from = press.Value;
            if (DragBox == null && Vector2.Distance(from, pos) < DragThreshold * PixelScale)
            {
                // HUD 위에서 놓은 클릭은 지면 클릭으로 이어지지 않으므로 여기서 버린다
                if (!mouse.leftButton.isPressed && hud.IsPointerOver(pos)) press = null;
                return false;
            }
            var min = Vector2.Min(from, pos);
            var box = new Rect(min, Vector2.Max(from, pos) - min);
            DragBox = box;
            if (mouse.leftButton.isPressed) return true;
            press = null;
            DragBox = null;
            var before = new System.Collections.Generic.List<Mech>(View.MechSelection);
            if (!add) View.MechSelection.Clear();
            View.SelectMechsIn(cam, box);
            // 빈 땅을 끌었을 때 고른 부대가 풀리지 않게 한다
            if (View.MechSelection.Count == 0) View.MechSelection.UnionWith(before);
            else Sel = new Selection { kind = SelKind.Mech };
            return true;
        }

        void ClearSelection()
        {
            Sel = default;
            press = null;
            DragBox = null;
            AimingFire = false;
            View.MechSelection.Clear();
        }

        void ClickMech(int id, bool add)
        {
            var m = View.MechById(id);
            if (m == null) return;
            if (!add) View.MechSelection.Clear();
            if (add && View.MechSelection.Contains(m)) View.MechSelection.Remove(m);
            else View.MechSelection.Add(m);
            Sel = View.MechSelection.Count > 0 ? new Selection { kind = SelKind.Mech } : default;
        }

        void OrderMove(Vector3 point)
        {
            Session.Squad.OrderMove(View.MechSelection, point.x, point.z);
            View.MoveMarker(point);
        }

        void OrderAttack(Enemy e)
        {
            foreach (var m in View.MechSelection) Session.Squad.OrderAttack(m, e);
            View.AttackMarker(e);
        }

        void ClickGround(Vector3 point)
        {
            if (!View.PointToCell(point, out int gx, out int gy)) { Sel = default; return; }
            (gx, gy) = Session.Ore.MinerOrigin(gx, gy);
            int region = Session.Map.RegionOfCell(gx, gy);
            var r = Session.State.regions[region];
            if (!r.claimed)
                Sel = new Selection { kind = SelKind.Region, a = region };
            else if (Session.Map.IsReservedCell(gx, gy))
                Sel = new Selection { kind = SelKind.Hq };
            else
                Sel = new Selection { kind = SelKind.Cell, a = gx, b = gy };
        }

        void HandlePan(Keyboard kb, Mouse mouse)
        {
            var dir = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
                if (kb.spaceKey.wasPressedThisFrame) { panTarget = View.Hq; distanceTarget = surfaceDistance; }
            }
            if (mouse != null && Application.isFocused && (!Application.isEditor || edgeScrollInEditor))
            {
                var p = mouse.position.ReadValue();
                bool inside = p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
                if (inside)
                {
                    if (p.x < edgeScrollPixels) dir.x -= 1f;
                    if (p.x > Screen.width - edgeScrollPixels) dir.x += 1f;
                    if (p.y < edgeScrollPixels) dir.y -= 1f;
                    if (p.y > Screen.height - edgeScrollPixels) dir.y += 1f;
                }
            }
            if (dir != Vector2.zero)
                panTarget = ClampPan(panTarget + new Vector3(dir.x, 0f, dir.y).normalized * panSpeed * Time.unscaledDeltaTime);
        }

        Vector3 ClampPan(Vector3 p)
        {
            // 맵 끝 절벽이 화면 가장자리에 걸리도록 가장자리보다 두 칸 안쪽까지만 움직인다
            float lim = Session.Map.HalfWorld - Session.Config.cellSize * 2f;
            return new Vector3(Mathf.Clamp(p.x, -lim, lim), 0f, Mathf.Clamp(p.z, -lim, lim));
        }

        void UpdateCamera()
        {
            float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            pan = Vector3.Lerp(pan, panTarget, k);
            distance = Mathf.Lerp(distance, distanceTarget, k);
            PlaceCamera(cam, pan, distance);
        }

        public void PlaceCamera(Camera target) => PlaceCamera(target, Vector3.zero, surfaceDistance);

        void PlaceCamera(Camera target, Vector3 focus, float dist)
        {
            // 세로로 좁은 화면에서도 같은 가로 폭이 보이게 한다
            dist *= Mathf.Max(1f, (16f / 9f) / target.aspect);
            target.orthographic = false;
            target.fieldOfView = camFov;
            target.transform.rotation = Quaternion.Euler(camPitch, 0f, 0f);
            target.transform.position = focus - target.transform.forward * dist;
            WorldView.ApplyHaze(target, dist);
        }

        public ArtSet Art => art;

#if UNITY_EDITOR
        void OnValidate()
        {
            if (!Application.isPlaying && TryGetComponent<EditModePreview>(out var preview)) preview.RequestRebuild();
        }
#endif
    }
}

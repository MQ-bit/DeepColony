using DeepColony.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepColony.Game
{
    // Cell: a,b = 격자 좌표 / Region, Shaft: a = 칸 번호 / Tile: a = 칸, b,c = 광산 좌표
    public enum SelKind { None, Cell, Region, Hq, Shaft, Tile }

    public struct Selection
    {
        public SelKind kind;
        public int a, b, c;
    }

    // 한 판을 돌리는 진입점: 고정 틱, 입력, 카메라, 화면 전환.
    public class GameBootstrap : MonoBehaviour
    {
        const float MaxFrameDelta = 0.25f;

        [SerializeField] Font hudFont;
        [SerializeField] ArtSet art = new ArtSet();

        [Header("Camera")]
        [SerializeField] float camPitch = 58f;
        [SerializeField] float camFov = 38f;
        [SerializeField] float surfaceDistance = 27f;
        [SerializeField] float mineDistance = 24f;
        [SerializeField] float panSpeed = 20f;
        [SerializeField] float edgeScrollPixels = 10f;
        // 에디터에서는 마우스가 Game 뷰 가장자리에 머물면 카메라가 계속 밀려 기본으로 끈다
        [SerializeField] bool edgeScrollInEditor;

        public GameSession Session { get; private set; }
        public WorldView View { get; private set; }
        public int ViewMine { get; private set; } = -1;
        public int LastMine { get; private set; }
        public bool ChoosingSite { get; private set; } = true;
        public bool AimingFire { get; set; }
        public Selection Sel;

        Camera cam;
        GameHud hud;
        float accumulator;
        uint mapSeed;
        bool paused;
        Vector3 pan;
        Vector3 panTarget;
        Vector2Int? hover;

        void Awake()
        {
            cam = Camera.main;
            cam.backgroundColor = new Color(0.08f, 0.05f, 0.06f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            hud = gameObject.AddComponent<GameHud>();
            hud.Game = this;
            hud.font = hudFont;
            ChooseSite();
        }

        /// <summary>새 지형으로 착륙 지점 고르기 화면을 연다.</summary>
        public void ChooseSite()
        {
            mapSeed = (uint)System.Environment.TickCount | 1u;
            StartSession(new GameConfig().startRegion);
            ChoosingSite = true;
        }

        public void Land(int region)
        {
            StartSession(region);
            ChoosingSite = false;
        }

        void StartSession(int region)
        {
            View?.Destroy();
            Session = new GameSession(new GameConfig { startRegion = region, mapSeed = mapSeed });
            View = new WorldView(Session, transform, art);
            Sel = default;
            ViewMine = -1;
            LastMine = region;
            AimingFire = false;
            accumulator = 0f;
            pan = panTarget = View.Hq;
        }

        void Update()
        {
            if (!ChoosingSite)
            {
                HandleInput();
                // 밀린 시간을 한꺼번에 적용하지 않도록 프레임당 시간을 자른다
                if (!paused)
                {
                    accumulator += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDelta);
                    float tick = Session.Config.tick;
                    while (accumulator >= tick)
                    {
                        Session.Tick(tick);
                        accumulator -= tick;
                    }
                }
            }
            foreach (var n in Session.Notices) hud.Toast(n);
            Session.Notices.Clear();
            View.Sync(ViewMine, Sel, ViewMine < 0 && !ChoosingSite ? hover : null);
            UpdateCamera();
        }

#if !UNITY_EDITOR
        void OnApplicationFocus(bool focus) => paused = !focus;
        void OnApplicationPause(bool pause) => paused = pause;
#endif

        public void ShowSurface()
        {
            ViewMine = -1;
            Sel = default;
        }

        public void ShowMine(int region)
        {
            if (!Session.State.regions[region].claimed) return;
            ViewMine = region;
            LastMine = region;
            Sel = default;
            AimingFire = false;
        }

        // 지상 화면으로 돌아가 적이 들어올 방향이 보이게 카메라를 옮긴다
        public void FocusDir(int dir)
        {
            ShowSurface();
            panTarget = ClampPan(View.Hq + new Vector3(Dirs.X[dir], 0f, Dirs.Z[dir]) * Session.Config.spawnDistance * 0.55f);
        }

        public void ToggleView()
        {
            if (ViewMine < 0) ShowMine(LastMine);
            else ShowSurface();
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) ToggleView();
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                Sel = default;
                AimingFire = false;
            }
            HandlePan(kb, mouse);
            hover = null;
            if (mouse == null || Session.Over) return;

            var pos = mouse.position.ReadValue();
            if (hud.IsPointerOver(pos)) return;
            bool hit = Physics.Raycast(cam.ScreenPointToRay(pos), out var info, 1000f);
            var click = hit ? info.collider.GetComponent<Clickable>() : null;
            if (click != null && click.kind == ClickKind.Ground && View.PointToCell(info.point, out int hx, out int hy) &&
                Session.State.regions[Session.RegionOfCell(hx, hy)].claimed && !Session.IsReservedCell(hx, hy))
                hover = new Vector2Int(hx, hy);

            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (click == null) { Sel = default; return; }

            if (AimingFire)
            {
                if (click.kind != ClickKind.Tile)
                {
                    var err = Session.EmergencyFire(info.point.x, info.point.z);
                    if (err != null) hud.Toast(err);
                    AimingFire = false;
                }
                return;
            }

            switch (click.kind)
            {
                case ClickKind.Hq:
                    Sel = new Selection { kind = SelKind.Hq };
                    break;
                case ClickKind.Tile:
                    ClickTile(click.a, click.b, click.c);
                    break;
                case ClickKind.Ground:
                    ClickGround(info.point);
                    break;
            }
        }

        void ClickGround(Vector3 point)
        {
            if (!View.PointToCell(point, out int gx, out int gy)) { Sel = default; return; }
            int region = Session.RegionOfCell(gx, gy);
            var r = Session.State.regions[region];
            if (!r.claimed)
                Sel = new Selection { kind = SelKind.Region, a = region };
            else if (Session.IsReservedCell(gx, gy))
                Sel = region == Session.State.startRegion ? new Selection { kind = SelKind.Hq } : new Selection { kind = SelKind.Shaft, a = region };
            else
                Sel = new Selection { kind = SelKind.Cell, a = gx, b = gy };
        }

        void HandlePan(Keyboard kb, Mouse mouse)
        {
            if (ViewMine >= 0) return;
            var dir = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
                if (kb.spaceKey.wasPressedThisFrame) panTarget = View.Hq;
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
            float lim = Session.HalfWorld;
            return new Vector3(Mathf.Clamp(p.x, -lim, lim), 0f, Mathf.Clamp(p.z, -lim, lim));
        }

        void ClickTile(int region, int x, int y)
        {
            var t = Session.State.regions[region].mine.At(x, y);
            if (!t.open)
            {
                var err = Session.Dig(region, x, y);
                if (err != null) hud.Toast(err);
                Sel = default;
                return;
            }
            Sel = new Selection { kind = SelKind.Tile, a = region, b = x, c = y };
        }

        void UpdateCamera()
        {
            pan = Vector3.Lerp(pan, panTarget, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            PlaceCamera(cam, ViewMine, pan);
        }

        public void PlaceCamera(Camera target, int viewMine) => PlaceCamera(target, viewMine, Vector3.zero);

        void PlaceCamera(Camera target, int viewMine, Vector3 surfaceFocus)
        {
            Vector3 focus = viewMine < 0 ? surfaceFocus : WorldView.MineOrigin(viewMine);
            float dist = viewMine < 0 ? surfaceDistance : mineDistance;
            // 세로로 좁은 화면에서도 같은 가로 폭이 보이게 한다
            dist *= Mathf.Max(1f, (16f / 9f) / target.aspect);
            target.orthographic = false;
            target.fieldOfView = camFov;
            target.transform.rotation = Quaternion.Euler(camPitch, 0f, 0f);
            target.transform.position = focus - target.transform.forward * dist;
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

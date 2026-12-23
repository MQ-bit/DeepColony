using System.Collections.Generic;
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

    // 한 판을 돌리는 진입점: 고정 틱과 선택 입력.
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

        [SerializeField] CameraRig rig = new CameraRig();

        public GameSession Session { get; private set; }
        public WorldView View { get; private set; }
        public bool AimingFire { get; set; }
        public bool Paused { get; private set; }
        /// <summary>게임이 흐르는 배속. 1 아니면 2.</summary>
        public int Speed { get; private set; } = 1;
        public Selection Sel;

        Camera cam;
        GameHud hud;
        SoundManager sound;
        AutoSave autoSave;
        float accumulator;
        uint mapSeed;
        bool unfocused;
        Vector2Int? hover;
        public Vector2Int? Hover => hover;
        Vector2? press;
        Vector3? aim;

        static float PixelScale => Screen.height / 720f;

        /// <summary>끌고 있는 선택 상자(화면 픽셀, 아래가 0). 끌고 있지 않으면 null.</summary>
        public Rect? DragBox { get; private set; }

        void Awake()
        {
            cam = Camera.main;
            sound = gameObject.AddComponent<SoundManager>();
            hud = gameObject.AddComponent<GameHud>();
            hud.Open(this, hudPanel, hudLayout);
            rig.Open(cam);
            Begin(RunSave.Resuming ? RunSave.Open() : null);
            RunSave.Resuming = false;
        }

        /// <summary>새 지형을 만들고 가운데 칸에 기지를 세워 바로 시작한다.</summary>
        public void NewGame() => Begin(null);

        // 이어 할 때는 둘러보고 시작하게 멈춰 둔다
        void Begin(GameState saved)
        {
            mapSeed = (uint)System.Environment.TickCount | 1u;
            View?.Destroy();
            var config = new GameConfig { mapSeed = mapSeed };
            foreach (var spec in mechSpecs) config.mechs[(int)spec.type] = spec.stats;
            if (hqSpec) config.hq = hqSpec.stats;
            if (minerSpec) config.miner = minerSpec.stats;
            if (crystalMinerSpec) config.crystalMiner = crystalMinerSpec.stats;
            foreach (var spec in buildingSpecs) config.buildings[(int)spec.type] = spec.stats;
            GameData.Tables?.Apply(config);
            Session = new GameSession(config, saved);
            autoSave = new AutoSave(Session);
            View = new WorldView(Session, transform, art);
            Sel = default;
            AimingFire = false;
            press = null;
            DragBox = null;
            accumulator = 0f;
            rig.Enter(View.Stage);
            SetPaused(saved != null);
        }

        // 연출은 Time.deltaTime으로 움직이므로 시간 배율까지 멈춰야 화면이 함께 선다
        public void SetPaused(bool on)
        {
            Paused = on && !Session.Over;
            Time.timeScale = Paused ? 0f : Speed;
            press = null;
            DragBox = null;
        }

        public void ToggleSpeed()
        {
            Speed = 3 - Speed;
            if (!Paused) Time.timeScale = Speed;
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
                accumulator += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDelta) * Speed;
                float tick = Session.Config.tick;
                while (accumulator >= tick)
                {
                    Session.Tick(tick);
                    accumulator -= tick;
                }
                autoSave.Step();
            }
            foreach (var n in Session.Notices) hud.Toast(n);
            Session.Notices.Clear();
            View.Sync(Sel, hover, aim);
            sound.Sync(Session);
            rig.Update();
        }

#if !UNITY_EDITOR
        void OnApplicationFocus(bool focus) => unfocused = !focus;
        void OnApplicationPause(bool pause) => unfocused = pause;
#endif

        // 적이 들어올 방향이 보이게 카메라를 옮긴다
        public void FocusDir(int dir) => rig.FocusAt(View.Stage.SpawnCenter(dir));

        public void FocusAt(float x, float z) => rig.FocusAt(new Vector3(x, 0f, z));

        void HandleInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.pKey.wasPressedThisFrame) SetPaused(!Paused);
            if (kb != null && kb.fKey.wasPressedThisFrame) ToggleSpeed();
            if (kb != null && kb.mKey.wasPressedThisFrame) SoundManager.ToggleMute();
            hover = null;
            aim = null;
            // Esc는 한 번에 한 단계만 물러난다: 열린 창, 일시정지, 조준과 선택 순
            bool escape = kb != null && kb.escapeKey.wasPressedThisFrame && !hud.Back();
            if (Paused)
            {
                if (escape) SetPaused(false);
                return;
            }
            bool right = mouse != null && mouse.rightButton.wasPressedThisFrame;
            // 메카를 골라 둔 채 우클릭하면 취소 대신 이동 명령이다
            bool order = right && !AimingFire && View.Mechs.Picked.Count > 0;
            // 조준을 취소할 때 골라 둔 메카까지 풀리지 않게 한다
            if (AimingFire && (escape || right)) AimingFire = false;
            else if (escape || (right && !order && !hud.IsPointerOver(mouse.position.ReadValue()))) ClearSelection();
            rig.Pan(kb, mouse);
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
            rig.Zoom(mouse.scroll.ReadValue().y);
            var ray = cam.ScreenPointToRay(pos);
            bool hit = Physics.Raycast(ray, out var info, 1000f);
            var click = hit ? info.collider.GetComponent<Clickable>() : null;
            var site = View.SiteAt(ray, hit ? info.distance : 1000f);
            hover = site is Vector2Int c ? (Session.Map.IsReservedCell(c.x, c.y) ? null : site) : BuildableCell(click, info.point);

            if (order)
            {
                var enemy = View.Monsters.At(cam, pos, EnemyPickRadius * PixelScale);
                if (enemy != null) OrderAttack(enemy);
                else if (hit) OrderMove(info.point);
                return;
            }
            if (AimingFire)
            {
                if (hit) aim = info.point;
                if (mouse.leftButton.wasPressedThisFrame) FireAt(click, info.point);
                return;
            }
            if (mouse.leftButton.wasPressedThisFrame) press = pos;
            // 끌면 상자 선택이 되므로 클릭은 버튼을 뗄 때 처리한다
            if (press == null || !mouse.leftButton.wasReleasedThisFrame) return;
            press = null;
            if (site is Vector2Int at)
            {
                View.Mechs.Picked.Clear();
                SelectCell(at.x, at.y);
            }
            else Select(click, info.point, add);
        }

        // 개척한 구역 안에서 본부 자리가 아닌 칸
        Vector2Int? BuildableCell(Clickable click, Vector3 point)
        {
            if (click == null || click.kind != ClickKind.Ground || !View.Stage.PointToCell(point, out int x, out int y)) return null;
            if (!Session.State.regions[Session.Map.RegionOfCell(x, y)].claimed || Session.Map.IsReservedCell(x, y)) return null;
            return new Vector2Int(x, y);
        }

        void FireAt(Clickable click, Vector3 point)
        {
            if (click == null) return;
            var err = Session.Battle.EmergencyFire(point.x, point.z);
            if (err != null) hud.Reject(err);
            else
            {
                View.Bursts.Explosion(point);
                SoundManager.Play(Sfx.Emergency);
            }
            AimingFire = false;
        }

        void Select(Clickable click, Vector3 point, bool add)
        {
            if (click == null) { ClearSelection(); return; }
            if (click.kind == ClickKind.Mech) { ClickMech(click.id, add); return; }
            View.Mechs.Picked.Clear();
            if (click.kind == ClickKind.Hq) Sel = new Selection { kind = SelKind.Hq };
            else if (click.kind == ClickKind.Ground) ClickGround(point);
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
            var before = new List<Mech>(View.Mechs.Picked);
            if (!add) View.Mechs.Picked.Clear();
            View.Mechs.PickIn(cam, box);
            // 빈 땅을 끌었을 때 고른 부대가 풀리지 않게 한다
            if (View.Mechs.Picked.Count == 0) View.Mechs.Picked.UnionWith(before);
            else Sel = new Selection { kind = SelKind.Mech };
            return true;
        }

        void ClearSelection()
        {
            Sel = default;
            press = null;
            DragBox = null;
            AimingFire = false;
            View.Mechs.Picked.Clear();
        }

        void ClickMech(int id, bool add)
        {
            var m = View.Mechs.ById(id);
            if (m == null) return;
            if (!add) View.Mechs.Picked.Clear();
            if (add && View.Mechs.Picked.Contains(m)) View.Mechs.Picked.Remove(m);
            else View.Mechs.Picked.Add(m);
            Sel = View.Mechs.Picked.Count > 0 ? new Selection { kind = SelKind.Mech } : default;
        }

        void OrderMove(Vector3 point)
        {
            Session.Squad.OrderMove(View.Mechs.Picked, point.x, point.z);
            View.Mechs.MoveMarker(point);
        }

        void OrderAttack(Enemy e)
        {
            foreach (var m in View.Mechs.Picked) Session.Squad.OrderAttack(m, e);
            View.Mechs.AttackMarker(e);
        }

        void ClickGround(Vector3 point)
        {
            if (!View.Stage.PointToCell(point, out int gx, out int gy)) { Sel = default; return; }
            SelectCell(gx, gy);
        }

        void SelectCell(int gx, int gy)
        {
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

        public void PlaceCamera(Camera target) => rig.Place(target);

        public ArtSet Art => art;

#if UNITY_EDITOR
        void OnValidate()
        {
            if (!Application.isPlaying && TryGetComponent<EditModePreview>(out var preview)) preview.RequestRebuild();
        }
#endif
    }
}

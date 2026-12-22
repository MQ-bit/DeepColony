using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // shortcut: IMGUI로 만든 임시 HUD. Web 빌드에서 한글을 보이려면 font에 한글 TTF를 지정해야 한다.
    public class GameHud : MonoBehaviour
    {
        const float RefHeight = 720f;
        const float ToastSeconds = 3.5f;
        const float MapSize = 180f;

        public GameBootstrap Game;
        public Font font;

        readonly MiniMap miniMap = new MiniMap();
        readonly List<Rect> blockers = new List<Rect>();
        readonly List<(string text, float until)> toasts = new List<(string, float)>();
        float scale = 1f;
        float lastHp = -1f;
        float hurtUntil;
        string tip;
        GUIStyle label, big, center, bar;

        GameSession S => Game.Session;
        GameState St => Game.Session.State;
        GameConfig C => Game.Session.Config;

        public void Toast(string text) => toasts.Add((text, Time.unscaledTime + ToastSeconds));

        public bool IsPointerOver(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x / scale, (Screen.height - screenPos.y) / scale);
            foreach (var r in blockers) if (r.Contains(p)) return true;
            return false;
        }

        void Styles()
        {
            if (label != null) return;
            if (font != null) GUI.skin.font = font;
            label = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            big = new GUIStyle(label) { fontSize = 34, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            bar = new GUIStyle(GUI.skin.box);
            GUI.skin.button.fontSize = 14;
            GUI.skin.button.richText = true;
            GUI.skin.box.fontSize = 14;
        }

        void OnGUI()
        {
            if (Game == null || S == null) return;
            Styles();
            if (Event.current.type == EventType.Layout) blockers.Clear();
            scale = Screen.height / RefHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = RefHeight;

            if (lastHp >= 0f && St.hp < lastHp)
            {
                hurtUntil = Time.unscaledTime + 1f;
                // 끝난 뒤에는 건물이 하나도 없어서 본부가 맞을 때의 기지를 보고 조언한다
                tip = DefeatTip();
            }
            lastHp = St.hp;

            if (Game.Paused)
            {
                DrawTopBar(w);
                DrawPause(w, h);
                return;
            }
            DrawDragBox();
            DrawGroundTip();
            DrawDirMarkers();
            DrawTopBar(w);
            DrawMiniMap();
            DrawThreatButton(w);
            DrawGoal(w);
            if (!S.Over && GUI.Button(new Rect(w - 116f, 30f, 104f, 24f), "일시정지 (P)")) Game.SetPaused(true);
            DrawCombatPanel(w, h, DrawSelection(h));
            DrawToasts(w);
            GUI.Label(new Rect(0f, h - 24f, w, 22f), Game.AimingFire ? "<color=#ffd040>긴급 사격: 지상의 목표 지점을 클릭 (우클릭 취소)</color>" : "좌클릭 선택  ·  드래그 메카 선택  ·  메카 선택 후 우클릭 이동·적 공격  ·  우클릭/Esc 취소  ·  WASD 이동, 휠 확대·축소, Space 본부  ·  P 일시정지", center);
            if (S.Over) DrawEnd(w, h);
        }

        Rect Block(Rect r)
        {
            blockers.Add(r);
            return r;
        }

        void DrawTopBar(float w)
        {
            GUI.Box(Block(new Rect(0f, 0f, w, 58f)), GUIContent.none);
            string hpColor = Time.unscaledTime < hurtUntil ? "#ff5040" : "#ffffff";
            string power = S.PowerUsed >= S.PowerSupply ? $"<color=#ffb040>{S.PowerUsed}/{S.PowerSupply}</color>" : $"{S.PowerUsed}/{S.PowerSupply}";
            string stored = S.BatteryCapacity > 0f ? $" (저장 {Mathf.FloorToInt(St.stored)}/{S.BatteryCapacity:0})" : "";
            int left = Mathf.CeilToInt(S.SecondsToSwitch);
            string day = S.IsNight ? $"<color=#8fb4ff>밤</color> {left / 60}:{left % 60:00}" : $"<color=#ffd76a>낮</color> {left / 60}:{left % 60:00}";
            string hq = St.hqLost ? $"<color=#ff5040><b>본부 파괴</b></color> (남은 건물 {St.buildings.Count + St.miners.Count})" : $"<color={hpColor}><b>본부 {Mathf.CeilToInt(St.hp)}/{S.HqMaxHp}</b></color>";
            GUI.Label(new Rect(12f, 6f, w, 24f),
                $"{hq}     생존 <b>{Clock(St.survived)}</b>     " +
                $"광물 <b>{Mathf.FloorToInt(St.ore)}</b> (+{S.OreIncome:0.#}/초)     " +
                $"결정 <b>{St.crystals}</b>     ⚡ 전력 {power}{stored}     {day}     로봇 {S.CrewTotal}/{S.CrewCap} (페라이트 {S.IdleCrew}, 채굴기 {S.CrewUsed}, 건설 {S.Builders}, 메카 {S.CrewInMechs}{(St.crewOff > 0 ? $", <color=#ffb040>전력 부족 정지 {St.crewOff}</color>" : "")})     방어 {St.defenses}회", label);

            float vib = Mathf.Clamp01(St.vibration / C.alarmThreshold);
            var barRect = new Rect(12f, 32f, 220f, 18f);
            GUI.Box(barRect, GUIContent.none, bar);
            var old = GUI.color;
            GUI.color = Color.Lerp(new Color(0.4f, 0.9f, 0.4f), new Color(1f, 0.3f, 0.2f), vib);
            GUI.DrawTexture(new Rect(barRect.x + 2f, barRect.y + 2f, (barRect.width - 4f) * vib, barRect.height - 4f), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(240f, 30f, w - 240f, 24f), $"진동 {Mathf.FloorToInt(St.vibration)}/{C.alarmThreshold}   {StatusText()}", label);
        }

        string StatusText()
        {
            switch (St.phase)
            {
                case Phase.Mining:
                    string t = float.IsInfinity(S.SecondsToAlarm) ? "경보 대기" : $"경보까지 {Mathf.CeilToInt(S.SecondsToAlarm)}초";
                    if (S.HasRadar) t += $"   레이더: 다음 침공 {GameSession.DirText(S.NextDirs)}쪽";
                    if (S.DisasterActive) t += $"   <color=#ff9040>지반 진동! 채굴기 진동 ×{C.disasterNoiseMul}</color>";
                    else if (S.DisasterWarning) t += $"   <color=#ffd040>지반 진동 {Mathf.CeilToInt(C.disasterDelay - St.sinceMaintenance)}초 전</color>";
                    return t;
                case Phase.Alarm:
                    return $"<color=#ff6040><b>경보 {Mathf.CeilToInt(S.PhaseRemaining)}초</b> — {GameSession.DirText(St.waveDirs)}쪽 {St.waveSize}마리</color>";
                case Phase.Combat:
                    return $"<color=#ff6040><b>침공 중</b> — 남은 적 {St.enemies.Count + St.spawnQueue.Count}</color>";
                case Phase.Maintenance:
                    return $"<color=#80ff90>정비 {Mathf.CeilToInt(S.PhaseRemaining)}초</color>" + (S.HasRadar ? $"   레이더: 다음 침공 {GameSession.DirText(S.NextDirs)}쪽" : "");
                default:
                    return "";
            }
        }

        string RegionName(int region)
        {
            var r = St.regions[region];
            return $"{(char)('A' + r.x)}{C.regionsPerSide - r.y}";
        }

        void DrawMiniMap()
        {
            var r = Block(new Rect(12f, 66f, MapSize + 8f, MapSize + 28f));
            GUI.Box(r, GUIContent.none);
            miniMap.Draw(new Rect(r.x + 4f, r.y + 4f, MapSize, MapSize), Game);
            GUI.Label(new Rect(r.x, r.yMax - 25f, r.width, 24f), MiniMap.Legend, center);
        }

        void DrawThreatButton(float w)
        {
            bool threat = St.phase == Phase.Alarm || St.phase == Phase.Combat;
            if (threat && St.waveDirs.Length > 0 &&
                GUI.Button(Block(new Rect(w - 260f, 66f, 248f, 30f)), $"⚠ {GameSession.DirText(St.waveDirs)}쪽 위협 — 보기"))
                Game.FocusDir(St.waveDirs[0]);
        }

        // 화면 밖 방향은 가장자리에 방위 표시를 붙여 알린다
        void DrawDirMarkers()
        {
            var cam = Camera.main;
            bool threat = St.phase == Phase.Alarm || St.phase == Phase.Combat;
            float vw = Screen.width / scale, vh = RefHeight;
            for (int i = 0; i < Dirs.Count; i++)
            {
                bool hot = threat && System.Array.IndexOf(St.waveDirs, i) >= 0;
                if (!hot) continue;
                var sp = cam.WorldToScreenPoint(Game.View.SpawnCenter(i) + Vector3.up);
                var p = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
                if (sp.z < 0f) p = new Vector2(vw - p.x, vh - p.y);
                bool off = sp.z < 0f || p.x < 40f || p.x > vw - 40f || p.y < 110f || p.y > vh - 60f;
                p.x = Mathf.Clamp(p.x, 40f, vw - 40f);
                p.y = Mathf.Clamp(p.y, 110f, vh - 60f);
                int count = St.enemies.FindAll(e => e.dir == i).Count;
                string arrow = off ? new[] { "▲", "▶", "▼", "◀" }[i] + " " : "";
                GUI.Label(new Rect(p.x - 50f, p.y - 12f, 100f, 24f), $"<color=#ff5040><b>{arrow}{Dirs.Names[i]} {count}</b></color>", center);
            }
        }

        void DrawDragBox()
        {
            if (Game.DragBox is not Rect d || Event.current.type != EventType.Repaint) return;
            var r = new Rect(d.x / scale, (Screen.height - d.yMax) / scale, d.width / scale, d.height / scale);
            GUI.color = new Color(0.45f, 1f, 0.55f, 0.18f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.45f, 1f, 0.55f, 0.9f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // 그린 패널의 자리를 돌려준다. 선택이 없으면 빈 Rect
        Rect DrawSelection(float h)
        {
            if (Game.Sel.kind == SelKind.None) return default;
            bool menu = Game.Sel.kind == SelKind.Cell && S.CanBuildAt(Game.Sel.a, Game.Sel.b);
            var picked = Game.Sel.kind == SelKind.Cell ? S.BuildingAt(Game.Sel.a, Game.Sel.b)?.type : null;
            bool bay = picked == BuildingType.RepairBay, hq = picked == BuildingType.Hq || (Game.Sel.kind == SelKind.Hq && !St.hqLost);
            float ph = menu ? 420f : bay ? 300f : hq ? 350f : 220f, pw = menu || bay ? 490f : 370f;
            var r = Block(new Rect(12f, h - ph - 30f, pw, ph));
            GUI.Box(r, GUIContent.none);
            GUILayout.BeginArea(new Rect(r.x + 10f, r.y + 8f, r.width - 20f, r.height - 16f));
            switch (Game.Sel.kind)
            {
                case SelKind.Cell: CellPanel(Game.Sel.a, Game.Sel.b); break;
                case SelKind.Region: RegionPanel(Game.Sel.a); break;
                case SelKind.Hq: HqPanel(); break;
                case SelKind.Mech: MechPanel(); break;
            }
            GUILayout.EndArea();
            return r;
        }

        void Do(string err)
        {
            if (err != null) Toast(err);
        }

        string PowerAfter(int extra)
        {
            int left = S.PowerSupply - S.PowerCommitted() - extra;
            return left >= 0 ? $"남은 전력 {left}" : $"<color=#ffb040>⚡ 전력 {-left} 부족 — 정지 상태로 설치</color>";
        }

        static readonly BuildingType[] BuildOrder =
        {
            BuildingType.Gun, BuildingType.Solar, BuildingType.Battery, BuildingType.Relay, BuildingType.Cooler, BuildingType.Radar,
            BuildingType.RepairBay, BuildingType.Depot, BuildingType.LandingPad, BuildingType.Hq,
        };

        string EffectOf(BuildingType t)
        {
            var b = C.Of(t);
            switch (t)
            {
                case BuildingType.Gun: return $"초당 {S.GunDps(1):0.#} 피해, 사거리 {b.range}";
                case BuildingType.Solar: return $"전력 낮 +{b.solarDay} · 밤 +{b.solarNight}";
                case BuildingType.Battery: return $"남는 전력 {b.batteryCapacity:0} 저장, 부족할 때 +{b.batteryOutput}";
                case BuildingType.Relay: return $"전력 영역을 반경 {b.powerRange:0}만큼 넓힘";
                case BuildingType.Cooler: return $"채굴 진동 -{b.noiseCut * 100f:0}%, 침공이 늦게 옴";
                case BuildingType.Radar: return $"경보 +{b.alarmBonus}초 (한 번만), 침공 방향·먼 적 표시";
                case BuildingType.RepairBay: return $"메카 생산, 가까운 메카 수리 (+{b.repairHps} HP/초)";
                case BuildingType.Depot: return $"가까운 채굴기 속도 +{100f * (b.digSpeed - 1f):0}% (한 번만)";
                case BuildingType.Hq: return $"전력 +{C.hq.power}, 로봇 생산과 연구";
                default: return $"로봇·메카 인구 상한 +{b.crewCap}";
            }
        }

        void CellPanel(int gx, int gy)
        {
            var b = S.BuildingAt(gx, gy);
            var miner = S.MinerAt(gx, gy);
            if (miner != null)
            {
                MinerPanel(miner);
                return;
            }
            if (S.RockAt(gx, gy) > 0f)
            {
                GUILayout.Label($"<b>페라이트</b> — 남은 광물 {S.RockAt(gx, gy) * S.BonusOf(Research.Mining):0}", label);
                GUILayout.Label("노는 로봇이 다 캐면 이 자리에 지을 수 있습니다", label);
                return;
            }
            if (b == null && S.LevelAt(gx, gy) > 0)
            {
                GUILayout.Label("암반 대지 — 위에는 지을 수 없습니다", label);
                return;
            }
            if (b == null)
            {
                int region = S.RegionOfCell(gx, gy);
                var deposit = S.DepositAt(gx, gy);
                string place = deposit == Deposit.Vein ? $"<b>황금 페라이트</b> — 채굴기 생산 ×{S.VeinBonus(region)}, 다른 시설은 못 지음"
                    : deposit == Deposit.Crystal ? $"<b>제노 결정맥</b> — 결정 채굴기만 설치 (결정 1개/{C.crystalMiner.crystalInterval}초)"
                    : S.GroundAt(gx, gy) < 1f ? $"다 캔 자리 — 칸 {RegionName(region)}"
                    : $"빈 자리 — 칸 {RegionName(region)}";
                GUILayout.Label(place + (S.HasPowerAt(gx, gy, 1, 1) ? $" · 남은 전력 {S.PowerSupply - S.PowerCommitted()}" : " · <color=#ffb040>전력 영역 밖 — 중계기로 이으세요</color>"), label);
                if (S.CanPlaceMinerAt(gx, gy)) GUILayout.Label($"채굴기 매장량 <b>{GroundText(deposit == Deposit.Crystal, S.ReserveAt(gx, gy))}</b>", label);
                if (deposit == Deposit.None) GUILayout.Label("선택 칸에서 오른쪽과 위로 확장 · 버튼 위에서 부지 확인", label);
                MinerButton(gx, gy, region, deposit);
                if (deposit != Deposit.None) return;
                foreach (var t in BuildOrder)
                {
                    int p = S.PowerOf(t);
                    string power = p > 0 ? $" · ⚡{p}" : "";
                    var size = GameSession.SizeOf(t);
                    bool fits = S.CanBuildAt(gx, gy, t);
                    GUI.enabled = fits;
                    if (GUILayout.Button($"<b>{GameSession.NameOf(t)}</b> {size.w}×{size.h} · {S.CostOf(t)}{power} — {EffectOf(t)}")) Do(S.Build(gx, gy, t));
                    PreviewButton(gx, gy, size.w, size.h, fits);
                }
                GUI.enabled = true;
                return;
            }
            FacilityHeader($"{GameSession.NameOf(b.type)}{(b.type == BuildingType.Gun || b.type == BuildingType.Solar ? $" Lv{b.level}" : "")}", b.Built, b.linked, SiteState(b.builder, b.walk, b.build), b.Active, b.harm, S.MaxHpOf(b));
            var stats = C.Of(b.type);
            switch (b.type)
            {
                case BuildingType.Gun:
                    GUILayout.Label($"초당 {S.GunDps(b.level):0.#} 피해 · 사거리 {stats.range} · 전력 {S.PowerOf(b)}", label);
                    GUI.enabled = b.Built && b.level == 1;
                    if (GUILayout.Button($"강화  (광물 {stats.upgradeOre} · 결정 {stats.upgradeCrystal}, 전력 +{stats.upgradePower}, 초당 {S.GunDps(2):0.#})")) Do(S.UpgradeBuilding(b));
                    break;
                case BuildingType.Solar:
                    GUILayout.Label($"지금 전력 +{S.SolarOf(b)} (낮 +{stats.solarDay * b.level} · 밤 +{stats.solarNight * b.level})", label);
                    GUI.enabled = b.Built && b.level == 1;
                    if (GUILayout.Button($"강화  (광물 {stats.upgradeOre}, 출력 2배)")) Do(S.UpgradeBuilding(b));
                    break;
                case BuildingType.Battery:
                    GUILayout.Label($"저장 {Mathf.FloorToInt(St.stored)}/{S.BatteryCapacity:0} (저장소 전체) · 부족할 때 +{stats.batteryOutput}", label);
                    break;
                case BuildingType.Cooler:
                    GUILayout.Label($"{EffectOf(b.type)} (모두 합쳐 -{100f * (1f - S.NoiseLeft):0}%) · 전력 {S.PowerOf(b)}", label);
                    break;
                case BuildingType.Depot:
                    GUILayout.Label($"가까운 채굴기 {St.miners.FindAll(m => m.Active && S.DepotFor(m) == b).Count}대가 {100f * (stats.digSpeed - 1f):0}% 빨리 캠 · 전력 {S.PowerOf(b)}", label);
                    break;
                case BuildingType.RepairBay:
                    GUILayout.Label(EffectOf(b.type) + $" · 전력 {S.PowerOf(b)}", label);
                    ProductionPanel(b);
                    break;
                case BuildingType.Hq:
                    GUILayout.Label(EffectOf(b.type), label);
                    GUI.enabled = b.Active;
                    CommandPanel();
                    break;
                default:
                    GUILayout.Label(EffectOf(b.type) + (S.PowerOf(b) > 0 ? $" · 전력 {S.PowerOf(b)}" : ""), label);
                    break;
            }
            GUI.enabled = true;
            if (!S.IsPassive(b.type))
            {
                GUI.enabled = b.Built;
                if (GUILayout.Button(b.enabled ? "정지" : "가동")) Do(S.SetBuildingEnabled(b, !b.enabled));
                GUI.enabled = true;
            }
            if (GUILayout.Button($"철거  (광물 {Mathf.FloorToInt(b.spent / 2f)}{(S.CrystalRefundOf(b) > 0 ? $" · 결정 {S.CrystalRefundOf(b)}" : "")} 환급)"))
            {
                S.DemolishBuilding(b);
                Game.Sel = default;
            }
        }

        static string SiteState(bool builder, float walk, float build) =>
            !builder ? "<color=#ffb040>작업 로봇 대기 — 채굴기를 세우면 로봇이 빠집니다</color>"
            : walk > 0f ? $"<color=#ffd040>로봇 이동 중 {Mathf.CeilToInt(walk)}초 + 건설 {build:0}초</color>"
            : $"<color=#ffd040>건설 중 {build:0.0}초</color>";

        void FacilityHeader(string name, bool built, bool linked, string site, bool running, float harm, float maxHp)
        {
            string state = !built ? site : !linked ? "<color=#ffb040>전력 영역 밖</color>" : running ? "<color=#80ff90>가동</color>" : "<color=#aaaaaa>정지</color>";
            string hp = $"내구 {Mathf.CeilToInt(maxHp - harm)}/{maxHp:0}";
            GUILayout.Label($"<b>{name}</b>  {state}  {(harm > 0f ? $"<color=#ffb040>{hp}</color>" : hp)}", label);
        }

        void RegionPanel(int region)
        {
            var r = St.regions[region];
            string title = S.LandscapeOf(region) switch
            {
                Landscape.Plain => "평원 · 넓은 건설 부지",
                Landscape.Ridge => $"암릉 · 채굴 진동 {C.ridgeNoiseScale:0%}",
                Landscape.OreBelt => $"황금 페라이트 지대 · 광맥 생산 ×{S.VeinBonus(region)}",
                Landscape.Wreck => $"추락선 · 개척 시 광물 +{S.Salvage(region)}",
                _ => "착륙지"
            };
            GUILayout.Label($"<b>{RegionName(region)} · {title}</b>", label);
            string crystal = r.tier >= C.crystalMinTier ? " · 제노 결정맥 1" : "";
            GUILayout.Label($"등급 {r.tier + 1} · 황금 페라이트 {S.DepositsIn(region, Deposit.Vein).Count}{crystal} · 기본 {C.tierRate[r.tier]}/초", label);
            if (!S.IsClaimable(region))
            {
                GUILayout.Label("개척한 칸과 붙어 있어야 개척할 수 있습니다.", label);
                return;
            }
            GUILayout.Label($"조건: 침공 방어 {C.claimDefenses[r.tier]}회 ({St.defenses}회) · 광물 {C.claimCost[r.tier]}", label);
            GUILayout.Label($"채굴 진동 {S.BaseNoise(region):0.##}/초", label);
            if (GUILayout.Button($"개척  (광물 {C.claimCost[r.tier]})"))
            {
                var err = S.ClaimRegion(region);
                Do(err);
                if (err == null) Game.Sel = default;
            }
        }

        void PreviewButton(int gx, int gy, int width, int height, bool fits)
        {
            if (Event.current.type == EventType.Repaint && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                Game.View.PreviewArea(gx, gy, width, height, fits);
        }

        void MinerButton(int gx, int gy, int region, Deposit deposit)
        {
            bool fits = S.CanPlaceMinerAt(gx, gy);
            GUI.enabled = fits;
            if (deposit == Deposit.Crystal)
            {
                if (GUILayout.Button($"<b>결정 채굴기</b> 2×2 · {C.crystalMiner.ore} · ⚡{C.crystalMiner.power} — 로봇 1")) Do(S.PlaceMiner(gx, gy));
            }
            else
            {
                int tier = St.regions[region].tier;
                float rate = C.tierRate[tier] * (deposit == Deposit.Vein ? S.VeinBonus(region) : 1f) * S.BonusOf(Research.Mining);
                if (GUILayout.Button($"<b>채굴기</b> {C.miner.ore} · ⚡{C.miner.power} — 광물 +{rate:0.#}/초, 진동 +{S.BaseNoise(region):0.##}/초, 로봇 1")) Do(S.PlaceMiner(gx, gy));
            }
            PreviewButton(gx, gy, GameSession.MinerSize, GameSession.MinerSize, fits);
            GUI.enabled = true;
            if (!fits && deposit != Deposit.None) GUILayout.Label("채굴기용 2×2 빈 부지가 필요합니다.", label);
        }

        static string GroundText(bool crystal, float amount) => crystal ? $"결정 {amount:0}" : $"{amount:0}";

        // 채굴기를 놓을 자리를 고르는 동안 커서 옆에 그 자리의 매장량을 보여 준다
        void DrawGroundTip()
        {
            if (!(Game.Hover is Vector2Int h) || Game.AimingFire || Game.View.MechSelection.Count > 0) return;
            var miner = S.MinerAt(h.x, h.y);
            if (miner == null && !S.CanPlaceMinerAt(h.x, h.y)) return;
            string text = miner != null ? $"남은 양 {GroundText(miner.crystal, S.ReserveOf(miner))}"
                : $"매장량 {GroundText(S.DepositAt(h.x, h.y) == Deposit.Crystal, S.ReserveAt(h.x, h.y))}";
            var at = Event.current.mousePosition;
            var r = new Rect(at.x + 14f, at.y + 10f, 110f, 22f);
            GUI.Box(r, GUIContent.none);
            GUI.Label(r, text, center);
        }

        void MinerPanel(Miner m)
        {
            FacilityHeader(m.crystal ? "결정 채굴기" : $"채굴기 Lv{m.level}{(m.onVein ? " (황금 페라이트)" : "")}", m.Built, m.linked, SiteState(m.builder, m.walk, m.build), m.Active, m.harm, S.MaxHpOf(m));
            GUILayout.Label(m.crystal
                ? $"남은 결정 {S.ReserveOf(m):0} · 결정 1개/{C.crystalMiner.crystalInterval / S.DigSpeedOf(m):0.#}초 · 진동 {S.NoiseOf(m):0.#}/초 · 전력 {S.PowerOf(m)}"
                : $"남은 양 {S.ReserveOf(m):0} · 광물 +{S.OreRateOf(m):0.#}/초{(m.level > 1 ? $" · 결정 1개/{C.miner.crystalInterval / S.DigSpeedOf(m):0}초" : "")} · 진동 {S.NoiseOf(m):0.#}/초 · 전력 {S.PowerOf(m)}", label);
            if (!m.crystal)
            {
                if (m.level == 1) GUILayout.Label($"깊이 파면 생산 ×{C.miner.upgradeOutputMul}, 남은 양 ×{C.miner.upgradeYieldMul}, 결정 1개/{C.miner.crystalInterval:0}초, 대신 진동 ×{C.miner.upgradeNoiseMul}", label);
                GUI.enabled = m.Built && m.level == 1;
                if (GUILayout.Button(m.level == 1 ? $"깊이 파기  (광물 {C.miner.upgradeOre}, 전력 +{C.miner.upgradePower})" : "깊이 파는 중")) Do(S.UpgradeMiner(m));
            }
            GUI.enabled = m.Built;
            if (GUILayout.Button(m.enabled ? "정지 (진동 멈춤)" : "가동")) Do(S.SetMinerEnabled(m, !m.enabled));
            GUI.enabled = true;
            if (GUILayout.Button($"철거  (광물 {Mathf.FloorToInt(m.spent / 2f)} 환급)"))
            {
                S.DemolishMiner(m);
                Game.Sel = default;
            }
        }

        static readonly string[] MechInfo = { "원거리 기관포", "근접 방패, 적을 막고 공격을 끌어옴", "범위 화염" };

        void ProductionPanel(Building b)
        {
            foreach (MechType t in System.Enum.GetValues(typeof(MechType)))
            {
                int i = (int)t;
                GUI.enabled = b.Built && b.queue.Count < C.mechQueueMax;
                if (GUILayout.Button($"<b>{GameSession.NameOf(t)}</b>  광물 {C.mechs[i].ore}{(C.mechs[i].crystal > 0 ? $" · 결정 {C.mechs[i].crystal}" : "")} · 로봇 {C.mechs[i].crew} · ⚡{C.mechs[i].power} — {MechInfo[i]}")) Do(S.QueueMech(b, t));
            }
            GUI.enabled = true;
            if (b.queue.Count == 0) return;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < b.queue.Count; i++)
            {
                var t = b.queue[i];
                string progress = i == 0 ? $" {Mathf.FloorToInt(100f * b.produce / C.mechs[(int)t].buildTime)}%" : "";
                if (GUILayout.Button($"{GameSession.NameOf(t)}{progress} ✕", GUILayout.Width(140f))) S.CancelMech(b, i);
            }
            GUILayout.EndHorizontal();
            if (!b.Active) GUILayout.Label("<color=#ffb040>공장이 멈춰 생산도 멈췄습니다</color>", label);
        }

        void MechPanel()
        {
            var sel = Game.View.MechSelection;
            if (sel.Count == 0) { Game.Sel = default; return; }
            GUILayout.Label($"<b>메카 {sel.Count}기</b>  — 우클릭 이동·공격 · Shift 추가", label);
            int shown = 0;
            foreach (var m in sel)
            {
                if (shown++ == 5)
                {
                    GUILayout.Label($"외 {sel.Count - 5}기", label);
                    break;
                }
                int i = (int)m.type;
                string state = m.Active ? (m.moving ? (m.attackId != 0 ? "<color=#ff9060>추격</color>" : "이동 중") : S.TargetOf(m) != null ? "<color=#ff9060>교전</color>" : "대기") : "<color=#ffb040>전력 부족 정지</color>";
                GUILayout.Label($"{GameSession.NameOf(m.type)}  HP {Mathf.CeilToInt(m.hp)}/{m.maxHp:0} · 사거리 {C.mechs[i].range} · ⚡{C.mechs[i].power} · {state}", label);
            }
        }

        void HqPanel()
        {
            if (St.hqLost)
            {
                GUILayout.Label("<b>본부</b>  부서졌습니다. 이 자리나 다른 칸에 추가 본부를 지을 수 있습니다", label);
                GUILayout.Label("남은 건물이 모두 부서지면 게임이 끝납니다", label);
                return;
            }
            GUILayout.Label($"<b>본부</b>  HP {Mathf.CeilToInt(St.hp)}/{S.HqMaxHp} · 기본포 초당 {S.HqCannonDps:0.#} (사거리 {C.hq.range})", label);
            string cd = St.repairCooldown > 0f ? $" — {Mathf.CeilToInt(St.repairCooldown)}초" : "";
            if (GUILayout.Button($"수리 +{C.repairHp}  (광물 {C.repairCost}){cd}")) Do(S.Repair());
            CommandPanel();
        }

        void CommandPanel()
        {
            if (GUILayout.Button($"작업 로봇 생산  (광물 {S.WorkerCost}, {C.crewTime}초) — {S.CrewTotal}/{S.CrewCap}기")) Do(S.QueueWorker());
            GUILayout.Label($"로봇 유지 전력 ⚡{C.crewPower}씩 · {C.freeCrew}기까지는 본부가 충전", label);
            if (St.crewQueue.Count > 0)
            {
                GUILayout.BeginHorizontal();
                for (int i = 0; i < St.crewQueue.Count; i++)
                    if (GUILayout.Button(i == 0 ? $"{Mathf.FloorToInt(100f * St.crewProgress / C.crewTime)}% ✕" : "대기 ✕", GUILayout.Width(64f))) S.CancelWorker(i);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("<b>연구</b>  사는 즉시 적용", label);
            foreach (Research r in System.Enum.GetValues(typeof(Research)))
            {
                float bonus = 100f * (S.BonusOf(r) - 1f);
                string crystals = S.CrystalsOf(r) > 0 ? $" · 결정 {S.CrystalsOf(r)}" : "";
                if (GUILayout.Button($"{GameSession.NameOf(r)}  +{bonus:0}% → <b>+{bonus + 100f * C.researchStep:0}%</b>  (광물 {S.CostOf(r):0}{crystals})")) Do(S.BuyResearch(r));
            }
        }

        void DrawCombatPanel(float w, float h, Rect selection)
        {
            // 좁은 화면에서는 선택 패널과 겹치므로 그 위로 올린다
            float y = selection.xMax + 8f > w - 232f ? selection.y - 114f : h - 136f;
            var r = Block(new Rect(w - 232f, y, 220f, 106f));
            GUI.Box(r, GUIContent.none);
            string cd = St.emergencyCooldown > 0f ? $" ({Mathf.CeilToInt(St.emergencyCooldown)}초)" : "";
            GUI.Label(new Rect(r.x + 8f, r.y + 4f, r.width, 22f), $"긴급 사격 — 반경 {C.emergencyRadius} 안 {S.EmergencyDamage:0} 피해{cd}", label);
            GUI.enabled = St.emergencyCooldown <= 0f;
            if (GUI.Button(new Rect(r.x + 8f, r.y + 30f, 204f, 30f), Game.AimingFire ? "목표 지점 클릭…" : "긴급 사격 조준")) Game.AimingFire = !Game.AimingFire;
            GUI.enabled = true;
            if (GUI.Button(new Rect(r.x + 8f, r.y + 68f, 204f, 30f), "방어 우선 (포탑 켜기)")) S.DefensePriority();
        }

        void DrawToasts(float w)
        {
            toasts.RemoveAll(t => t.until < Time.unscaledTime);
            float y = 140f;
            for (int i = Mathf.Max(0, toasts.Count - 4); i < toasts.Count; i++, y += 28f)
            {
                var r = new Rect(w / 2f - 220f, y, 440f, 26f);
                GUI.Box(r, GUIContent.none);
                GUI.Label(r, toasts[i].text, center);
            }
        }

        void DrawGoal(float w)
        {
            if (S.GoalText == null || S.Over) return;
            var r = new Rect(w / 2f - 220f, 66f, 440f, 30f);
            GUI.Box(r, GUIContent.none);
            GUI.Label(r, $"<color=#ffd76a><b>목표 {St.goal + 1}/{GameSession.GoalCount}</b></color>   {S.GoalText}", center);
        }

        void DrawPause(float w, float h)
        {
            var r = Block(new Rect(0f, 0f, w, h));
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, 58f, w, h - 58f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, h / 2f - 80f, w, 50f), "일시정지", big);
            if (GUI.Button(new Rect(w / 2f - 90f, h / 2f, 180f, 40f), "계속하기 (P)")) Game.SetPaused(false);
        }

        void DrawEnd(float w, float h)
        {
            var r = Block(new Rect(0f, 0f, w, h));
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(0f, h / 2f - 140f, w, 50f), "모든 건물 파괴", big);
            string stats = $"생존 {Clock(St.survived)}   ·   채굴량 {Mathf.FloorToInt(St.totalOreMined)}   ·   방어 {St.defenses}회";
            GUI.Label(new Rect(0f, h / 2f - 70f, w, 26f), stats, center);
            GUI.Label(new Rect(0f, h / 2f - 40f, w, 26f), $"마지막 피해: {St.lastDamageCause}", center);
            GUI.Label(new Rect(0f, h / 2f - 12f, w, 26f), $"다음 판에는: {tip}", center);
            if (GUI.Button(new Rect(w / 2f - 90f, h / 2f + 40f, 180f, 40f), "새 게임"))
            {
                Game.NewGame();
                lastHp = -1f;
                toasts.Clear();
            }
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        string DefeatTip()
        {
            if (!St.buildings.Exists(b => b.type == BuildingType.Gun)) return "첫 경보가 울리면 그 방향 본부 앞에 기관포를 지으세요";
            if (St.buildings.Exists(b => b.type == BuildingType.Gun && b.Built && !b.enabled)) return "전력이 모자라면 '방어 우선'으로 포탑을 켜세요";
            if (St.buildings.FindAll(b => b.type == BuildingType.Gun).Count < 3) return "적은 사방에서 옵니다. 본부 둘레에 기관포를 고르게 두세요";
            return "정비 시간에 본부를 수리하고 긴급 사격을 아껴 두세요";
        }
    }
}

using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 시설이 돌아가는 모습과 부서져 가는 모습. 규칙 값은 읽기만 한다
    public partial class WorldView
    {
        // 남은 체력 비율이 이 값 밑으로 내려가면 연기, 작은 불, 큰 불 순서로 번진다
        const float SmokeAt = 0.85f, FireAt = 0.6f, BlazeAt = 0.3f;

        static readonly Color ThinSmoke = new Color(0.55f, 0.5f, 0.47f, 0.45f), ThickSmoke = new Color(0.1f, 0.09f, 0.09f, 0.75f);
        static readonly Color FireCore = new Color(1f, 0.86f, 0.35f, 1f), FireEdge = new Color(1f, 0.36f, 0.06f, 0.9f);
        static readonly Color SteamColor = new Color(0.93f, 0.97f, 1f, 0.75f), SunColor = new Color(1f, 0.93f, 0.55f, 0.95f);
        static readonly Color WeldColor = new Color(0.65f, 0.88f, 1f, 1f), PowerColor = new Color(0.12f, 0.62f, 1f, 1f);
        static readonly Color LampRed = new Color(1f, 0.25f, 0.18f, 1f), LampAmber = new Color(1f, 0.7f, 0.2f, 1f), LampGreen = new Color(0.35f, 1f, 0.45f, 1f);
        static readonly Color SteelColor = new Color(0.62f, 0.67f, 0.73f);
        static readonly Color LampOff = new Color(0.12f, 0.13f, 0.15f);

        ParticleSystem smoke, glow;

        static bool Due(float period, float offset) => Mathf.Repeat(Time.time + offset, period) < Time.deltaTime;

        void SyncBuildingFx()
        {
            if (!Application.isPlaying) return;
            if (smoke == null)
            {
                smoke = CreateAir("Smoke", 0.45f, 1.5f, 0f);
                glow = CreateAir("Glow", 1f, 0.25f, -50f);
            }
            foreach (var kv in buildingObjs)
            {
                var b = kv.Key;
                float seed = b.gx * 0.37f + b.gy * 0.61f;
                if (b.Active || (b.Built && s.IsPassive(b.type))) Operate(b, kv.Value, seed);
                if (b.harm > 0f) Burn(BodyBounds(kv.Value), 1f - b.harm / s.MaxHpOf(b), seed);
            }
            foreach (var kv in minerObjs)
                if (kv.Key.harm > 0f) Burn(BodyBounds(kv.Value), 1f - kv.Key.harm / s.Config.minerHp, kv.Key.id * 0.37f);
            float side = GameSession.HqSize * s.Config.cellSize;
            Burn(new Bounds(new Vector3(Hq.x, hqTop.y * 0.4f, Hq.z), new Vector3(side, hqTop.y * 0.8f, side)), s.State.hp / s.Config.hqMaxHp, 0f);
        }

        // 덧붙인 번개 선이나 로봇 팔까지 재면 효과 자리가 밀려나므로 첫 자식인 본체만 잰다
        static Bounds BodyBounds(GameObject go) => WorldBounds(go.transform.GetChild(0).gameObject);

        void Operate(Building b, GameObject go, float seed)
        {
            var at = go.transform.position;
            var size = GameSession.SizeOf(b.type);
            float w = size.w * s.Config.cellSize, h = size.h * s.Config.cellSize;
            switch (b.type)
            {
                case BuildingType.Gun:
                    if (gunHeads.TryGetValue(b, out var head) && s.TargetOf(b) == null)
                        head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.Euler(0f, 60f * Mathf.Sin(Time.time * 0.7f + seed), 0f), 60f * Time.deltaTime);
                    break;
                case BuildingType.Solar:
                    // 햇빛이 패널로 모여들고, 모인 전기가 저장소로 흘러간다. 밤에는 발전하지 않으므로 멈춘다
                    if (Daylight < 0.3f) break;
                    var panel = at + Vector3.up * (BodyBounds(go).size.y * 0.8f);
                    if (Due(0.06f, seed))
                    {
                        var from = new Vector3(Random.Range(-0.6f, 0.6f) * w, Random.Range(1.6f, 2.6f), Random.Range(-0.6f, 0.6f) * h);
                        Blow(glow, panel + from, -from / 0.7f, 0.95f, 0.7f, SunColor);
                    }
                    if (Due(0.9f, seed)) Blow(glow, panel, Vector3.zero, w * 0.8f, 0.45f, SunColor);
                    Flow(panel, PowerSink(at), seed);
                    break;
                case BuildingType.Battery:
                    ShowCharge(go, w);
                    break;
                case BuildingType.Cooler:
                    if (!Due(0.22f, seed)) break;
                    int can = Mathf.FloorToInt((Time.time + seed) / 0.22f) % 4;
                    var vent = new Vector3(can % 2 == 0 ? -0.22f : 0.22f, 0f, can < 2 ? -0.22f : 0.22f) * w;
                    Blow(smoke, at + vent + Vector3.up * BodyBounds(go).size.y, Drift(1.9f), w * 0.3f, 1.5f, SteamColor);
                    break;
                case BuildingType.Radar:
                    bool alert = s.State.phase == Phase.Alarm || s.State.phase == Phase.Combat || s.State.phase == Phase.Final;
                    go.transform.Rotate(0f, (alert ? 200f : 60f) * Time.deltaTime, 0f);
                    if (Due(alert ? 0.4f : 1.2f, seed))
                        Blow(glow, at + Vector3.up * BodyBounds(go).size.y, Vector3.zero, 1.4f, alert ? 0.35f : 0.7f, LampRed);
                    break;
                case BuildingType.RepairBay:
                    Assemble(go, w, h, b.queue.Count > 0 || s.State.hp < s.Config.hqMaxHp, seed);
                    break;
                case BuildingType.Depot:
                    StorePower(go, w, seed);
                    break;
                case BuildingType.LandingPad:
                    if (!Due(0.14f, seed)) break;
                    float turn = Mathf.Floor((Time.time + seed) / 0.14f) * Mathf.PI / 4f;
                    Blow(glow, at + new Vector3(Mathf.Cos(turn) * w * 0.42f, BodyBounds(go).size.y + 0.2f, Mathf.Sin(turn) * h * 0.42f), Vector3.zero, 1.3f, 0.7f, LampAmber);
                    break;
            }
        }

        Vector3 PowerSink(Vector3 from)
        {
            var sink = new Vector3(Hq.x, 1f, Hq.z);
            float best = float.MaxValue;
            foreach (var kv in buildingObjs)
            {
                var to = kv.Value.transform.position;
                if (kv.Key.type != BuildingType.Battery || !kv.Key.Built || (to - from).sqrMagnitude >= best) continue;
                best = (to - from).sqrMagnitude;
                sink = to + Vector3.up;
            }
            return sink;
        }

        void Flow(Vector3 from, Vector3 to, float seed)
        {
            float u = Mathf.Repeat(Time.time + seed, 2.2f) / (Vector3.Distance(from, to) / 14f);
            if (u < 1f && Due(0.025f, 0f)) Blow(glow, Vector3.Lerp(from, to, u) + Vector3.up * (1.2f * Mathf.Sin(u * Mathf.PI)), Vector3.zero, 0.85f, 0.4f, PowerColor);
        }

        // 전기가 지붕을 감아 돌며 가운데로 모이고 번개가 튄다
        void StorePower(GameObject go, float w, float seed)
        {
            var core = go.transform.position + Vector3.up * (BodyBounds(go).size.y + 0.3f);
            float spin = (Time.time + seed) * 4f, reach = 1f - Mathf.Repeat(Time.time + seed, 1.6f) / 1.6f;
            if (Due(0.03f, 0f))
                for (int i = 0; i < 3; i++)
                {
                    float angle = spin + i * Mathf.PI * 2f / 3f;
                    Blow(glow, core + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (w * 0.6f * reach), Vector3.zero, 0.8f, 0.5f, PowerColor);
                }
            if (Due(0.4f, seed)) Blow(glow, core, Vector3.zero, w * (0.9f - 0.5f * reach), 0.6f, PowerColor);

            var found = go.transform.Find("Arc");
            var arc = found != null ? found.GetComponent<LineRenderer>() : CreateArc(go.transform);
            arc.enabled = Mathf.Repeat(Time.time + seed, 0.8f) < 0.4f;
            if (!arc.enabled || !Due(0.06f, 0f)) return;
            float side = Random.Range(0f, Mathf.PI * 2f);
            var end = core + new Vector3(Mathf.Cos(side) * w * 0.5f, -0.8f, Mathf.Sin(side) * w * 0.5f);
            for (int i = 0; i < arc.positionCount; i++)
            {
                float u = i / (arc.positionCount - 1f);
                arc.SetPosition(i, Vector3.Lerp(core, end, u) + Random.insideUnitSphere * (0.45f * Mathf.Sin(u * Mathf.PI)));
            }
        }

        LineRenderer CreateArc(Transform parent)
        {
            var arc = new GameObject("Arc").AddComponent<LineRenderer>();
            arc.transform.SetParent(parent, false);
            arc.sharedMaterial = rangeRing.sharedMaterial;
            arc.positionCount = 7;
            arc.widthMultiplier = 0.16f;
            SetColor(arc, new Color(0.35f, 0.95f, 2.2f));
            arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return arc;
        }

        // 로봇 팔 두 개가 부품을 한 단씩 쌓으며 용접한다. 만들거나 고칠 것이 없으면 멈춰 있다
        void Assemble(GameObject go, float w, float h, bool working, float seed)
        {
            var at = go.transform.position;
            var arms = go.transform.Find("Arms");
            if (arms == null)
            {
                arms = new GameObject("Arms").transform;
                arms.SetParent(go.transform, false);
                for (int i = 0; i < 2; i++)
                {
                    var joint = new GameObject("Arm").transform;
                    joint.SetParent(arms, false);
                    joint.position = at + new Vector3(i == 0 ? -2.7f : 2.7f, 0f, -h * 0.5f);
                    Kill(Prim(PrimitiveType.Cube, joint, joint.position + Vector3.up * 1.1f, new Vector3(0.35f, 2.2f, 0.35f), LampAmber).GetComponent<Collider>());
                    var boom = new GameObject("Boom").transform;
                    boom.SetParent(joint, false);
                    boom.position = joint.position + Vector3.up * 2.2f;
                    Kill(Prim(PrimitiveType.Cube, boom, boom.position + Vector3.forward * 0.9f, new Vector3(0.28f, 0.28f, 1.8f), LampAmber).GetComponent<Collider>());
                }
            }
            const int Layers = 4;
            var stack = go.transform.Find("Stack");
            if (stack == null)
            {
                stack = new GameObject("Stack").transform;
                stack.SetParent(go.transform, false);
                for (int i = 0; i < Layers; i++)
                    Kill(Prim(PrimitiveType.Cube, stack, at + new Vector3(0f, 0.2f + i * 0.36f, -h * 0.5f - 0.35f), Vector3.one, SteelColor).GetComponent<Collider>());
            }
            float built = working ? Mathf.Repeat((Time.time + seed) / 1.3f, Layers + 1f) : 0f;
            for (int i = 0; i < Layers; i++)
            {
                var layer = stack.GetChild(i);
                float grow = Mathf.Clamp01((built - i) * 2f);
                layer.gameObject.SetActive(grow > 0f);
                layer.localScale = new Vector3(1.7f - i * 0.28f, 0.34f, 1f - i * 0.12f) * grow;
                SetColor(layer.GetComponent<Renderer>(), i % 2 == 0 ? SteelColor : LampAmber);
            }
            if (working && built > Layers && Due(0.12f, 0f)) Blow(glow, stack.GetChild(1).position, Vector3.zero, 2.6f, 0.4f, WeldColor);
            for (int i = 0; i < 2; i++)
            {
                var boom = arms.GetChild(i).GetChild(1);
                foreach (var r in arms.GetChild(i).GetComponentsInChildren<MeshRenderer>()) SetColor(r, LampAmber);
                if (!working) continue;
                // 한 곳을 지지고 나서 다음 자리로 옮겨야 조립하는 것처럼 보인다
                float beat = (Time.time + seed) / 1.3f + i * 0.5f, step = Mathf.Floor(beat), move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((beat - step) / 0.35f));
                var pose = Quaternion.Slerp(ArmPose(step - 1f, i), ArmPose(step, i), move);
                boom.localRotation = pose;
                if (move < 1f) continue;
                var tip = boom.position + boom.forward * 1.9f;
                if (Due(0.05f, 0f)) Blow(glow, tip, Vector3.zero, Random.Range(0.6f, 1.6f), 0.08f, WeldColor);
                if (Due(0.14f, i * 0.05f)) Sparks(tip, 3, 4.5f, FlashColor);
                if (Due(0.3f, i * 0.1f)) Blow(smoke, tip, Drift(1.2f), 0.5f, 0.9f, SteamColor);
            }
        }

        static Quaternion ArmPose(float step, int arm) =>
            Quaternion.Euler(22f + 14f * Mathf.Sin(step * 2.3f + arm), (arm == 0 ? 1f : -1f) * (102f + 12f * Mathf.Sin(step * 1.9f + arm * 2f)), 0f);

        // 앞쪽 등 네 개로 남은 전력을 보여 준다. 충전 중이면 다음 칸이 깜빡인다
        void ShowCharge(GameObject go, float w)
        {
            const int Lamps = 4;
            var gauge = go.transform.Find("Gauge");
            if (gauge == null)
            {
                gauge = new GameObject("Gauge").transform;
                gauge.SetParent(go.transform, false);
                float top = BodyBounds(go).size.y;
                for (int i = 0; i < Lamps; i++)
                    Kill(Prim(PrimitiveType.Cube, gauge, go.transform.position + new Vector3((i - 1.5f) * w * 0.19f, top * 0.5f, -w * 0.45f),
                        new Vector3(w * 0.14f, top * 0.55f, w * 0.05f), LampOff).GetComponent<Collider>());
            }
            float full = s.State.stored / Mathf.Max(0.01f, s.BatteryCapacity) * Lamps;
            bool charging = s.GeneratedPower > s.PowerUsed && Mathf.Repeat(Time.time, 0.8f) < 0.4f;
            // 등은 밤에도 읽혀야 하므로 어두워진 만큼 밝힌다
            var lit = (full > 2f ? LampGreen : full > 1f ? LampAmber : LampRed) * Mathf.Lerp(3f, 1.3f, Daylight);
            for (int i = 0; i < Lamps; i++)
                SetColor(gauge.GetChild(i).GetComponent<Renderer>(), full > i + 0.05f && (full >= i + 0.95f || charging || s.GeneratedPower <= s.PowerUsed) ? lit : LampOff);
        }

        void Burn(Bounds area, float left, float seed)
        {
            if (left >= SmokeAt || left <= 0f) return;
            float heat = Mathf.InverseLerp(FireAt, 0f, left), scale = Mathf.Clamp(Mathf.Min(area.size.x, area.size.z) * 0.22f, 0.45f, 1.6f);
            int spots = left < BlazeAt ? 3 : 1;
            for (int i = 0; i < spots; i++)
            {
                float angle = seed * 5f + i * 2.4f, offset = seed + i * 0.031f;
                var at = new Vector3(area.center.x + Mathf.Cos(angle) * area.extents.x * 0.65f, area.min.y + area.size.y * 0.9f, area.center.z + Mathf.Sin(angle) * area.extents.z * 0.65f);
                if (Due(0.2f, offset))
                    Blow(smoke, at + Vector3.up * scale * 0.6f, Drift(2f), scale * (0.8f + heat), 2f, Color.Lerp(ThinSmoke, ThickSmoke, Mathf.InverseLerp(SmokeAt, BlazeAt, left)));
                if (left >= FireAt) continue;
                if (Due(0.05f, offset))
                    Blow(glow, at + Random.insideUnitSphere * scale * 0.35f, Drift(2.4f), scale * (0.7f + heat) * Random.Range(0.7f, 1.2f), 0.5f, Color.Lerp(FireCore, FireEdge, Random.value));
                if (left < BlazeAt && Due(1.1f, offset + i * 0.4f)) Sparks(at, 4, 5f, ShellColor);
            }
        }

        static Vector3 Drift(float rise) => new Vector3(Random.Range(0.1f, 0.6f), rise * Random.Range(0.8f, 1.2f), Random.Range(-0.2f, 0.2f));

        void Blow(ParticleSystem air, Vector3 at, Vector3 velocity, float size, float life, Color color)
        {
            // 파티클은 조명을 받지 않아 밤에 연기만 하얗게 뜬다
            if (air == smoke) color = Color.Lerp(new Color(0.08f, 0.09f, 0.14f, color.a), color, Mathf.Lerp(0.3f, 1f, Daylight));
            air.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = color, rotation = Random.Range(0f, 360f),
            }, 1);
        }

        // 시설마다 파티클을 두면 드로우콜이 시설 수만큼 늘어서 연기와 불빛을 한 덩어리씩으로 모은다
        ParticleSystem CreateAir(string name, float sizeFrom, float sizeTo, float sortingFudge)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var air = go.AddComponent<ParticleSystem>();
            var main = air.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var emission = air.emission;
            emission.enabled = false;
            var shape = air.shape;
            shape.enabled = false;
            var sizes = air.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sizeFrom, 1f, sizeTo));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            var colors = air.colorOverLifetime;
            colors.enabled = true;
            colors.color = fade;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("BuildingFx");
            r.sortMode = ParticleSystemSortMode.Distance;
            r.sortingFudge = sortingFudge;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return air;
        }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 시설이 돌아가는 모습과 부서져 가는 모습. 규칙 값은 읽기만 한다
    public class BuildingFx
    {
        static readonly Color ThinSmoke = new Color(0.55f, 0.5f, 0.47f, 0.45f);
        static readonly Color ThickSmoke = new Color(0.1f, 0.09f, 0.09f, 0.75f);
        static readonly Color FireCore = new Color(1f, 0.86f, 0.35f, 1f);
        static readonly Color FireEdge = new Color(1f, 0.36f, 0.06f, 0.9f);
        static readonly Color SunColor = new Color(1f, 0.93f, 0.55f, 0.95f);
        static readonly Color LampRed = new Color(1f, 0.25f, 0.18f, 1f);
        static readonly Color LampAmber = new Color(1f, 0.7f, 0.2f, 1f);
        static readonly Color LampGreen = new Color(0.35f, 1f, 0.45f, 1f);
        static readonly Color SteelColor = new Color(0.62f, 0.67f, 0.73f);
        static readonly Color LampOff = new Color(0.12f, 0.13f, 0.15f);

        readonly GameSession s;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;
        readonly HqView hq;
        readonly BuildingView buildings;
        readonly MinerView miners;

        // 남은 체력 비율이 이 값 밑으로 내려가면 연기, 작은 불, 큰 불 순서로 번진다
        const float SmokeAt = 0.85f, FireAt = 0.6f, BlazeAt = 0.3f;
        // 태양광 빛이 파티클 자리를 다 채우면 불과 번개가 나오지 못한다
        const int SunLimit = 900;

        // 발전량에서 사용량을 뺀 값과 저장소가 찬 비율. 저장소마다 모든 시설을 다시 더하지 않게 프레임마다 한 번만 구한다
        int spare;
        float stored;

        public BuildingFx(ViewStage stage, FxPool fx, AirFx air, HqView hq, BuildingView buildings, MinerView miners)
        {
            this.stage = stage;
            s = stage.Session;
            this.fx = fx;
            this.air = air;
            this.hq = hq;
            this.buildings = buildings;
            this.miners = miners;
        }

        public void Sync()
        {
            if (!Application.isPlaying) return;
            spare = s.Power.GeneratedPower - s.Power.PowerUsed;
            stored = s.State.stored / Mathf.Max(0.01f, s.Power.BatteryCapacity);
            foreach (var kv in buildings.Objects)
            {
                var b = kv.Key;
                var look = kv.Value.GetComponent<StructureLook>();
                if (!look.skin.isVisible) continue;
                float seed = b.gx * 0.37f + b.gy * 0.61f;
                if (b.Active) Operate(b, look, seed);
                if (b.harm > 0f) Burn(BodyBounds(look), 1f - b.harm / s.Lab.MaxHpOf(b), seed);
            }
            foreach (var kv in miners.Objects)
            {
                if (kv.Key.harm <= 0f) continue;
                var look = kv.Value.GetComponent<StructureLook>();
                if (look.skin.isVisible) Burn(BodyBounds(look), 1f - kv.Key.harm / s.Lab.MaxHpOf(kv.Key), kv.Key.id * 0.37f);
            }
            foreach (var r in s.State.repairs) Weld(r);
            if (s.State.hqLost) return;
            float side = ColonyMap.HqSize * s.Config.cellSize;
            Burn(new Bounds(new Vector3(stage.Hq.x, hq.Top.y * 0.4f, stage.Hq.z), new Vector3(side, hq.Top.y * 0.8f, side)), s.State.hp / s.Lab.HqMaxHp, 0f);
        }

        void Weld(RepairJob job)
        {
            if (job.walk > 0f || Random.value > 6f * Time.deltaTime) return;
            var go = job.building != null ? buildings.Objects.GetValueOrDefault(job.building) : miners.Objects.GetValueOrDefault(job.miner);
            if (go == null) return;
            var body = BodyBounds(go.GetComponent<StructureLook>());
            var at = body.center + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * body.extents.x;
            at.y = Random.Range(0.4f, 0.8f) * body.size.y + body.min.y;
            air.Glow(at, Vector3.zero, 1.6f, 0.2f, WeldColor);
            fx.Sparks(at, 4, 4f, TracerColor);
        }

        void Operate(Building b, StructureLook look, float seed)
        {
            var at = look.transform.position;
            var size = ColonyMap.SizeOf(b.type);
            float w = size.w * s.Config.cellSize, h = size.h * s.Config.cellSize;
            switch (b.type)
            {
                case BuildingType.Gun:
                case BuildingType.Mortar:
                case BuildingType.Laser:
                    if (buildings.HeadOf(b) is Transform head && buildings.TargetOf(b) == null)
                        head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.Euler(0f, 60f * Mathf.Sin(Time.time * 0.7f + seed), 0f), 60f * Time.deltaTime);
                    if (b.type == BuildingType.Laser) ShowCoils(b, look);
                    else if (b.type == BuildingType.Mortar) ShowWarheads(b, look);
                    break;
                case BuildingType.Solar:
                    // 햇빛이 패널로 모여든다. 밤에는 발전하지 않으므로 멈춘다
                    if (Sky.Daylight < 0.3f || air.GlowCount > SunLimit) break;
                    var panel = at + Vector3.up * (BodyBounds(look).size.y * 0.8f);
                    if (Every(0.06f, seed))
                    {
                        var from = new Vector3(Random.Range(-0.6f, 0.6f) * w, Random.Range(1.6f, 2.6f), Random.Range(-0.6f, 0.6f) * h);
                        air.Glow(panel + from, -from / 0.7f, 0.95f, 0.7f, SunColor);
                    }
                    if (Every(0.9f, seed)) air.Glow(panel, Vector3.zero, w * 0.8f, 0.45f, SunColor);
                    break;
                case BuildingType.Relay:
                    if (Every(0.9f, seed)) air.Glow(at + Vector3.up * BuildingModels.MastHeight, Vector3.zero, 1.6f, 0.7f, PowerColor);
                    break;
                case BuildingType.Battery:
                    ShowCharge(look, w);
                    break;
                case BuildingType.Cooler:
                    if (!Every(0.22f, seed)) break;
                    int can = Mathf.FloorToInt((Time.time + seed) / 0.22f) % 4;
                    var vent = new Vector3(can % 2 == 0 ? -0.22f : 0.22f, 0f, can < 2 ? -0.22f : 0.22f) * w;
                    air.Smoke(at + vent + Vector3.up * BodyBounds(look).size.y, Drift(1.9f), w * 0.3f, 1.5f, SteamColor);
                    break;
                case BuildingType.Radar:
                    bool alert = s.State.phase == Phase.Alarm || s.State.phase == Phase.Combat;
                    look.transform.Rotate(0f, (alert ? 200f : 60f) * Time.deltaTime, 0f);
                    if (Every(alert ? 0.4f : 1.2f, seed))
                        air.Glow(at + Vector3.up * BodyBounds(look).size.y, Vector3.zero, 1.4f, alert ? 0.35f : 0.7f, LampRed);
                    break;
                case BuildingType.RepairBay:
                    Assemble(look, w, h, b.queue.Count > 0, seed);
                    break;
                case BuildingType.Depot:
                    if (s.State.ore < s.Config.Of(BuildingType.Depot).crystalOre) break;
                    var roof = at + Vector3.up * BodyBounds(look).size.y;
                    if (Every(0.5f, seed)) air.Glow(roof, Vector3.zero, w * 0.55f, 0.8f, CrystalColor);
                    if (Every(0.3f, seed)) air.Smoke(at + new Vector3(-0.3f * w, BodyBounds(look).size.y * 0.6f, 0.3f * w), Drift(1.7f), w * 0.22f, 1.3f, SteamColor);
                    break;
                case BuildingType.LandingPad:
                    if (!Every(0.14f, seed)) break;
                    float turn = Mathf.Floor((Time.time + seed) / 0.14f) * Mathf.PI / 4f;
                    air.Glow(at + new Vector3(Mathf.Cos(turn) * w * 0.42f, BodyBounds(look).size.y + 0.2f, Mathf.Sin(turn) * h * 0.42f), Vector3.zero, 1.3f, 0.7f, LampAmber);
                    break;
            }
        }

        // 로봇 팔 두 개가 부품을 한 단씩 쌓으며 용접한다. 만들거나 고칠 것이 없으면 멈춰 있다
        void Assemble(StructureLook look, float w, float h, bool working, float seed)
        {
            var at = look.transform.position;
            var arms = look.arms;
            if (arms == null)
            {
                look.arms = arms = new GameObject("Arms").transform;
                arms.SetParent(look.transform, false);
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
            var stack = look.stack;
            if (stack == null)
            {
                look.stack = stack = new GameObject("Stack").transform;
                stack.SetParent(look.transform, false);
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
                if (look.repainted) Paint(layer.GetComponent<Renderer>(), i % 2 == 0 ? SteelColor : LampAmber);
            }
            if (working && built > Layers && Every(0.12f, 0f)) air.Glow(stack.GetChild(1).position, Vector3.zero, 2.6f, 0.4f, WeldColor);
            for (int i = 0; i < 2; i++)
            {
                var boom = arms.GetChild(i).GetChild(1);
                if (look.repainted)
                    foreach (var r in arms.GetChild(i).GetComponentsInChildren<MeshRenderer>()) Paint(r, LampAmber);
                if (!working) continue;
                // 한 곳을 지지고 나서 다음 자리로 옮겨야 조립하는 것처럼 보인다
                float beat = (Time.time + seed) / 1.3f + i * 0.5f, step = Mathf.Floor(beat), move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((beat - step) / 0.35f));
                var pose = Quaternion.Slerp(ArmPose(step - 1f, i), ArmPose(step, i), move);
                boom.localRotation = pose;
                if (move < 1f) continue;
                var tip = boom.position + boom.forward * 1.9f;
                if (Every(0.05f, 0f)) air.Glow(tip, Vector3.zero, Random.Range(0.6f, 1.6f), 0.08f, WeldColor);
                if (Every(0.14f, i * 0.05f)) fx.Sparks(tip, 3, 4.5f, FlashColor);
                if (Every(0.3f, i * 0.1f)) air.Smoke(tip, Drift(1.2f), 0.5f, 0.9f, SteamColor);
            }
            look.repainted = false;
        }

        static Quaternion ArmPose(float step, int arm) =>
            Quaternion.Euler(22f + 14f * Mathf.Sin(step * 2.3f + arm), (arm == 0 ? 1f : -1f) * (102f + 12f * Mathf.Sin(step * 1.9f + arm * 2f)), 0f);

        // 앞쪽 등 네 개로 남은 전력을 보여 준다. 충전 중이면 다음 칸이 깜빡인다
        void ShowCharge(StructureLook look, float w)
        {
            const int Lamps = 4;
            var gauge = look.gauge;
            if (gauge == null)
            {
                // Paint는 처음 재질의 색에 곱하므로 흰색으로 만들어야 등이 제 색으로 켜진다
                look.gauge = gauge = new GameObject("Gauge").transform;
                gauge.SetParent(look.transform, false);
                float top = BodyBounds(look).size.y;
                for (int i = 0; i < Lamps; i++)
                    Kill(Prim(PrimitiveType.Cube, gauge, look.transform.position + new Vector3((i - 1.5f) * w * 0.19f, top * 0.5f, -w * 0.45f),
                        new Vector3(w * 0.14f, top * 0.55f, w * 0.05f), Color.white).GetComponent<Collider>());
            }
            float full = stored * Lamps;
            bool steady = spare <= 0 || Mathf.Repeat(Time.time, 0.8f) < 0.4f;
            // 등은 밤에도 읽혀야 하므로 어두워진 만큼 밝힌다. 밝기마다 재질이 생기므로 단계를 끊는다
            var lit = (full > 2f ? LampGreen : full > 1f ? LampAmber : LampRed) * Mathf.Lerp(3f, 1.3f, Mathf.Round(Sky.Daylight * 10f) / 10f);
            int lamps = 0;
            for (int i = 0; i < Lamps; i++) if (full > i + 0.05f && (full >= i + 0.95f || steady)) lamps |= 1 << i;
            if (look.charge.lamps == lamps && look.charge.lit == lit) return;
            look.charge = (lamps, lit);
            for (int i = 0; i < Lamps; i++) Paint(gauge.GetChild(i).GetComponent<Renderer>(), (lamps & 1 << i) != 0 ? lit : LampOff);
        }

        // 레이저포의 고리를 충전된 만큼 켠다
        void ShowCoils(Building b, StructureLook look)
        {
            float full = b.charge / s.Config.Of(BuildingType.Laser).chargeCapacity * BuildingModels.Coils;
            int lit = 0;
            for (int i = 0; i < BuildingModels.Coils; i++) if (full > i + 0.05f && !b.drained) lit |= 1 << i;
            var glow = PowerColor * Mathf.Lerp(4.6f, 2f, Mathf.Round(Sky.Daylight * 10f) / 10f);
            if (look.charge.lamps == lit && look.charge.lit == glow) return;
            look.charge = (lit, glow);
            int coil = 0;
            foreach (Transform part in buildings.HeadOf(b))
                if (part.name == BuildingModels.Coil) Paint(part.GetComponent<Renderer>(), (lit & 1 << coil++) != 0 ? glow : LampOff);
        }

        // 박격포의 탄두를 다음 발이 준비된 만큼 켠다
        void ShowWarheads(Building b, StructureLook look)
        {
            int ready = Mathf.FloorToInt((1f - b.cooldown / Mathf.Max(0.01f, s.Config.Of(BuildingType.Mortar).reload)) * BuildingModels.Warheads);
            int lit = (1 << ready) - 1;
            var glow = BuildingModels.ColorOf(BuildingModels.Warhead, true, b.level);
            if (look.charge.lamps == lit && look.charge.lit == glow) return;
            look.charge = (lit, glow);
            int warhead = 0;
            foreach (Transform part in buildings.HeadOf(b).GetChild(0))
                if (part.name == BuildingModels.Warhead) Paint(part.GetComponent<Renderer>(), (lit & 1 << warhead++) != 0 ? glow : LampOff);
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
                if (Every(0.2f, offset))
                    air.Smoke(at + Vector3.up * scale * 0.6f, Drift(2f), scale * (0.8f + heat), 2f, Color.Lerp(ThinSmoke, ThickSmoke, Mathf.InverseLerp(SmokeAt, BlazeAt, left)));
                if (left >= FireAt) continue;
                if (Every(0.05f, offset))
                    air.Glow(at + Random.insideUnitSphere * scale * 0.35f, Drift(2.4f), scale * (0.7f + heat) * Random.Range(0.7f, 1.2f), 0.5f, Color.Lerp(FireCore, FireEdge, Random.value));
                if (left < BlazeAt && Every(1.1f, offset + i * 0.4f)) fx.Sparks(at, 4, 5f, ShellColor);
            }
        }

        static Vector3 Drift(float rise) => new Vector3(Random.Range(0.1f, 0.6f), rise * Random.Range(0.8f, 1.2f), Random.Range(-0.2f, 0.2f));
    }
}

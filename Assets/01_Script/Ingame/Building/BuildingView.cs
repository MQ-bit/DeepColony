using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 건물의 표시와 포탑의 사격
    public class BuildingView
    {
        static readonly Color GunUpColor = new Color(0.3f, 0.45f, 0.75f);

        readonly GameSession s;
        readonly FxPool fx;
        readonly Bursts bursts;
        readonly MonsterView monsters;
        readonly ScaffoldView scaffold;
        readonly BuildingModels models;

        const float GunInterval = 0.14f, GunUpInterval = 0.09f;

        public readonly Dictionary<Building, GameObject> Objects = new Dictionary<Building, GameObject>();
        readonly Dictionary<Building, Transform> gunHeads = new Dictionary<Building, Transform>();
        readonly Dictionary<Building, float> gunCooldown = new Dictionary<Building, float>();

        public BuildingView(ViewStage stage, FxPool fx, Bursts bursts, MonsterView monsters, ScaffoldView scaffold, BuildingModels models)
        {
            s = stage.Session;
            this.fx = fx;
            this.bursts = bursts;
            this.monsters = monsters;
            this.scaffold = scaffold;
            this.models = models;
        }

        public void RemoveUpgraded()
        {
            // 강화하면 모델이 바뀌므로 단계가 달라진 시설은 다시 만든다
            foreach (var kv in new List<KeyValuePair<Building, GameObject>>(Objects))
                if (kv.Value.name != BuildingModels.NameOf(kv.Key))
                {
                    Kill(kv.Value);
                    Objects.Remove(kv.Key);
                    gunHeads.Remove(kv.Key);
                }
        }

        // 철거와 구분되게, 몬스터가 부순 시설만 터뜨린다
        public void BurstLost()
        {
            if (!Application.isPlaying) return;
            foreach (var kv in Objects)
                if (kv.Key.harm >= s.Lab.MaxHpOf(kv.Key) && !s.State.buildings.Contains(kv.Key))
                {
                    bursts.Collapse(kv.Value.transform.position);
                    SoundManager.Play(Sfx.Collapse);
                }
        }

        public void Sync()
        {
            var st = s.State;
            SyncSet(Objects, st.buildings, Create, (b, go) =>
            {
                var size = ColonyMap.SizeOf(b.type);
                go.transform.localScale = scaffold.Raise(b, go, size.w, size.h, b.Built ? 0f : b.build / s.Config.Of(b.type).buildTime, b.builder && b.walk <= 0f, b.level > 1);
                bool running = b.Active;
                var look = Worn(running || !b.Built ? Color.white : OffColor, b.harm, s.Lab.MaxHpOf(b));
                if (gunHeads.TryGetValue(b, out var head))
                {
                    Tint(go, look);
                    Tint(head.gameObject, running || !b.Built ? (b.level > 1 ? GunUpColor : GunColor) : OffColor);
                }
                else
                    Tint(go, look);
                if (head != null) AimGun(b, head, s.Battle.TargetOf(b));
            });
            foreach (var b in new List<Building>(gunHeads.Keys))
                if (!Objects.ContainsKey(b)) { gunHeads.Remove(b); gunCooldown.Remove(b); }
        }

        GameObject Create(Building b)
        {
            var go = models.Create(b, out var head);
            if (head != null) gunHeads[b] = head;
            return go;
        }

        /// <summary>포탑의 돌아가는 머리. 포탑이 아니면 null.</summary>
        public Transform HeadOf(Building b) => gunHeads.TryGetValue(b, out var head) ? head : null;

        void AimGun(Building b, Transform head, Enemy target)
        {
            float interval = b.level > 1 ? GunUpInterval : GunInterval;
            gunCooldown.TryGetValue(b, out float cd);
            cd = Mathf.Max(0f, cd - Time.deltaTime);
            if (target != null)
            {
                var to = monsters.AimPoint(target);
                var flat = to - head.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.LookRotation(flat);
                if (cd <= 0f && Application.isPlaying)
                {
                    cd = interval;
                    var muzzle = head.position + head.forward * 1.3f + Vector3.up * 0.3f;
                    fx.Shoot(FxKind.Tracer, muzzle, to, FxPool.TracerSpeed, target, TracerColor, 1f);
                    fx.Spawn(FxKind.Flash, muzzle, 0.05f, 0.45f, FlashColor);
                    SoundManager.Play(Sfx.Gun);
                }
            }
            gunCooldown[b] = cd;
            // 쏜 직후 포신이 뒤로 밀렸다가 다음 발까지 돌아온다
            if (head.childCount > 1)
            {
                float kick = cd / interval;
                head.GetChild(1).localPosition = new Vector3(0f, 0.3f, 0.6f - 0.22f * kick * kick);
            }
        }
    }
}

using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 맞고 죽는 순간의 반응. 여러 마리가 한꺼번에 맞는 게임이라 전체 시간은 멈추지 않고 그 개체만 멈춘다.
        const float FlashTime = 0.05f, FlashGap = 0.2f;
        const int BusyFx = 400;
        static readonly Color SmokeTint = new Color(0.3f, 0.28f, 0.3f, 0.8f), DustTint = new Color(0.82f, 0.52f, 0.36f, 0.7f);
        static readonly Color CasingColor = new Color(1f, 0.78f, 0.3f), PuddleColor = new Color(0.3f, 0.13f, 0.27f), AcidPuddle = new Color(0.38f, 0.42f, 0.13f);

        readonly System.Collections.Generic.Dictionary<Enemy, Vector3> lastHitFrom = new System.Collections.Generic.Dictionary<Enemy, Vector3>();
        readonly System.Collections.Generic.List<(float at, Vector3 where)> aftershocks = new System.Collections.Generic.List<(float, Vector3)>();

        void UpdateImpacts()
        {
            for (int i = aftershocks.Count - 1; i >= 0; i--)
            {
                if (Time.time < aftershocks[i].at) continue;
                Blast(aftershocks[i].where, 1.5f);
                aftershocks.RemoveAt(i);
            }
        }

        static Vector3 Away(Vector3 at, Vector3 from)
        {
            var d = at - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.zero;
        }

        void HitMonster(Enemy e, Vector3 from, float power)
        {
            if (!enemyObjs.TryGetValue(e, out var go)) return;
            // 연사에 맞는 동안 하얗게 켜져 있기만 하면 맞는 박자가 보이지 않는다
            if (!enemyFlash.ContainsKey(e)) enemyFlash[e] = FlashTime;
            lastHitFrom[e] = from;
            if (go.TryGetComponent<MonsterRig>(out var rig)) rig.Knock(go.transform.InverseTransformDirection(Away(go.transform.position, from)) * power);
        }

        void HitMech(Mech m, Vector3 from, float power)
        {
            if (!mechViews.TryGetValue(m, out var v)) return;
            var t = v.go.transform;
            var away = Away(t.position, from);
            Sparks(t.position + Vector3.up * 1.1f - away * 0.7f, power > 0.8f ? 8 : 3, 5f, TracerColor);
            if (v.rig != null) v.rig.Jolt(t.InverseTransformDirection(away) * power);
            if (v.flash <= -FlashGap) v.flash = FlashTime;
        }

        void FlashMech(MechView v)
        {
            bool was = v.flash > 0f;
            v.flash = Mathf.Max(v.flash - Time.deltaTime, -1f);
            if (v.flash > 0f) Tint(v.go, HitColor);
            else if (was) ClearTint(v.go);
        }

        void DustRing(Vector3 at, float speed, float size, int count)
        {
            for (int i = 0; i < count; i++)
                Blow(smoke, at + Vector3.up * 0.2f, Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * speed + Vector3.up * 0.5f, size, 0.7f, DustTint);
        }

        void Blast(Vector3 at, float size)
        {
            // 불투명한 구는 크면 풍선처럼 보여서 작게 두고, 크기는 불빛으로 보여 준다
            Spawn(FxKind.Flash, at, 0.1f, size * 0.5f, FlashColor);
            Blow(glow, at, Vector3.zero, size * 1.6f, 0.2f, FlashColor);
            Blow(glow, at, Vector3.zero, size * 3f, 0.4f, ShellColor);
            Sparks(at, 10, 8f, ShellColor);
            for (int i = 0; i < 4; i++) Blow(smoke, at, Random.insideUnitSphere * 1.6f + Vector3.up * 2f, size * 0.8f, 1.4f, SmokeTint);
        }

        void KillMonster(Enemy e, GameObject go, MonsterRig rig)
        {
            var at = go.transform.position;
            bool big = e.type == MonsterType.Stomper, acid = e.type == MonsterType.Spitter;
            var push = lastHitFrom.TryGetValue(e, out var from) ? Away(at, from) : Vector3.zero;
            lastHitFrom.Remove(e);
            rig.Play(MonsterRig.Motion.Death);
            rig.Fling(go.transform.InverseTransformDirection(push));
            var p = at + Vector3.up * MonsterAim[(int)e.type];
            Spawn(FxKind.Flash, p, 0.16f, big ? 3f : 1.3f, FlashColor);
            Sparks(p, big ? 24 : 8, big ? 9f : 6f, acid ? AcidColor : GooColor, push * (big ? 2f : 4f));
            Sparks(p, 6 * s.Config.monsterCrystals[(int)e.type], 5f, CrystalColor);
            if (!Flies(e)) Splat(at + push * 0.5f, big ? 5f : 3f, big ? 2.6f : 1.1f, acid ? AcidPuddle : PuddleColor);
            if (big) DustRing(at, 5f, 1.8f, 12);
        }

        // 동그라미 하나로 두면 선택 표시처럼 보여서 크기가 다른 얼룩을 겹친다
        void Splat(Vector3 at, float life, float size, Color color)
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < (fxLive.Count > BusyFx ? 1 : 4); i++)
                Spawn(FxKind.Puddle, at + Quaternion.Euler(0f, turn + 130f * i, 0f) * Vector3.forward * (0.45f * size * i / 2f) + Vector3.up * (0.03f + 0.004f * i), life, size * (1f - 0.2f * i), color);
        }

        void KillMech(Vector3 at)
        {
            Blast(at + Vector3.up, 2.6f);
            Sparks(at + Vector3.up, 16, 10f, FlashColor);
            DustRing(at, 6f, 1.6f, 10);
            // 한 번에 끝내지 않고 이어 터뜨려야 큰 기체가 무너지는 무게가 산다
            aftershocks.Add((Time.time + 0.28f, at + new Vector3(0.7f, 0.8f, 0.3f)));
            aftershocks.Add((Time.time + 0.55f, at + new Vector3(-0.6f, 0.5f, -0.4f)));
        }

        // 명령을 받은 메카는 바로 몸을 낮춰 대답한다. 걷기 시작할 때까지 기다리면 눌렸는지 알 수 없다
        void Acknowledge()
        {
            foreach (var m in MechSelection)
                if (mechViews.TryGetValue(m, out var v))
                {
                    v.pop = 1f;
                    if (v.rig != null) v.rig.Jolt(Vector3.down * 0.7f);
                }
        }
    }
}

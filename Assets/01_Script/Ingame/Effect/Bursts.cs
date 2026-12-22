using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 여러 효과를 묶은 먼지, 폭발, 파편
    public class Bursts
    {
        static readonly Color SmokeTint = new Color(0.3f, 0.28f, 0.3f, 0.8f);
        static readonly Color DustTint = new Color(0.82f, 0.52f, 0.36f, 0.7f);

        readonly GameSession s;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;

        readonly List<(float at, Vector3 where)> aftershocks = new List<(float, Vector3)>();

        public Bursts(ViewStage stage, FxPool fx, AirFx air)
        {
            this.stage = stage;
            s = stage.Session;
            this.fx = fx;
            this.air = air;
        }

        // 공 하나로는 먼지가 아니라 구슬로 보여서 작은 덩어리 여럿으로 피운다
        public void Puff(Vector3 at, float size)
        {
            for (int i = 0; i < 4; i++)
                fx.Spawn(FxKind.Flash, at + Random.insideUnitSphere * size * 0.6f, Random.Range(0.35f, 0.65f), size * Random.Range(0.35f, 0.6f), DustColor);
        }

        public void Toss(Vector3 from, Vector3 to, int count, Color color)
        {
            for (int i = 0; i < count; i++)
                fx.Shoot(FxKind.Ore, from, to + Random.insideUnitSphere * 0.25f, Random.Range(4f, 6f), null, color, Random.Range(0.22f, 0.34f));
        }

        // 드릴 끝에서 튀는 파편과 먼지
        public void Chip(Vector3 tip, Vector3 look, Color color, float offset)
        {
            tip += look.normalized * 0.3f;
            if (Every(0.2f, offset)) fx.Sparks(tip, 3, 4.5f, color);
            if (Every(0.45f, offset)) Puff(tip, 0.6f);
        }

        public void DustRing(Vector3 at, float speed, float size, int count)
        {
            for (int i = 0; i < count; i++)
                air.Smoke(at + Vector3.up * 0.2f, Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * speed + Vector3.up * 0.5f, size, 0.7f, DustTint);
        }

        void Blast(Vector3 at, float size)
        {
            // 불투명한 구는 크면 풍선처럼 보여서 작게 두고, 크기는 불빛으로 보여 준다
            fx.Spawn(FxKind.Flash, at, 0.1f, size * 0.5f, FlashColor);
            air.Glow(at, Vector3.zero, size * 1.6f, 0.2f, FlashColor);
            air.Glow(at, Vector3.zero, size * 3f, 0.4f, ShellColor);
            fx.Sparks(at, 10, 8f, ShellColor);
            for (int i = 0; i < 4; i++) air.Smoke(at, Random.insideUnitSphere * 1.6f + Vector3.up * 2f, size * 0.8f, 1.4f, SmokeTint);
        }

        public void Explosion(Vector3 point)
        {
            if (!Application.isPlaying) return;
            point.y = stage.TopAt(point) + 0.3f;
            // 불덩이는 불투명 구라 크게 오래 두면 풍선처럼 보인다. 작게 터뜨리고 파편으로 범위를 보여 준다
            fx.Spawn(FxKind.Flash, point, 0.28f, s.Config.emergencyRadius * 0.7f, ShellColor);
            fx.Spawn(FxKind.Flash, point, 0.14f, s.Config.emergencyRadius * 0.4f, FlashColor);
            fx.Sparks(point, 24, 12f, ShellColor);
            DustRing(point, 7f, 1.8f, 12);
        }

        public void Collapse(Vector3 at)
        {
            fx.Spawn(FxKind.Flash, at + Vector3.up, 0.25f, 3.2f, ShellColor);
            fx.Sparks(at + Vector3.up, 18, 9f, ShellColor);
            fx.Sparks(at + Vector3.up, 10, 6f, DustColor);
            DustRing(at, 5f, 2f, 12);
        }

        // 동그라미 하나로 두면 선택 표시처럼 보여서 크기가 다른 얼룩을 겹친다
        public void Splat(Vector3 at, float life, float size, Color color)
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < (fx.Live > FxPool.BusyFx ? 1 : 4); i++)
                fx.Spawn(FxKind.Puddle, at + Quaternion.Euler(0f, turn + 130f * i, 0f) * Vector3.forward * (0.45f * size * i / 2f) + Vector3.up * (0.03f + 0.004f * i), life, size * (1f - 0.2f * i), color);
        }

        public void KillMech(Vector3 at)
        {
            Blast(at + Vector3.up, 2.6f);
            fx.Sparks(at + Vector3.up, 16, 10f, FlashColor);
            DustRing(at, 6f, 1.6f, 10);
            // 한 번에 끝내지 않고 이어 터뜨려야 큰 기체가 무너지는 무게가 산다
            aftershocks.Add((Time.time + 0.28f, at + new Vector3(0.7f, 0.8f, 0.3f)));
            aftershocks.Add((Time.time + 0.55f, at + new Vector3(-0.6f, 0.5f, -0.4f)));
        }

        public void Update()
        {
            for (int i = aftershocks.Count - 1; i >= 0; i--)
            {
                if (Time.time < aftershocks[i].at) continue;
                Blast(aftershocks[i].where, 1.5f);
                aftershocks.RemoveAt(i);
            }
        }
    }
}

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
        static readonly Color IonColor = new Color(0.35f, 0.85f, 1f);
        static readonly Color ScorchColor = new Color(0.2f, 0.12f, 0.1f);
        static readonly Color BreachColor = new Color(1f, 0.16f, 0.1f);
        static readonly Color PanelColor = new Color(0.9f, 0.92f, 0.95f);
        static readonly Color DustTint = new Color(0.82f, 0.52f, 0.36f, 0.7f);

        readonly GameSession s;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;

        readonly List<(float at, Vector3 where)> aftershocks = new List<(float, Vector3)>();

        // 미사일 피해는 터질 때 정해지므로 이미 날아가던 것도 총력전이면 달아오른다
        Color Ion => stage.Heat > 0f ? HeatColor : IonColor;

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

        /// <summary>발사관에서 미사일이 떠나는 불꽃과 뒤로 뿜는 연기. along은 발사관이 향한 쪽.</summary>
        public void Muzzle(Vector3 at, Vector3 along)
        {
            air.Glow(at, Vector3.zero, 4f + 3f * stage.Heat, 0.3f, Ion);
            fx.Sparks(at, 8, 7f, Ion);
            for (int i = 0; i < 8; i++) air.Smoke(at - along * 2.6f, -along * Random.Range(2f, 6f) + Random.insideUnitSphere * 2f, 1.5f, 1.1f, SteamColor);
        }

        public void Trail(Vector3 at, Vector3 along)
        {
            if (!Every(0.04f, 0f)) return;
            var tail = at - along * 0.8f;
            air.Glow(tail, -along * 3f, 1.3f + 1.2f * stage.Heat, 0.3f, Ion);
            air.Smoke(tail, Vector3.zero, 0.6f, 0.7f, SteamColor);
        }

        /// <summary>미사일이 떨어질 범위를 미리 알리는 점선 원.</summary>
        public void Marker(Vector3 at, float radius)
        {
            if (!Every(0.1f, 0f)) return;
            for (int i = 0; i < 16; i++)
            {
                var p = at + Quaternion.Euler(0f, 22.5f * i + Time.time * 60f, 0f) * Vector3.forward * radius;
                p.y = stage.TopAt(p) + 0.2f;
                air.Glow(p, Vector3.zero, 0.55f, 0.22f, ShellColor);
            }
        }

        // 가운데 불덩이, 피해 반경까지 밀려나는 충격파, 그 안을 채우는 작은 폭발, 솟는 연기 순으로 겹친다
        public void MissileBlast(Vector3 at, float radius)
        {
            at.y = stage.TopAt(at) + 0.3f;
            fx.Spawn(FxKind.Flash, at, 0.16f, radius * 0.7f, FlashColor);
            air.Glow(at, Vector3.zero, radius * 4f, 0.25f, FlashColor);
            air.Glow(at + Vector3.up, Vector3.up * 2f, radius * 2.4f, 0.6f, ShellColor);
            for (int i = 0; i < 28; i++)
                air.Glow(at, Quaternion.Euler(0f, 360f * i / 28f, 0f) * Vector3.forward * (radius / 0.35f), 1.5f + stage.Heat, 0.4f, Ion);
            for (int i = 0; i < 4; i++)
                aftershocks.Add((Time.time + 0.05f * i, at + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * (radius * 0.55f)));
            for (int i = 0; i < 9; i++)
                air.Smoke(at + Random.insideUnitSphere * radius * 0.4f, Vector3.up * Random.Range(2f, 6f), radius * 0.6f, 1.6f, SmokeTint);
            fx.Sparks(at, 20, radius * 3.5f, ShellColor);
            Splat(at + Vector3.down * 0.27f, 4f, radius * 0.9f, ScorchColor);
            DustRing(at, radius * 2f, radius * 0.4f, 14);
        }

        public void Explosion(Vector3 point)
        {
            if (!Application.isPlaying) return;
            point.y = stage.TopAt(point) + 0.3f;
            // 궤도에서 내리꽂는 빛줄기. 위로 갈수록 가늘게 이어 하늘에서 온 것으로 보이게 한다
            for (int i = 0; i < 24; i++)
                air.Glow(point + Vector3.up * (1.2f * i), Vector3.down * 6f, Mathf.Lerp(4.5f, 2f, i / 24f), 0.45f, IonColor);
            MissileBlast(point, s.Config.emergencyRadius);
        }

        public void Collapse(Vector3 at)
        {
            fx.Spawn(FxKind.Flash, at + Vector3.up, 0.25f, 3.2f, ShellColor);
            fx.Sparks(at + Vector3.up, 18, 9f, ShellColor);
            fx.Sparks(at + Vector3.up, 10, 6f, DustColor);
            DustRing(at, 5f, 2f, 12);
        }

        /// <summary>몬스터가 본부 외벽에 부딪혀 터진다. outward는 벽에서 바깥으로 나가는 쪽.</summary>
        public void Breach(Vector3 at, Vector3 outward)
        {
            // 벽에 붙은 불빛은 절반이 벽에 파묻히고 본부 뒤쪽이면 아예 가려져서 카메라 쪽으로 당긴다
            var near = at - Camera.main.transform.forward * 6f;
            air.Glow(near, Vector3.zero, 2.5f, 0.12f, FlashColor);
            air.Glow(near, Vector3.zero, 5.5f, 0.3f, BreachColor);
            fx.Sparks(at, 10, 6f, BreachColor, outward * 5f);
            for (int i = 0; i < (fx.Live > FxPool.BusyFx ? 2 : 6); i++)
            {
                var panel = fx.Spawn(FxKind.Spark, at, Random.Range(0.6f, 0.9f), Random.Range(0.4f, 0.6f), PanelColor);
                panel.velocity = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * outward * Random.Range(4f, 9f) + Vector3.up * Random.Range(3f, 7f);
                panel.t.rotation = Random.rotation;
            }
            for (int i = 0; i < 2; i++) air.Smoke(at, outward * 2f + Random.insideUnitSphere + Vector3.up * 2f, 1.6f, 1f, SmokeTint);
        }

        // 동그라미 하나로 두면 선택 표시처럼 보여서 크기가 다른 얼룩을 겹친다
        public void Splat(Vector3 at, float life, float size, Color color)
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < (fx.Live > FxPool.BusyFx ? 1 : 4); i++)
                fx.Spawn(FxKind.Puddle, at + Quaternion.Euler(0f, turn + 130f * i, 0f) * Vector3.forward * (0.45f * size * i / 2f) + Vector3.up * (0.03f + 0.004f * i), life, size * (1f - 0.2f * i), color);
        }

        /// <summary>많이 다친 유닛에서 새는 연기와 불티. 다치는 동안 매 프레임 부른다.</summary>
        public void Smolder(Vector3 at, float offset)
        {
            if (Every(0.2f, offset)) air.Smoke(at, Random.insideUnitSphere * 0.4f + Vector3.up * 2f, 0.8f, 1.2f, SmokeTint);
            if (!Every(0.7f, offset)) return;
            air.Glow(at, Vector3.zero, 1.5f, 0.25f, ShellColor);
            fx.Sparks(at, 4, 4f, ShellColor);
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

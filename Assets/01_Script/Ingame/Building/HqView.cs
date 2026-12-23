using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 첫 본부와 본부포
    public class HqView
    {
        static readonly Color HqColor = new Color(0.95f, 0.95f, 0.95f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;
        readonly MonsterView monsters;

        const float HqInterval = 0.75f, ShellSpeed = 26f;
        // 몰려와 부딪히는 동안 계속 켜져 있거나 떨지 않도록, 한 번 반응하면 HitRest만큼은 더 맞아도 가만히 있는다
        const float HitFlash = 0.08f, HitRest = 0.6f, HitReach = 0.4f;

        GameObject hqView;
        /// <summary>본부 모델. 부서지면 null.</summary>
        public GameObject Model => hqView;
        // 클릭 판정 상자는 두고 모델만 밀기 위한 부모
        Transform body;
        Spring shove;
        float sinceHit = HitRest;
        Vector3 top;
        float hqCooldown;

        /// <summary>지붕 꼭대기.</summary>
        public Vector3 Top => top;

        public HqView(ViewStage stage, FxPool fx, Bursts bursts, MonsterView monsters)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.bursts = bursts;
            this.monsters = monsters;
            fx.HitHq = Hit;
            // 본부를 잃은 판을 이어 하면 처음부터 없다
            if (!s.State.hqLost) Build();
        }

        void Build()
        {
            var cfg = s.Config;
            hqView = new GameObject("Hq");
            hqView.transform.SetParent(stage.Surface, false);
            var hq = Prim(PrimitiveType.Cube, hqView.transform, stage.Hq + Vector3.up, new Vector3(cfg.cellSize * ColonyMap.HqSize, 2f, cfg.cellSize * ColonyMap.HqSize), HqColor);
            AddClick(hq, ClickKind.Hq);
            body = new GameObject("Body").transform;
            body.SetParent(hqView.transform, false);
            var hqModel = Model(art.hq, body, stage.Hq, cfg.cellSize * ColonyMap.HqSize);
            top = stage.Hq + Vector3.up * 2f;
            if (hqModel != null)
            {
                hq.GetComponent<Renderer>().enabled = false;
                var roof = Model(art.hqRoof, body, new Vector3(stage.Hq.x, WorldBounds(hqModel).max.y - 0.05f, stage.Hq.z), cfg.cellSize * ColonyMap.HqSize * 0.85f, 225f);
                top.y = WorldBounds(roof != null ? roof : hqModel).max.y;
            }
        }

        void Hit(Vector3 from, float power)
        {
            if (hqView == null || sinceHit < HitRest) return;
            sinceHit = 0f;
            shove.Kick(Away(stage.Hq, from) * (HitReach * power));
            // 본부는 화면을 크게 차지해 유닛만큼 붉히면 화면이 번쩍이는 것처럼 보인다
            Tint(body.gameObject, Color.Lerp(Color.white, HurtColor, 0.4f));
        }

        /// <summary>맞아 밀리고 붉어진 본부를 되돌린다.</summary>
        public void Settle()
        {
            if (hqView == null) return;
            bool lit = sinceHit < HitFlash;
            sinceHit += Time.deltaTime;
            if (lit && sinceHit >= HitFlash) ClearTint(body.gameObject);
            shove.Step(Time.deltaTime);
            body.localPosition = shove.value;
        }

        public void FireCannon()
        {
            hqCooldown = Mathf.Max(0f, hqCooldown - Time.deltaTime);
            var target = s.Battle.HqTarget();
            if (target == null || hqCooldown > 0f || !Application.isPlaying) return;
            hqCooldown = HqInterval;
            var to = monsters.AimPoint(target);
            var dir = to - top;
            dir.y = 0f;
            var muzzle = top + dir.normalized * 1.2f + Vector3.up * 0.3f;
            fx.Shoot(FxKind.Shell, muzzle, to, ShellSpeed, target, ShellColor, 0.42f);
            fx.Spawn(FxKind.Flash, muzzle, 0.12f, 1.3f, FlashColor);
            SoundManager.Play(Sfx.HqGun);
        }

        public void BurstIfLost()
        {
            if (!s.State.hqLost || hqView == null) return;
            Kill(hqView);
            hqView = null;
            SoundManager.Play(Sfx.HqDown);
            float side = ColonyMap.HqSize * s.Config.cellSize * 0.35f;
            for (int i = 0; i < 5; i++) bursts.Collapse(stage.Hq + (i == 4 ? Vector3.up * 2f : Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * side));
        }
    }
}

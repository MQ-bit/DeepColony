using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;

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

        GameObject hqView;
        /// <summary>본부 모델. 부서지면 null.</summary>
        public GameObject Model => hqView;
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
            var hqModel = Model(art.hq, hqView.transform, stage.Hq, cfg.cellSize * ColonyMap.HqSize);
            top = stage.Hq + Vector3.up * 2f;
            if (hqModel != null)
            {
                hq.GetComponent<Renderer>().enabled = false;
                var roof = Model(art.hqRoof, hqView.transform, new Vector3(stage.Hq.x, WorldBounds(hqModel).max.y - 0.05f, stage.Hq.z), cfg.cellSize * ColonyMap.HqSize * 0.85f, 225f);
                top.y = WorldBounds(roof != null ? roof : hqModel).max.y;
            }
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

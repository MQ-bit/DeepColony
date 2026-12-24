using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 채굴기의 표시와 드릴 동작
    public class MinerView
    {
        static readonly Color MinerColor = new Color(1f, 0.55f, 0.15f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;
        readonly ScaffoldView scaffold;

        public readonly Dictionary<Miner, GameObject> Objects = new Dictionary<Miner, GameObject>();
        readonly Dictionary<Miner, float> crystalSeen = new Dictionary<Miner, float>();

        public MinerView(ViewStage stage, FxPool fx, Bursts bursts, ScaffoldView scaffold)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.bursts = bursts;
            this.scaffold = scaffold;
        }

        // 철거와 구분되게, 몬스터가 부순 시설만 터뜨린다
        public void BurstLost()
        {
            if (!Application.isPlaying) return;
            foreach (var kv in Objects)
                if (kv.Key.harm >= s.Lab.MaxHpOf(kv.Key) && !s.State.miners.Contains(kv.Key))
                {
                    bursts.Collapse(kv.Value.transform.position);
                    SoundManager.Play(Sfx.Collapse);
                }
        }

        public void Sync()
        {
            var st = s.State;
            SyncSet(Objects, st.miners, Create, (m, go) =>
            {
                var k = scaffold.Raise(m, go, ColonyMap.MinerSize, ColonyMap.MinerSize, m.Built ? 0f : m.build / s.Config.miner.buildTime, m.builder && m.walk <= 0f, m.level > 1);
                bool runs = m.Active && st.allOut <= 0f;
                float bob = runs ? Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.08f : 0f;
                go.transform.localScale = k + Vector3.up * bob;
                var tint = m.crystal ? (m.level > 1 ? new Color(0.85f, 0.6f, 1f) : new Color(0.94f, 0.84f, 1f)) : m.level > 1 ? new Color(1f, 0.75f, 0.5f) : Color.white;
                var look = go.GetComponent<StructureLook>();
                Repaint(look, Worn(runs || !m.Built ? tint : OffColor, m.harm, s.Lab.MaxHpOf(m)));
                DrillOre(m, look);
            });
        }

        GameObject Create(Miner m)
        {
            var look = new GameObject("Miner").AddComponent<StructureLook>();
            var holder = look.transform;
            holder.SetParent(stage.Surface, false);
            var basePos = stage.AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) + Vector3.up * 0.05f;
            holder.position = basePos;
            if (Model(art.drill, holder, basePos, s.Config.cellSize * ColonyMap.MinerSize * 0.9f) == null)
            {
                var go = Prim(PrimitiveType.Cylinder, holder, basePos + Vector3.up * 0.7f, new Vector3(3.6f, 0.7f, 3.6f), m.crystal ? CrystalColor : MinerColor);
                Kill(go.GetComponent<Collider>());
            }
            look.drill = holder.Find("drill_structure(Clone)/drill_module");
            look.skin = holder.GetComponentInChildren<Renderer>();
            return holder.gameObject;
        }

        // 드릴 머리가 돌면서 내리찍는다. 강화하면 더 깊이 들어간다
        void DrillOre(Miner m, StructureLook look)
        {
            if (!m.Active || !Application.isPlaying) return;
            var head = look.drill;
            if (head != null)
            {
                head.Rotate(Vector3.up, 260f * Time.deltaTime, Space.World);
                // 1은 drill_structure 프리팹에서 드릴 머리가 달린 높이다
                float depth = 0.25f + (m.level > 1 ? 0.25f : 0f);
                head.localPosition = new Vector3(0f, 1f - depth + 0.08f * Mathf.Sin(Time.time * 6f + m.id), 0f);
            }
            var foot = look.transform.position + Vector3.up * 0.3f;
            var side = Quaternion.Euler(0f, Time.time * 200f, 0f) * Vector3.forward;
            bursts.Chip(foot + side * 1.7f, side, m.crystal && m.level > 1 ? CrystalColor : OreChip, m.id * 0.13f);
            if (m.level > 1 && Every(0.5f, m.id * 0.31f)) fx.Sparks(foot - side * 1.7f, 4, 5f, CrystalColor);
            // 진행도가 되감기면 결정을 하나 찾은 것이다
            if (crystalSeen.TryGetValue(m, out float last) && m.crystalProgress < last)
            {
                var toHq = (stage.Hq - foot).normalized;
                bursts.Toss(foot + Vector3.up * 1.5f, foot + toHq * 3.6f, 3, CrystalColor);
                fx.Spawn(FxKind.Flash, foot + Vector3.up * 1.5f, 0.3f, 1.4f, CrystalColor);
            }
            crystalSeen[m] = m.crystalProgress;
        }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 광맥과 결정맥, 로봇이 캐는 돌, 파낸 흙더미
    public class OreView
    {
        static readonly Color VeinHalo = new Color(CrystalColor.r, CrystalColor.g, CrystalColor.b, 0.13f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;
        readonly Bursts bursts;

        readonly List<(int gx, int gy, GameObject go, bool crystal)> depositObjs = new List<(int, int, GameObject, bool)>();
        readonly Dictionary<int, (GameObject go, Vector3 scale)> harvestRocks = new Dictionary<int, (GameObject, Vector3)>();
        readonly Dictionary<Miner, GameObject> spoilObjs = new Dictionary<Miner, GameObject>();

        public OreView(ViewStage stage, FxPool fx, AirFx air, Bursts bursts)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
            this.air = air;
            this.bursts = bursts;
            BuildDeposits();
            BuildHarvestRocks();
        }

        // 광맥은 금빛 광석 덩어리, 결정맥은 보랏빛 뾰족 바위로 칸 위에 드러낸다. 채굴기가 서면 숨긴다
        void BuildDeposits()
        {
            for (int gy = 0; gy < s.Map.GridSide; gy += ColonyMap.MinerSize)
                for (int gx = 0; gx < s.Map.GridSide; gx += ColonyMap.MinerSize)
                {
                    var d = s.Ore.DepositAt(gx, gy);
                    if (d == Deposit.None) continue;
                    var holder = new GameObject(d.ToString());
                    holder.transform.SetParent(stage.Surface, false);
                    var c = stage.AreaCenter(gx, gy, ColonyMap.MinerSize, ColonyMap.MinerSize);
                    int h = Hash(gx * 5 + 2, gy * 11 + 7);
                    bool crystal = d == Deposit.Crystal;
                    var set = crystal && art.rockSpires.Length > 0 ? art.rockSpires : art.rocksSmall;
                    for (int k = 0; k < (crystal ? 3 : 4); k++)
                    {
                        float a = (h + k * 97) % 360 * Mathf.Deg2Rad, r = k == 0 ? 0f : 1.05f;
                        var pos = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        float size = crystal ? (k == 0 ? 2.4f : 1.4f) : (k == 0 ? 1.7f : 1.05f);
                        GameObject go = set.Length > 0
                            ? Model(set[(h + k) % set.Length], holder.transform, pos, size, (h + k * 61) % 360)
                            : Prim(PrimitiveType.Cube, holder.transform, pos + Vector3.up * size * 0.3f, Vector3.one * size * 0.6f, Color.white);
                        if (go == null) continue;
                        if (go.TryGetComponent<Collider>(out var col)) Kill(col);
                        if (art.depositMaterial != null)
                            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = art.depositMaterial;
                        Recolor(go, crystal ? CrystalTint : OreTint);
                        if (crystal)
                            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial.SetColor("_EmissionColor", CrystalGlow);
                    }
                    depositObjs.Add((gx, gy, holder, crystal));
                }
        }

        void BuildHarvestRocks()
        {
            int side = s.Map.GridSide;
            for (int i = 0; i < s.State.rocks.Length; i++)
            {
                if (s.State.rocks[i] <= 0f) continue;
                int gx = i % side, gy = i / side;
                var go = stage.Rock(art.rocksLarge, stage.Cell(gx, gy), s.Config.cellSize * 0.8f, Hash(gx * 3 + 5, gy * 7 + 1));
                if (go == null) continue;
                go.name = "HarvestRock";
                // 붉은 장식 돌·금빛 광맥과 구분되게 회색 광석 재질에 밝은 돌빛을 입힌다
                if (art.depositMaterial != null)
                    foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = art.depositMaterial;
                Recolor(go, StoneTint);
                harvestRocks[i] = (go, go.transform.localScale);
            }
        }

        /// <summary>digging은 지금 돌을 파는 로봇이 있는지. 파는 돌은 떨린다.</summary>
        public void SyncRocks(bool digging)
        {
            int dug = digging ? s.Ore.HarvestCell : -1;
            foreach (var kv in harvestRocks)
            {
                float left = s.State.rocks[kv.Key];
                bool show = left > 0f;
                var go = kv.Value.go;
                if (go.activeSelf != show)
                {
                    go.SetActive(show);
                    if (Application.isPlaying)
                    {
                        fx.Sparks(go.transform.position + Vector3.up * 0.4f, 12, 5f, StoneChip);
                        bursts.Puff(go.transform.position + Vector3.up * 0.3f, 1.4f);
                    }
                }
                if (!show) continue;
                float shake = kv.Key == dug ? 0.025f * Mathf.Sin(Time.time * 50f) : 0f;
                go.transform.localScale = kv.Value.scale * (0.45f + 0.55f * left / s.Config.rockOre + shake);
            }
        }

        public void SyncDeposits()
        {
            foreach (var (gx, gy, go, _) in depositObjs) go.SetActive(s.Map.MinerAt(gx, gy) == null);
        }

        // 칸마다 한 곳뿐인 결정맥은 멀리서도 눈에 띄어야 개척할 이유가 된다
        public void ShineVeins()
        {
            if (!Application.isPlaying) return;
            foreach (var (gx, gy, go, crystal) in depositObjs)
            {
                if (!crystal || !go.activeSelf) continue;
                float seed = gx * 0.37f + gy * 0.11f;
                bool spark = Every(0.6f, seed), glow = Every(0.9f, seed);
                if (!spark && !glow || !go.GetComponentInChildren<Renderer>().isVisible) continue;
                var top = stage.AreaCenter(gx, gy, ColonyMap.MinerSize, ColonyMap.MinerSize) + Vector3.up * 1.6f;
                if (spark) fx.Sparks(top, 2, 2.5f, CrystalColor);
                if (glow) air.Glow(top + Vector3.up, Vector3.zero, 8f, 2.4f, VeinHalo);
            }
        }

        public void SyncSpoil() =>
            SyncSet(spoilObjs, s.State.miners, CreateSpoil, (m, go) => { });

        // 파낸 흙은 채굴기 앞 모서리에 쌓인다
        GameObject CreateSpoil(Miner m)
        {
            var holder = Rubble("Spoil", stage.AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) + V(-1.95f, -1.95f));
            AddRock(holder, Vector3.zero, 1.3f, m.id * 7);
            AddRock(holder, V(0.75f, -0.2f), 0.8f, m.id * 7 + 3);
            AddRock(holder, V(-0.3f, 0.7f), 0.7f, m.id * 7 + 5);
            return holder.gameObject;
        }

        Transform Rubble(string name, Vector3 at)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(stage.Surface, false);
            holder.position = at;
            return holder;
        }

        void AddRock(Transform holder, Vector3 offset, float size, int hash)
        {
            var stone = stage.Rock(art.rocksSmall, holder.position + offset, size, hash);
            if (stone != null) stone.transform.SetParent(holder, true);
        }
    }
}

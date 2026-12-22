using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 광맥과 결정맥, 로봇이 캐는 돌, 다 캔 구덩이와 파낸 흙더미
    public class OreView
    {
        static readonly Color PitColor = new Color(0.36f, 0.17f, 0.11f);
        static readonly Color PitDeepColor = new Color(0.15f, 0.07f, 0.05f);

        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly Bursts bursts;

        readonly List<(int gx, int gy, GameObject go)> depositObjs = new List<(int, int, GameObject)>();
        readonly Dictionary<int, (GameObject go, Vector3 scale)> harvestRocks = new Dictionary<int, (GameObject, Vector3)>();
        readonly Dictionary<Miner, GameObject> spoilObjs = new Dictionary<Miner, GameObject>();
        readonly List<GameObject> pitObjs = new List<GameObject>();

        public OreView(ViewStage stage, FxPool fx, Bursts bursts)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.fx = fx;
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
                        float size = crystal ? (k == 0 ? 1.9f : 1.2f) : (k == 0 ? 1.7f : 1.05f);
                        GameObject go = set.Length > 0
                            ? Model(set[(h + k) % set.Length], holder.transform, pos, size, (h + k * 61) % 360)
                            : Prim(PrimitiveType.Cube, holder.transform, pos + Vector3.up * size * 0.3f, Vector3.one * size * 0.6f, Color.white);
                        if (go == null) continue;
                        if (go.TryGetComponent<Collider>(out var col)) Kill(col);
                        if (art.depositMaterial != null)
                            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = art.depositMaterial;
                        Recolor(go, crystal ? CrystalTint : OreTint);
                    }
                    depositObjs.Add((gx, gy, holder));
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
            foreach (var (gx, gy, go) in depositObjs) go.SetActive(s.Map.MinerAt(gx, gy) == null && s.Ore.DepositAt(gx, gy) != Deposit.None);
            SyncPits();
        }

        public void SyncSpoil() =>
            SyncSet(spoilObjs, s.State.miners, CreateSpoil, (m, go) => go.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.2f, s.Ore.DugOf(m)));

        void SyncPits()
        {
            var pits = s.State.pits;
            for (int i = 0; i < pits.Count; i++)
            {
                int gx = pits[i] % s.Map.GridSide, gy = pits[i] / s.Map.GridSide;
                if (i == pitObjs.Count) pitObjs.Add(CreatePit(gx, gy));
                pitObjs[i].SetActive(!stage.Occupied(gx, gy) && !stage.Occupied(gx + 1, gy) && !stage.Occupied(gx, gy + 1) && !stage.Occupied(gx + 1, gy + 1));
            }
        }

        GameObject CreatePit(int gx, int gy)
        {
            var holder = Rubble("Pit", stage.AreaCenter(gx, gy, ColonyMap.MinerSize, ColonyMap.MinerSize));
            Kill(Prim(PrimitiveType.Cylinder, holder, holder.position + Vector3.up * 0.02f, new Vector3(3.6f, 0.01f, 3.6f), PitColor).GetComponent<Collider>());
            Kill(Prim(PrimitiveType.Cylinder, holder, holder.position + Vector3.up * 0.035f, new Vector3(2.3f, 0.01f, 2.3f), PitDeepColor).GetComponent<Collider>());
            for (int i = 0; i < 11; i++)
            {
                int h = Hash(gx * 13 + i, gy * 7 + i);
                float a = (i + h % 10 * 0.05f) / 11f * Mathf.PI * 2f, r = 1.75f + h % 7 * 0.05f;
                AddRock(holder, V(Mathf.Cos(a) * r, Mathf.Sin(a) * r), 0.5f + h % 5 * 0.1f, h);
            }
            if (Application.isPlaying)
            {
                for (int i = 0; i < 5; i++) bursts.Puff(holder.position + V(Random.Range(-1.4f, 1.4f), Random.Range(-1.4f, 1.4f)) + Vector3.up * 0.2f, 0.8f);
                fx.Sparks(holder.position + Vector3.up * 0.4f, 14, 6f, DustColor);
            }
            return holder.gameObject;
        }

        // 파낸 흙은 채굴기 앞 모서리에 쌓여 캔 만큼 커진다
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

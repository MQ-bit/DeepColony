using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;

namespace DeepColony.Game
{
    // 시설이 비계 안에서 땅 위로 솟아오르는 건설 연출. 땅이 불투명해 아직 못 지은 아랫부분을 가려 준다
    public class ScaffoldView
    {
        static readonly Color ScaffoldColor = new Color(1f, 0.72f, 0.16f);

        readonly GameSession s;
        readonly ViewStage stage;
        readonly FxPool fx;
        readonly AirFx air;

        const float SettleTime = 0.5f, PostWidth = 0.22f;

        sealed class Site
        {
            public Transform frame, beams;
            public float baseY, height, w, h, shown = 1f, done = -1f;
        }

        readonly Dictionary<object, Site> sites = new Dictionary<object, Site>();

        public ScaffoldView(ViewStage stage, FxPool fx, AirFx air)
        {
            this.stage = stage;
            s = stage.Session;
            this.fx = fx;
            this.air = air;
        }

        /// <summary>건설 진행에 맞춰 시설의 높이를 옮기고 곱할 크기를 돌려준다. left는 남은 건설 비율이고, 강화 중이면 제자리에 비계만 두른다.</summary>
        public Vector3 Raise(object key, GameObject go, int width, int depth, float left, bool working, bool upgrading)
        {
            if (!sites.TryGetValue(key, out var site))
            {
                if (left <= 0f) return Vector3.one;
                sites[key] = site = CreateSite(go, width * s.Config.cellSize, depth * s.Config.cellSize);
            }
            var ground = new Vector3(go.transform.position.x, site.baseY, go.transform.position.z);
            // 규칙은 0.1초마다 나아가므로 그대로 옮기면 움직임이 끊긴다
            site.shown = left <= 0f ? 0f : Mathf.Lerp(site.shown, left, 1f - Mathf.Exp(-10f * Time.deltaTime));
            go.transform.position = ground + Vector3.down * (upgrading ? 0f : site.height * site.shown);
            float top = site.height + 0.5f;
            if (left > 0f)
            {
                float up = Mathf.Lerp(0.6f, top, (1f - site.shown) / 0.12f);
                site.frame.position = ground + Vector3.down * (top - up);
                site.beams.position = new Vector3(ground.x, ground.y + Mathf.Min(up, Mathf.Lerp(0.6f, top, 1f - site.shown)), ground.z);
                if (working && air.Ready) Weld(site, ground);
                return Vector3.one;
            }

            if (site.done < 0f)
            {
                site.done = Time.time;
                if (air.Ready) Finish(site, ground);
            }
            float t = (Time.time - site.done) / SettleTime;
            if (t >= 1f || !Application.isPlaying)
            {
                Kill(site.frame.gameObject);
                sites.Remove(key);
                return Vector3.one;
            }
            site.frame.position = ground + Vector3.down * (top * t * t * 1.1f);
            float squash = 0.16f * Mathf.Cos(t * Mathf.PI * 3f) * (1f - t) * (1f - t);
            return new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
        }

        // 짓다가 철거되거나 부서진 자리의 비계를 치운다
        public void Clear(System.Predicate<object> stands)
        {
            if (sites.Count == 0) return;
            foreach (var key in new List<object>(sites.Keys))
            {
                if (stands(key)) continue;
                Kill(sites[key].frame.gameObject);
                sites.Remove(key);
            }
        }

        Site CreateSite(GameObject go, float w, float h)
        {
            var at = go.transform.position;
            var site = new Site { baseY = at.y, height = WorldBounds(go).max.y - at.y, w = w * 0.94f, h = h * 0.94f };
            site.frame = new GameObject("Scaffold").transform;
            site.frame.SetParent(stage.Surface, false);
            site.frame.position = at;
            site.beams = new GameObject("Beams").transform;
            site.beams.SetParent(site.frame, false);
            float x = site.w * 0.5f, z = site.h * 0.5f, top = site.height + 0.5f;
            for (int i = 0; i < 4; i++)
            {
                Bar(site.frame, at + new Vector3(i % 2 == 0 ? -x : x, top * 0.5f, i < 2 ? -z : z), new Vector3(PostWidth, top, PostWidth));
                bool side = i < 2;
                float sign = i % 2 == 0 ? -1f : 1f;
                Bar(site.beams, at + (side ? new Vector3(sign * x, 0f, 0f) : new Vector3(0f, 0f, sign * z)),
                    side ? new Vector3(PostWidth * 0.7f, PostWidth * 0.7f, site.h) : new Vector3(site.w, PostWidth * 0.7f, PostWidth * 0.7f));
            }
            return site;
        }

        void Bar(Transform parent, Vector3 at, Vector3 size)
        {
            var bar = Prim(PrimitiveType.Cube, parent, at, size, ScaffoldColor);
            Kill(bar.GetComponent<Collider>());
        }

        static Vector3 OnEdge(Site site, Vector3 ground)
        {
            float u = Random.Range(-0.45f, 0.45f), sign = Random.value < 0.5f ? -0.45f : 0.45f;
            return ground + (Random.value < 0.5f ? new Vector3(u * site.w, 0f, sign * site.h) : new Vector3(sign * site.w, 0f, u * site.h));
        }

        void Weld(Site site, Vector3 ground)
        {
            float seed = ground.x * 0.37f + ground.z * 0.61f;
            if (Every(0.28f, seed))
            {
                var at = OnEdge(site, ground);
                at.y = Random.Range(ground.y + 0.3f, site.beams.position.y);
                air.Glow(at, Vector3.zero, 1.5f, 0.16f, WeldColor);
                fx.Sparks(at, 3, 3.5f, FlashColor);
            }
            if (Every(0.16f, seed)) air.Smoke(OnEdge(site, ground) + Vector3.up * 0.2f, Vector3.up * 0.5f, 1.1f, 0.8f, DustColor);
        }

        void Finish(Site site, Vector3 ground)
        {
            int puffs = Mathf.Clamp(Mathf.RoundToInt(site.w + site.h), 6, 20);
            for (int i = 0; i < puffs; i++)
            {
                float angle = i * Mathf.PI * 2f / puffs;
                var way = new Vector3(Mathf.Cos(angle) * site.w, 0f, Mathf.Sin(angle) * site.h) * 0.5f;
                air.Smoke(ground + way + Vector3.up * 0.25f, way.normalized * 3.2f, 1.5f, 0.75f, DustColor);
            }
            var top = ground + Vector3.up * site.height;
            air.Glow(top, Vector3.zero, Mathf.Max(site.w, site.h) * 0.6f, 0.2f, FlashColor);
            fx.Sparks(top, 10, 5f, FlashColor);
        }
    }
}

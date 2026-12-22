using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public partial class WorldView
    {
        // 작업 로봇이 캐는 지표 암석. 남은 양만큼 작아지다가 다 캐면 사라진다
        static readonly Color StoneTint = new Color(1.15f, 1.05f, 0.9f);
        readonly Dictionary<int, (GameObject go, Vector3 scale)> harvestRocks = new Dictionary<int, (GameObject, Vector3)>();

        void BuildHarvestRocks()
        {
            int side = s.Map.GridSide;
            for (int i = 0; i < s.State.rocks.Length; i++)
            {
                if (s.State.rocks[i] <= 0f) continue;
                int gx = i % side, gy = i / side;
                var go = Rock(art.rocksLarge, Cell(gx, gy), s.Config.cellSize * 0.8f, Hash(gx * 3 + 5, gy * 7 + 1));
                if (go == null) continue;
                go.name = "HarvestRock";
                // 붉은 장식 돌·금빛 광맥과 구분되게 회색 광석 재질에 밝은 돌빛을 입힌다
                if (art.depositMaterial != null)
                    foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = art.depositMaterial;
                Recolor(go, StoneTint);
                harvestRocks[i] = (go, go.transform.localScale);
            }
        }

        void SyncHarvestRocks()
        {
            int dug = bots.Exists(b => b.servicing && b.route.Count == 0 && !b.carrying && b.job is string) ? s.Ore.HarvestCell : -1;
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
                        Sparks(go.transform.position + Vector3.up * 0.4f, 12, 5f, StoneChip);
                        Puff(go.transform.position + Vector3.up * 0.3f, 1.4f);
                    }
                }
                if (!show) continue;
                float shake = kv.Key == dug ? 0.025f * Mathf.Sin(Time.time * 50f) : 0f;
                go.transform.localScale = kv.Value.scale * (0.45f + 0.55f * left / s.Config.rockOre + shake);
            }
        }

        Light sun;
        float sunIntensity;
        Color sunColor, skyColor, equatorColor, groundColor, flatAmbient;
        static readonly Color NightTint = new Color(0.45f, 0.55f, 0.9f);
        const float DaylightFade = 6f;

        /// <summary>1은 한낮, 0은 한밤. 안개와 배경색도 이 값으로 어두워진다.</summary>
        public static float Daylight = 1f;

        // 낮밤이 바뀌기 전후 몇 초에 걸쳐 햇빛과 주변광을 푸르고 어둡게 바꾼다
        void ApplyDaylight()
        {
            // RenderSettings는 씬에 저장되므로 편집 모드에서는 건드리지 않는다
            if (!Application.isPlaying) return;
            if (sun == null)
            {
                sun = RenderSettings.sun;
                if (sun == null)
                    foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional) { sun = l; break; }
                if (sun == null) return;
                sunIntensity = sun.intensity;
                sunColor = sun.color;
                skyColor = RenderSettings.ambientSkyColor;
                equatorColor = RenderSettings.ambientEquatorColor;
                groundColor = RenderSettings.ambientGroundColor;
                flatAmbient = RenderSettings.ambientLight;
            }
            float t = s.State.time % s.Day.CycleLength, day = s.Config.dayLength, cycle = s.Day.CycleLength;
            float light = t < day - DaylightFade ? 1f
                : t < day ? 1f - (t - (day - DaylightFade)) / DaylightFade
                : t < cycle - DaylightFade ? 0f
                : (t - (cycle - DaylightFade)) / DaylightFade;
            light = Mathf.SmoothStep(0f, 1f, light);
            Daylight = light;
            sun.intensity = sunIntensity * Mathf.Lerp(0.22f, 1f, light);
            sun.color = Color.Lerp(sunColor * NightTint, sunColor, light);
            RenderSettings.ambientSkyColor = Color.Lerp(skyColor * NightTint * 0.5f, skyColor, light);
            RenderSettings.ambientEquatorColor = Color.Lerp(equatorColor * NightTint * 0.5f, equatorColor, light);
            RenderSettings.ambientGroundColor = Color.Lerp(groundColor * NightTint * 0.5f, groundColor, light);
            RenderSettings.ambientLight = Color.Lerp(flatAmbient * NightTint * 0.5f, flatAmbient, light);
        }

        // 플레이 중 바꾼 씬 조명을 원래대로 돌려 놓는다
        void RestoreDaylight()
        {
            Daylight = 1f;
            if (sun == null) return;
            sun.intensity = sunIntensity;
            sun.color = sunColor;
            RenderSettings.ambientSkyColor = skyColor;
            RenderSettings.ambientEquatorColor = equatorColor;
            RenderSettings.ambientGroundColor = groundColor;
            RenderSettings.ambientLight = flatAmbient;
        }
    }
}

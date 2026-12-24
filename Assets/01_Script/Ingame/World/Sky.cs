using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;

namespace DeepColony.Game
{
    // 낮밤에 따른 햇빛과 주변광, 화면 가장자리의 안개
    public class Sky
    {
        static readonly Color NightTint = new Color(0.45f, 0.55f, 0.9f);

        readonly GameSession s;

        const float DaylightFade = 6f;

        /// <summary>1은 한낮, 0은 한밤. 안개와 배경색도 이 값으로 어두워진다.</summary>
        public static float Daylight = 1f;
        static readonly int Night = Shader.PropertyToID("_Night");

        Light sun;
        float sunIntensity;
        Color sunColor, skyColor, equatorColor, groundColor, flatAmbient;

        public Sky(ViewStage stage)
        {
            s = stage.Session;
        }

        // 낮밤이 바뀌기 전후 몇 초에 걸쳐 햇빛과 주변광을 푸르고 어둡게 바꾼다
        public void Sync()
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
            Shader.SetGlobalFloat(Night, 1f - light);
            sun.intensity = sunIntensity * Mathf.Lerp(0.22f, 1f, light);
            sun.color = Color.Lerp(sunColor * NightTint, sunColor, light);
            RenderSettings.ambientSkyColor = Color.Lerp(skyColor * NightTint * 0.5f, skyColor, light);
            RenderSettings.ambientEquatorColor = Color.Lerp(equatorColor * NightTint * 0.5f, equatorColor, light);
            RenderSettings.ambientGroundColor = Color.Lerp(groundColor * NightTint * 0.5f, groundColor, light);
            RenderSettings.ambientLight = Color.Lerp(flatAmbient * NightTint * 0.5f, flatAmbient, light);
        }

        // 플레이 중 바꾼 씬 조명을 원래대로 돌려 놓는다
        public void Restore()
        {
            Daylight = 1f;
            Shader.SetGlobalFloat(Night, 0f);
            if (sun == null) return;
            sun.intensity = sunIntensity;
            sun.color = sunColor;
            RenderSettings.ambientSkyColor = skyColor;
            RenderSettings.ambientEquatorColor = equatorColor;
            RenderSettings.ambientGroundColor = groundColor;
            RenderSettings.ambientLight = flatAmbient;
        }

        /// <summary>안개 시작·끝을 카메라 거리에 맞춘다. 확대해도 맵 안은 맑고 가장자리 너머만 흐려진다.</summary>
        public static void ApplyHaze(Camera cam, float distance)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            var haze = Color.Lerp(HazeColor * NightTint * 0.4f, HazeColor, Daylight);
            RenderSettings.fogColor = haze;
            // 화면 위쪽 끝이 카메라에서 거리의 약 1.35배라, 그 너머부터 짙어지게 비율로 둔다
            RenderSettings.fogStartDistance = distance * 1.05f;
            RenderSettings.fogEndDistance = distance * 2.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = haze;
        }
    }
}

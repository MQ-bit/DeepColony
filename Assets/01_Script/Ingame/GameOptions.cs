using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>플레이어가 고르는 설정. 이 기기에 저장된다.</summary>
    public static class GameOptions
    {
        public const int MaxVolume = 10;

        static int music = PlayerPrefs.GetInt("music", MaxVolume), effects = PlayerPrefs.GetInt("effects", MaxVolume);
        static bool edgeScroll = PlayerPrefs.GetInt("edgeScroll", 1) == 1;

        public static int Music
        {
            get => music;
            set => PlayerPrefs.SetInt("music", music = Mathf.Clamp(value, 0, MaxVolume));
        }

        public static int Effects
        {
            get => effects;
            set => PlayerPrefs.SetInt("effects", effects = Mathf.Clamp(value, 0, MaxVolume));
        }

        /// <summary>마우스를 화면 끝에 대면 카메라가 움직일지.</summary>
        public static bool EdgeScroll
        {
            get => edgeScroll;
            set => PlayerPrefs.SetInt("edgeScroll", (edgeScroll = value) ? 1 : 0);
        }
    }
}

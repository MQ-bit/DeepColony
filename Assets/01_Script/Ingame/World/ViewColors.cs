using UnityEngine;

namespace DeepColony.Game
{
    // 여러 표시 클래스가 함께 쓰는 색
    public static class ViewColors
    {
        public static readonly Color SteamColor = new Color(0.93f, 0.97f, 1f, 0.75f);
        public static readonly Color WeldColor = new Color(0.65f, 0.88f, 1f, 1f);
        public static readonly Color PowerColor = new Color(0.12f, 0.62f, 1f, 1f);
        public static readonly Color StoneTint = new Color(1.15f, 1.05f, 0.9f);
        public static readonly Color TracerColor = new Color(1f, 0.88f, 0.4f);
        public static readonly Color ShellColor = new Color(1f, 0.55f, 0.2f);
        public static readonly Color FlashColor = new Color(1f, 0.97f, 0.75f);
        // 총력전의 탄과 열기. 주황 땅에서도 갈리도록 붉은 쪽으로 두고, 탄은 1을 넘겨 번지게 한다
        public static readonly Color HotShot = new Color(2.8f, 0.8f, 0.2f);
        public static readonly Color HeatColor = new Color(1f, 0.32f, 0.08f);
        // 팔레트 텍스처에 곱해지므로 1보다 커야 번쩍인다
        public static readonly Color HitColor = new Color(2.6f, 2.6f, 2.6f);
        // 우리 편이 피해를 입은 순간. 적을 맞힌 흰색과 헷갈리지 않게 붉다
        public static readonly Color HurtColor = new Color(2.6f, 0.7f, 0.5f);
        public static readonly Color StoneChip = new Color(0.8f, 0.74f, 0.62f);
        public static readonly Color OreChip = new Color(1f, 0.74f, 0.2f);
        public static readonly Color GooColor = new Color(0.6f, 0.3f, 0.75f);
        public static readonly Color DustColor = new Color(0.8f, 0.5f, 0.32f);
        public static readonly Color Selected = new Color(0.45f, 1f, 0.55f);
        public static readonly Color GunColor = new Color(0.5f, 0.55f, 0.6f);
        public static readonly Color OffColor = new Color(0.25f, 0.25f, 0.25f);
        public static readonly Color CrystalColor = new Color(0.7f, 0.3f, 1f);
        public static readonly Color HazeColor = new Color(0.74f, 0.47f, 0.34f);
        public static readonly Color OreTint = new Color(1.7f, 1.25f, 0.32f);
        public static readonly Color CrystalTint = new Color(1.25f, 0.6f, 1.5f);
    }
}

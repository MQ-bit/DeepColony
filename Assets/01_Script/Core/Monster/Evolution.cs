using System;

namespace DeepColony.Core
{
    // 침공 차수에 따라 오르는 무리의 단계와, 섞여 오는 정예.
    // 체력은 이미 시간에 따라 곱으로 크므로 단계 자체는 능력치를 올리지 않는다
    public static class Evolution
    {
        public const int WavesPerStage = 3;
        public const float EliteDamage = 1.3f, EliteSize = 1.25f, EliteRunner = 1.3f, EliteReach = 9f / 7f, EliteShell = 0.5f;
        const float EliteMax = 0.3f;

        static readonly string[] Titles = { "원생", "각성", "변이", "흉포", "갑각", "재앙" };

        public static int StageOf(int wave) => Math.Max(0, (wave - 1) / WavesPerStage);

        public static string NameOf(int stage) => stage < Titles.Length ? Titles[stage] : $"{Titles[^1]} {stage - Titles.Length + 2}";

        public static float EliteShare(int stage) => stage <= 0 ? 0f : Math.Min(EliteMax, 0.05f + 0.05f * stage);

        public static int ElitesIn(int count, int stage) => (int)(count * EliteShare(stage) + 0.5f);

        /// <summary>정예를 줄 전체에 고르게 섞는다. 줄은 종류별로 이어져 있어서 모든 종류에 돌아간다.</summary>
        internal static bool IsElite(int index, int count, int elites) => (index + 1) * elites / count > index * elites / count;

        // 브루트는 원래 단단해서 덜 올린다
        internal static float EliteHp(MonsterType type) => type == MonsterType.Stomper ? 1.5f : 2f;
    }
}

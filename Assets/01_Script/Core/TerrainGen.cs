using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    /// <summary>지상 높이를 시드로 만든다. 블록(2×2칸)마다 0 평지, 1 낮은 대지, 2 높은 대지. 대지 위에는 지을 수 없다.</summary>
    public static class TerrainGen
    {
        public const float Low = 0.55f, High = 0.64f;
        public const int MaxRaisedPerRegion = 8;

        /// <summary>seed 0은 전부 평지다.</summary>
        public static int[] Generate(uint seed, int blocksPerSide, int blocksPerRegion)
        {
            int n = blocksPerSide, per = blocksPerRegion;
            var level = new int[n * n];
            if (seed == 0) return level;
            var value = new float[n * n];
            for (int by = 0; by < n; by++)
            for (int bx = 0; bx < n; bx++)
            {
                int i = by * n + bx;
                value[i] = 0.65f * Noise(seed, bx * 0.23f, by * 0.23f) + 0.35f * Noise(seed ^ 0x9E3779B9u, bx * 0.51f, by * 0.51f);
                int lx = bx % per, ly = by % per;
                // 칸 가운데 2×2 블록에는 본부나 광산 입구가 들어간다
                bool center = lx >= 1 && lx <= per - 2 && ly >= 1 && ly <= per - 2;
                level[i] = center ? 0 : value[i] > High ? 2 : value[i] > Low ? 1 : 0;
            }

            int regions = n / per;
            for (int r = 0; r < regions * regions; r++)
            {
                var raised = new List<int>();
                for (int by = 0; by < per; by++)
                for (int bx = 0; bx < per; bx++)
                {
                    int i = (r / regions * per + by) * n + r % regions * per + bx;
                    if (level[i] > 0) raised.Add(i);
                }
                if (raised.Count <= MaxRaisedPerRegion) continue;
                raised.Sort((a, b) => value[a] != value[b] ? value[a].CompareTo(value[b]) : a.CompareTo(b));
                for (int k = 0; k < raised.Count - MaxRaisedPerRegion; k++) level[raised[k]] = 0;
            }

            // 높은 대지는 낮은 대지로 둘러 계단처럼 보이게 한다
            var before = (int[])level.Clone();
            for (int by = 0; by < n; by++)
            for (int bx = 0; bx < n; bx++)
            {
                if (before[by * n + bx] != 2) continue;
                for (int d = 0; d < Dirs.Count; d++)
                {
                    int x = bx + (int)Dirs.X[d], y = by + (int)Dirs.Z[d];
                    if (x >= 0 && y >= 0 && x < n && y < n && before[y * n + x] == 0) { level[by * n + bx] = 1; break; }
                }
            }
            return level;
        }

        /// <summary>흙 색 얼룩용 0~1 노이즈. 높이 노이즈와 무늬가 겹치지 않게 시드를 섞는다.</summary>
        public static float Soil(uint seed, float x, float y) =>
            0.7f * Noise(seed ^ 0x5BD1E995u, x, y) + 0.3f * Noise(seed ^ 0x27D4EB2Fu, x * 2.7f, y * 2.7f);

        static uint Hash(uint seed, int x, int y)
        {
            uint h = seed ^ (uint)x * 374761393u ^ (uint)y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        static float Lattice(uint seed, int x, int y) => (Hash(seed, x, y) & 0xFFFFFF) / 16777215f;

        static float Noise(uint seed, float x, float y)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = fx * fx * (3f - 2f * fx), v = fy * fy * (3f - 2f * fy);
            float a = Lattice(seed, x0, y0), b = Lattice(seed, x0 + 1, y0);
            float c = Lattice(seed, x0, y0 + 1), d = Lattice(seed, x0 + 1, y0 + 1);
            float bottom = a + (b - a) * u, top = c + (d - c) * u;
            return bottom + (top - bottom) * v;
        }
    }
}

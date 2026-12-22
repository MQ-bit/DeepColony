using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    public enum Landscape { Landing, Plain, Ridge, OreBelt, Wreck }

    /// <summary>지상 높이를 시드로 만든다. 블록(2×2칸)마다 0 평지, 1 언덕 또는 경사로. 대지 위에는 지을 수 없다.</summary>
    public static class TerrainGen
    {
        public const int MaxRaisedPerRegion = 32;

        // 본부에서 뻗는 네 방향은 서로 다른 개척지다. 시드에 따라 회전하고 외곽에서 경계를 흔든다.
        public static Landscape LandscapeAt(uint seed, int region, int side, int start)
        {
            if (seed == 0 || region == start) return Landscape.Landing;
            int dx = region % side - start % side, dy = region / side - start / side;
            uint hash = Hash(seed, dx, dy);
            bool horizontal = Math.Abs(dx) == Math.Abs(dy) ? (hash & 1) == 0 : Math.Abs(dx) > Math.Abs(dy);
            int dir = horizontal ? (dx > 0 ? 1 : 3) : (dy > 0 ? 0 : 2);
            var kind = (Landscape)(1 + ((dir + (int)(Hash(seed, 0, 0) & 3)) % 4));
            // 추락선은 첫 개척지 한 곳에만 남긴다.
            if (kind == Landscape.Wreck && Math.Abs(dx) + Math.Abs(dy) > 1)
                return (Landscape)(1 + (hash >> 8) % 3);
            return kind;
        }

        /// <summary>seed 0은 전부 평지다.</summary>
        public static int[] Generate(uint seed, int blocksPerSide, int blocksPerRegion, int start = -1) =>
            Generate(seed, blocksPerSide, blocksPerRegion, start, out _);

        public static int[] Generate(uint seed, int blocksPerSide, int blocksPerRegion, int start, out int[] ramps)
        {
            ramps = new int[blocksPerSide * blocksPerSide];
            Array.Fill(ramps, -1);
            int n = blocksPerSide, per = blocksPerRegion;
            var level = new int[n * n];
            if (seed == 0) return level;
            int regions = n / per;
            if (start < 0) start = regions * regions / 2;
            float angle = Lattice(seed, 7, 11) * 3.141593f;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            var value = new float[n * n];
            for (int by = 0; by < n; by++)
                for (int bx = 0; bx < n; bx++)
                {
                    int i = by * n + bx;
                    // 구역 경계와 무관한 두 줄의 굽은 능선과 그 사이의 저지대
                    float bend = (Noise(seed, bx * 0.12f, by * 0.12f) - 0.5f) * 4f;
                    float across = (bx - n * 0.5f) * cos + (by - n * 0.5f) * sin + bend;
                    float ridge = Math.Max(0f, 1f - Math.Abs(Math.Abs(across) - n * 0.21f) / (n * 0.12f));
                    float rock = Noise(seed ^ 0x9E3779B9u, bx * 0.38f, by * 0.38f);
                    value[i] = 0.54f * ridge + 0.65f * rock;
                    var kind = LandscapeAt(seed, by / per * regions + bx / per, regions, start);
                    float threshold = kind == Landscape.Plain ? 0.73f : kind == Landscape.Ridge ? 0.36f : 0.49f;
                    int lx = bx % per, ly = by % per;
                    // 칸 가운데 2×2 블록에는 본부나 광산 입구가 들어간다
                    int clear = kind == Landscape.Landing ? 2 : 1;
                    bool center = Math.Abs(2 * lx + 1 - per) < 2 * clear && Math.Abs(2 * ly + 1 - per) < 2 * clear;
                    // 외곽 한 줄은 모든 진입로가 서로 이어지는 평지로 둔다.
                    bool edge = bx == 0 || by == 0 || bx == n - 1 || by == n - 1;
                    level[i] = !center && !edge && value[i] > threshold ? 1 : 0;
                }

            for (int r = 0; r < regions * regions; r++)
            {
                var raised = new List<int>();
                for (int by = 0; by < per; by++)
                    for (int bx = 0; bx < per; bx++)
                    {
                        int i = (r / regions * per + by) * n + r % regions * per + bx;
                        if (level[i] > 0) raised.Add(i);
                    }
                var kind = LandscapeAt(seed, r, regions, start);
                int limit = kind == Landscape.Plain ? 8 : kind == Landscape.Landing ? 16 : MaxRaisedPerRegion;
                if (raised.Count <= limit) continue;
                raised.Sort((a, b) => value[a] != value[b] ? value[a].CompareTo(value[b]) : a.CompareTo(b));
                for (int k = 0; k < raised.Count - limit; k++) level[raised[k]] = 0;
            }

            ConnectLowlands(level, n);
            ShapeHills(level, ramps, n);
            return level;
        }

        public static int Neighbor(int index, int dir, int n)
        {
            int x = index % n + (int)Dirs.X[dir], y = index / n + (int)Dirs.Z[dir];
            return x < 0 || y < 0 || x >= n || y >= n ? -1 : y * n + x;
        }

        // 외곽에서 닿지 않는 분지가 있으면 가장 적은 블록을 깎는 길을 연다.
        static void ConnectLowlands(int[] level, int n)
        {
            var cost = new int[level.Length];
            var prev = new int[level.Length];
            Array.Fill(cost, int.MaxValue);
            var queue = new LinkedList<int>();
            cost[0] = 0;
            queue.AddFirst(0);
            while (queue.Count > 0)
            {
                int i = queue.First.Value;
                queue.RemoveFirst();
                for (int d = 0; d < 4; d++)
                {
                    int j = Neighbor(i, d, n);
                    if (j < 0 || cost[j] <= cost[i] + level[j]) continue;
                    cost[j] = cost[i] + level[j];
                    prev[j] = i;
                    if (level[j] == 0) queue.AddFirst(j);
                    else queue.AddLast(j);
                }
            }
            for (int i = 0; i < level.Length; i++)
                if (level[i] == 0 && cost[i] > 0)
                    for (int j = i; cost[j] > 0; j = prev[j])
                    {
                        level[j] = 0;
                        cost[j] = 0;
                    }
        }

        // 경사로는 내리막 방향과 반대편 정상으로만 통행한다.
        public static bool CanStep(int[] level, int[] ramps, int n, int i, int d)
        {
            int j = Neighbor(i, d, n);
            if (j < 0) return false;
            int Edge(int cell, int dir)
            {
                int down = ramps[cell];
                if (down < 0) return level[cell];
                return dir == down ? 0 : dir == (down + 2) % 4 ? 1 : -1;
            }
            int h = Edge(i, d);
            return h >= 0 && h == Edge(j, (d + 2) % 4);
        }

        static void ShapeHills(int[] level, int[] ramps, int n)
        {
            var visited = new bool[level.Length];
            var hill = new List<int>();
            var reachable = new HashSet<int>();
            var queue = new Queue<int>();
            for (int root = 0; root < level.Length; root++)
            {
                if (level[root] == 0 || visited[root]) continue;
                hill.Clear();
                hill.Add(root);
                visited[root] = true;
                for (int k = 0; k < hill.Count; k++)
                    for (int d = 0; d < 4; d++)
                    {
                        int j = Neighbor(hill[k], d, n);
                        if (j < 0 || visited[j] || level[j] == 0) continue;
                        visited[j] = true;
                        hill.Add(j);
                    }
                if (hill.Count <= 2) continue;
                // 양 끝에서 시도하되 경사로를 놓아 정상 일부가 고립되면 취소한다.
                int first = -1;
                bool TryRamp(int i)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int foot = Neighbor(i, d, n), top = Neighbor(i, (d + 2) % 4, n);
                        if (level[foot] != 0 || level[top] != 1 || ramps[top] >= 0) continue;
                        ramps[i] = d;
                        reachable.Clear();
                        reachable.Add(i);
                        queue.Enqueue(i);
                        while (queue.Count > 0)
                        {
                            int a = queue.Dequeue();
                            for (int dir = 0; dir < 4; dir++)
                            {
                                int b = Neighbor(a, dir, n);
                                if (level[b] == 1 && CanStep(level, ramps, n, a, dir) && reachable.Add(b))
                                    queue.Enqueue(b);
                            }
                        }
                        if (reachable.Count == hill.Count) return true;
                        ramps[i] = -1;
                    }
                    return false;
                }
                foreach (int i in hill)
                    if (TryRamp(i)) { first = i; break; }
                if (first < 0)
                {
                    for (int k = 2; k < hill.Count; k++) level[hill[k]] = 0;
                }
                else if (hill.Count >= 5)
                {
                    for (int k = hill.Count - 1; k >= 0; k--)
                        if (hill[k] != first && TryRamp(hill[k])) break;
                }
            }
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

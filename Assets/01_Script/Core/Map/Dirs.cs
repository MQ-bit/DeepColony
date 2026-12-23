namespace DeepColony.Core
{
    // 0=북 1=동 2=남 3=서. 월드 +z가 북쪽.
    public static class Dirs
    {
        public const int Count = 4;
        public static readonly string[] Names = { "북", "동", "남", "서" };
        public static readonly float[] X = { 0f, 1f, 0f, -1f };
        public static readonly float[] Z = { 1f, 0f, -1f, 0f };

        public static string Text(int[] dirs)
        {
            var parts = new string[dirs.Length];
            for (int i = 0; i < dirs.Length; i++) parts[i] = Names[dirs[i]];
            return string.Join(", ", parts);
        }
    }
}

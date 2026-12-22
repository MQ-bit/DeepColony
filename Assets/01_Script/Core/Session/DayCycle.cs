namespace DeepColony.Core
{
    // 낮과 밤.
    public class DayCycle
    {
        readonly GameConfig config;
        readonly GameState state;

        internal DayCycle(GameConfig config, GameState state)
        {
            this.config = config;
            this.state = state;
        }

        public float CycleLength => config.dayLength + config.nightLength;
        public bool IsNight => state.time % CycleLength >= config.dayLength - 1e-4f;

        /// <summary>다음 낮밤 전환까지 남은 초.</summary>
        public float SecondsToSwitch
        {
            get
            {
                float t = state.time % CycleLength;
                return IsNight ? CycleLength - t : config.dayLength - t;
            }
        }
    }
}

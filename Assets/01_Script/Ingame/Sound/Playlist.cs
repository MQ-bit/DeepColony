using UnityEngine;

namespace DeepColony.Game
{
    // 곡 목록을 차례로 이어서 튼다. 꺼졌다 켜지면 멈춘 곡의 멈춘 자리부터 잇는다.
    public sealed class Playlist
    {
        const float FadeTime = 1.5f, TrackFadeIn = 0.5f, TrackFadeOut = 3f;

        readonly AudioSource source;
        readonly (string name, float volume)[] tracks;
        float level, elapsed;
        bool playing;

        public int Index { get; private set; } = -1;

        public Playlist(AudioSource source, (string name, float volume)[] tracks)
        {
            this.source = source;
            this.tracks = tracks;
        }

        public void Sync(bool on, float dt)
        {
            level = Mathf.MoveTowards(level, on ? 1f : 0f, dt / FadeTime);
            if (!on && level <= 0f)
            {
                if (playing) source.Pause();
                playing = false;
                return;
            }
            if (source.clip == null) Next();
            else if (!playing) source.UnPause();
            playing = true;

            float length = source.clip.length, time = source.time;
            if (source.clip.loadState == AudioDataLoadState.Loaded) elapsed += dt;
            // isPlaying은 곡을 불러오거나 브라우저가 소리를 막는 동안에도 꺼지고, time은 곡이 끝나면 0으로 돌아가서 흐른 시간을 함께 본다
            if (!source.isPlaying && elapsed > length - 1f)
            {
                Next();
                return;
            }
            source.volume = tracks[Index].volume * GameOptions.Music / GameOptions.MaxVolume * level * Mathf.Clamp01(time / TrackFadeIn) * Mathf.Clamp01((length - time) / TrackFadeOut);
        }

        void Next()
        {
            // 웹에서는 곡 하나가 메모리를 많이 차지하므로 지나간 곡은 내린다
            var done = source.clip;
            Index = (Index + 1) % tracks.Length;
            source.clip = Resources.Load<AudioClip>("Music/" + tracks[Index].name);
            source.volume = 0f;
            elapsed = 0f;
            source.Play();
            if (done != null) Resources.UnloadAsset(done);
        }
    }
}

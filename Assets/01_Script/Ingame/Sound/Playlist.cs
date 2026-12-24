using UnityEngine;

namespace DeepColony.Game
{
    // 곡이 끝나거나 꺼졌다 켜질 때마다 방금 튼 곡이 아닌 곡을 무작위로 고른다.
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
                if (playing) source.Stop();
                playing = false;
                return;
            }
            if (!playing) Next();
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
            Index = Index < 0 ? Random.Range(0, tracks.Length) : (Index + Random.Range(1, tracks.Length)) % tracks.Length;
            source.clip = Resources.Load<AudioClip>("Music/" + tracks[Index].name);
            source.volume = 0f;
            elapsed = 0f;
            source.Play();
            if (done != null) Resources.UnloadAsset(done);
        }
    }
}

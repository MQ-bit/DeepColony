using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>효과음. 이름이 곧 Resources/Sfx의 파일 이름이다.</summary>
    public enum Sfx
    {
        Gun, HqGun, Emergency, Kestrel, Bastion, MechDown,
        NibblerAttack, SpitterAttack, StomperAttack, FlapperAttack, ShellHit, SmallDeath, StomperDeath,
        Place, Built, Collapse, HqDown, Alarm, Win, GameOver, Click, Fail,
        AllOut, Upgrade, RankUp, Breakthrough, Select, Move, MechOut, EngineerOut, Muster, Quake, Success, Demolish
    }

    // 게임의 모든 소리를 맡는 싱글톤. 화면 클래스는 SoundManager.Play만 부르고, 경보나 완공처럼 상태로 알 수 있는 것은 여기서 알아챈다.
    // 데모 씬과 편집 모드 미리보기에는 매니저가 없어서 Play가 아무 일도 하지 않는다.
    public class SoundManager : MonoBehaviour
    {
        const int Voices = 24;
        // 폭발이 겹쳐도 출력이 한계를 넘어 찢어지지 않게 남겨 두는 여유
        const float Master = 0.75f, SfxVolume = 0.8f;
        // 포탑이 많아도 같은 소리는 이 간격보다 촘촘히 내지 않는다
        const float MinGap = 0.06f;
        const float LoopHold = 0.2f, LoopFade = 0.1f;
        const string MuteKey = "mute";

        // 음량은 원곡마다 다른 크기를 맞춘 값이다
        public static readonly (string name, float volume)[] Calm = { ("EndlessVoid", 0.43f), ("OuterSpace", 0.19f), ("SolarSail", 0.33f) };
        public static readonly (string name, float volume)[] Battle = { ("HunterClass", 0.16f), ("NeuralMalfunction", 0.2f), ("BruteForce", 0.19f) };

        static float EffectVolume => SfxVolume * GameOptions.Effects / GameOptions.MaxVolume;

        public static SoundManager Instance { get; private set; }

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(Sfx)).Length];
        readonly float[] lastPlayed = new float[Enum.GetValues(typeof(Sfx)).Length];
        readonly Dictionary<object, bool> built = new Dictionary<object, bool>();
        Playlist calm, battle;
        Loop flame, laser;
        GameState seen;
        Phase phase;
        int rank, crew, crewQueue, musteredWave;
        float allOut;
        bool quaking;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = Resources.Load<AudioClip>("Sfx/" + (Sfx)i);
                lastPlayed[i] = -1f;
            }
            for (int i = 0; i < Voices; i++) voices[i] = AddSource();
            flame = new Loop(AddSource(), "Flame");
            laser = new Loop(AddSource(), "Laser");
            calm = new Playlist(AddSource(), Calm);
            battle = new Playlist(AddSource(), Battle);
            AudioListener.volume = PlayerPrefs.GetInt(MuteKey, 0) == 1 ? 0f : Master;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        public static void Play(Sfx sfx, float volume = 1f)
        {
            if (Instance != null) Instance.PlayOne(sfx, volume);
        }

        /// <summary>화염을 쏘는 동안 계속 부른다. 부르지 않으면 곧 꺼진다.</summary>
        public static void Flame()
        {
            if (Instance != null) Instance.flame.Hold();
        }

        /// <summary>광선을 쏘는 동안 계속 부른다. 부르지 않으면 곧 꺼진다.</summary>
        public static void Laser()
        {
            if (Instance != null) Instance.laser.Hold();
        }

        public static bool Muted => AudioListener.volume <= 0f;

        public static void ToggleMute()
        {
            bool mute = !Muted;
            AudioListener.volume = mute ? 0f : Master;
            PlayerPrefs.SetInt(MuteKey, mute ? 1 : 0);
        }

        void PlayOne(Sfx sfx, float volume = 1f)
        {
            int i = (int)sfx;
            if (Time.unscaledTime - lastPlayed[i] < MinGap) return;
            var voice = Array.Find(voices, v => !v.isPlaying);
            if (voice == null) return;
            lastPlayed[i] = Time.unscaledTime;
            voice.clip = clips[i];
            voice.volume = EffectVolume * volume;
            // 자주 나는 전투음은 높이를 조금씩 바꿔 기계처럼 똑같이 들리지 않게 한다
            voice.pitch = sfx <= Sfx.StomperDeath ? UnityEngine.Random.Range(0.95f, 1.05f) : 1f;
            voice.Play();
        }

        /// <summary>매 프레임 한 번, 화면을 갱신한 뒤에 부른다.</summary>
        public void Sync(GameSession session)
        {
            var s = session.State;
            bool fresh = s != seen;
            if (fresh)
            {
                seen = s;
                phase = s.phase;
                built.Clear();
                musteredWave = 0;
            }
            foreach (var b in s.buildings) WatchSite(b, b.Built, fresh);
            foreach (var m in s.miners) WatchSite(m, m.Built, fresh);
            if (s.phase != phase)
            {
                phase = s.phase;
                if (phase == Phase.Alarm) PlayOne(Sfx.Alarm);
                else if (phase == Phase.Maintenance) PlayOne(Sfx.Win);
                else if (phase == Phase.Lost) PlayOne(Sfx.GameOver);
            }
            WatchEvents(session, fresh);

            float dt = Time.unscaledDeltaTime;
            bool fighting = phase == Phase.Alarm || phase == Phase.Combat;
            calm.Sync(!fighting && !s.Over, dt);
            battle.Sync(fighting, dt);
            flame.Sync(dt);
            laser.Sync(dt);
        }

        void WatchEvents(GameSession session, bool fresh)
        {
            var s = session.State;
            bool quake = session.Invasion.DisasterActive;
            if (!fresh)
            {
                if (s.mineRank > rank) PlayOne(Sfx.RankUp);
                // 메카를 해체해도 엔지니어가 늘어서 대기열이 줄었는지 함께 본다
                if (s.crew > crew && s.crewQueue.Count < crewQueue) PlayOne(Sfx.EngineerOut);
                if (s.allOut > allOut) PlayOne(Sfx.AllOut);
                if (quake && !quaking) PlayOne(Sfx.Quake);
                if (musteredWave != s.waveNumber && s.enemies.Exists(e => e.waited > 0f && !e.charging))
                {
                    musteredWave = s.waveNumber;
                    PlayOne(Sfx.Muster);
                }
            }
            (rank, crew, crewQueue, allOut, quaking) = (s.mineRank, s.crew, s.crewQueue.Count, s.allOut, quake);
        }

        void WatchSite(object site, bool done, bool fresh)
        {
            bool known = built.TryGetValue(site, out bool was);
            built[site] = done;
            if (fresh) return;
            if (!known) PlayOne(Sfx.Place);
            else if (done && !was) PlayOne(Sfx.Built);
        }

        // 여럿이 함께 쏴도 하나만 이어서 튼다
        class Loop
        {
            readonly AudioSource source;
            float until;

            public Loop(AudioSource source, string clip)
            {
                this.source = source;
                source.clip = Resources.Load<AudioClip>("Sfx/" + clip);
                source.loop = true;
            }

            public void Hold() => until = Time.unscaledTime + LoopHold;

            public void Sync(float dt)
            {
                bool on = Time.unscaledTime < until;
                source.volume = Mathf.MoveTowards(source.volume, on ? EffectVolume : 0f, dt / LoopFade);
                if (on && !source.isPlaying)
                {
                    source.volume = 0f;
                    source.Play();
                }
                else if (!on && source.volume <= 0f && source.isPlaying) source.Stop();
            }
        }

#if !UNITY_EDITOR
        // 게임도 함께 멈추므로 다른 탭을 보는 동안 음악만 흐르지 않게 한다
        void OnApplicationFocus(bool focus) => AudioListener.pause = !focus;
#endif
    }
}

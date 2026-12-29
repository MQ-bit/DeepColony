using System;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 배치는 Login.uxml, 모양은 Login.uss에 있다
    [RequireComponent(typeof(UIDocument))]
    public class LoginScreen : MonoBehaviour
    {
        const string GameScene = "SampleScene";
        const int RetryMs = 10000;

        TextField email, password, nickname;
        Label message, notice;
        Button start, fresh, ranks, options, submit, change, guest, back;
        VisualElement form;
        SettingsScreen settings;
        RankingScreen ranking;
        bool signingUp, busy, discarding;

        // 게임에서 시작 화면으로 돌아왔으면 다시 로그인하지 않는다
        static bool Ready => Account.LoggedIn && GameData.Tables != null && RunSave.Loaded;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            email = root.Q<TextField>("email");
            password = root.Q<TextField>("password");
            nickname = root.Q<TextField>("nickname");
            message = root.Q<Label>("message");
            notice = root.Q<Label>("notice");
            submit = root.Q<Button>("submit");
            change = root.Q<Button>("change");
            form = root.Q("form");
            start = root.Q<Button>("start");
            fresh = root.Q<Button>("fresh");
            ranks = root.Q<Button>("ranks");
            options = root.Q<Button>("options");
            settings = new SettingsScreen(root.Q("login"));
            ranking = new RankingScreen(root.Q("login"));
            start.clicked += Begin;
            fresh.clicked += Discard;
            ranks.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                ranking.Open();
            };
            options.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                settings.Open();
            };
            submit.clicked += Submit;
            change.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                SetMode(!signingUp);
            };
            guest = root.Q<Button>("guest");
            guest.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                Play(false);
            };
            back = root.Q<Button>("back");
            back.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                ShowMenu(true);
            };
            root.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            // 게임 안에서는 AutoSave가 다시 보내지만, 보내지 못한 채 여기로 나오면 다시 보낼 곳이 없다
            root.schedule.Execute(RunSave.Flush).Every(RetryMs);
            SetMode(false);
            ShowMenu(true);
            var cover = root.Q("cover");
            var backdrop = FindFirstObjectByType<TitleBackdrop>();
            cover.schedule.Execute(() => cover.EnableInClassList("gone", backdrop == null || backdrop.Ready)).Every(100);
        }

        void Begin()
        {
            SoundManager.Play(Sfx.Click);
            if (Ready)
            {
                Play(RunSave.Exists);
                return;
            }
            ShowMenu(false);
            email.Focus();
        }

        // 새 판이 저장되면 이어 할 판이 사라지므로 한 번 더 묻는다
        void Discard()
        {
            SoundManager.Play(Sfx.Click);
            if (discarding)
            {
                Play(false);
                return;
            }
            discarding = true;
            fresh.text = "저장한 판을 버릴까요?";
        }

        void Play(bool resume)
        {
            // Enter를 거듭 눌러도 씬을 한 번만 연다
            if (!start.enabledSelf) return;
            start.SetEnabled(false);
            fresh.SetEnabled(false);
            RunSave.Resuming = resume;
            _ = SceneManager.LoadSceneAsync(GameScene);
        }

        // 버튼들과 로그인 칸 가운데 하나만 보인다
        void ShowMenu(bool on)
        {
            bool saved = Ready && RunSave.Exists;
            start.text = saved ? $"이어하기  {TopBar.Clock(RunSave.Survived)}" : "게임 시작";
            foreach (var b in new[] { start, ranks, options }) b.EnableInClassList("hidden", !on);
            fresh.EnableInClassList("hidden", !on || !saved);
            notice.EnableInClassList("hidden", !on || !Ready || !RunSave.Stale);
            form.EnableInClassList("hidden", on);
            if (on) start.Focus();
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape)
            {
                if (settings.IsOpen || ranking.IsOpen)
                {
                    settings.Close();
                    ranking.Close();
                }
                else if (!busy) ShowMenu(true);
            }
            if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
            // 버튼에 포커스가 있으면 Enter가 그 버튼을 누른다
            if (e.target is Button) return;
            e.StopPropagation();
            if (settings.IsOpen || ranking.IsOpen) return;
            if (form.ClassListContains("hidden")) Begin();
            else Submit();
        }

        void SetMode(bool signUp)
        {
            signingUp = signUp;
            nickname.EnableInClassList("hidden", !signUp);
            // 닉네임 칸까지 있으면 낮은 화면에서 넘친다
            guest.EnableInClassList("hidden", signUp);
            submit.text = signUp ? "가입하고 시작" : "로그인";
            change.text = signUp ? "이미 계정이 있습니다" : "새 계정 만들기";
            Say("", false);
        }

        async void Submit()
        {
            if (busy) return;
            SoundManager.Play(Sfx.Click);
            string mail = email.value.Trim().ToLowerInvariant(), pass = password.value, nick = nickname.value.Trim();
            string error = AccountRules.CheckEmail(mail) ?? AccountRules.CheckPassword(pass) ?? (signingUp ? AccountRules.CheckNickname(nick) : null);
            if (error != null)
            {
                Say(error, true);
                return;
            }

            SetBusy(true);
            Say("서버에 연결하는 중입니다", false);
            try
            {
                error = signingUp ? await Account.SignUp(mail, pass, nick) : await Account.LogIn(mail, pass);
                if (error == null)
                {
                    error = await GameData.Load() ?? await RunSave.Load();
                    // 가입은 이미 끝났으므로 다시 누를 때는 로그인이어야 한다
                    if (error != null && this != null) SetMode(false);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                error = "로그인하지 못했습니다. 다시 해 주세요";
            }
            // 기다리는 사이 Play를 멈추면 화면이 먼저 사라진다
            if (this == null) return;
            if (error != null)
            {
                SetBusy(false);
                Say(error, true);
                return;
            }
            // 이어 갈 수 없는 판은 새 판이 저장되면 지워지므로, 바로 시작하지 않고 알린다
            if (RunSave.Exists || RunSave.Stale)
            {
                ShowMenu(true);
                return;
            }
            Say($"{Account.Nickname} 님, 환영합니다", false);
            Play(false);
        }

        void SetBusy(bool on)
        {
            busy = on;
            email.SetEnabled(!on);
            password.SetEnabled(!on);
            nickname.SetEnabled(!on);
            submit.SetEnabled(!on);
            change.SetEnabled(!on);
            guest.SetEnabled(!on);
            back.SetEnabled(!on);
        }

        void Say(string text, bool bad)
        {
            message.text = text;
            message.visible = text != "";
            message.EnableInClassList("bad", bad);
            if (bad) SoundManager.Play(Sfx.Fail);
        }
    }
}

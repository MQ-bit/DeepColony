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

        TextField email, password, nickname;
        Label message;
        Button start, options, submit, change;
        VisualElement form;
        SettingsScreen settings;
        bool signingUp, busy;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            email = root.Q<TextField>("email");
            password = root.Q<TextField>("password");
            nickname = root.Q<TextField>("nickname");
            message = root.Q<Label>("message");
            submit = root.Q<Button>("submit");
            change = root.Q<Button>("change");
            form = root.Q("form");
            start = root.Q<Button>("start");
            options = root.Q<Button>("options");
            settings = new SettingsScreen(root.Q("login"));
            start.clicked += Begin;
            options.clicked += () =>
            {
                SoundManager.Play(Sfx.Click);
                settings.Open();
            };
            submit.clicked += Submit;
            change.clicked += () => SetMode(!signingUp);
            root.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            SetMode(false);
            start.Focus();
            var cover = root.Q("cover");
            var backdrop = FindFirstObjectByType<TitleBackdrop>();
            cover.schedule.Execute(() => cover.EnableInClassList("gone", backdrop == null || backdrop.Ready)).Every(100);
        }

        void Begin()
        {
            SoundManager.Play(Sfx.Click);
            // 게임에서 시작 화면으로 돌아왔으면 다시 로그인하지 않는다
            if (Account.AccessToken != null && GameData.Tables != null)
            {
                start.SetEnabled(false);
                _ = SceneManager.LoadSceneAsync(GameScene);
                return;
            }
            start.AddToClassList("hidden");
            options.AddToClassList("hidden");
            form.RemoveFromClassList("hidden");
            email.Focus();
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape) settings.Close();
            if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
            // 버튼에 포커스가 있으면 Enter가 그 버튼을 누른다
            if (e.target is Button) return;
            e.StopPropagation();
            if (settings.IsOpen) return;
            if (form.ClassListContains("hidden")) Begin();
            else Submit();
        }

        void SetMode(bool signUp)
        {
            signingUp = signUp;
            nickname.EnableInClassList("hidden", !signUp);
            submit.text = signUp ? "가입하고 시작" : "로그인";
            change.text = signUp ? "이미 계정이 있습니다" : "새 계정 만들기";
            Say("", false);
        }

        async void Submit()
        {
            if (busy) return;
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
                    error = await GameData.Load();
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
            Say($"{Account.Nickname} 님, 환영합니다", false);
            _ = SceneManager.LoadSceneAsync(GameScene);
        }

        void SetBusy(bool on)
        {
            busy = on;
            email.SetEnabled(!on);
            password.SetEnabled(!on);
            nickname.SetEnabled(!on);
            submit.SetEnabled(!on);
            change.SetEnabled(!on);
        }

        void Say(string text, bool bad)
        {
            message.text = text;
            message.visible = text != "";
            message.EnableInClassList("bad", bad);
        }
    }
}

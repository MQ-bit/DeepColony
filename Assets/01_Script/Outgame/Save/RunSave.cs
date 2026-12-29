using System;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>이어 할 판. 서버에 한 사람당 하나만 있고, 로그인하지 않았으면 저장하지 않는다.</summary>
    public static class RunSave
    {
        // GameState 필드의 뜻이나 종류(enum)의 순서를 바꾸면 올린다. 번호가 다른 저장은 버린다
        const int Version = 1;

        // 서버에 닿지 못해도 창을 닫기 전에는 이어 할 수 있게, 마지막으로 저장한 판을 들고 있는다
        static string latest;
        // 아직 보내지 못한 요청. 새 저장이 앞의 것을 대신한다
        static string outbox;
        // 진 판을 보내지 못한 채 새 판을 저장해도 기록은 남게, 이번 접속의 최고 시간을 함께 보낸다
        static float best;
        static bool sending;

        /// <summary>서버의 저장을 받아 봤는지. 받지 못한 채 새 판을 열면 새 판이 서버의 판을 덮어쓴다.</summary>
        public static bool Loaded { get; private set; }
        public static bool Exists => latest != null;
        // 저장을 받지 못한 계정으로도 게스트 판은 열 수 있다
        static bool Synced => Account.LoggedIn && Loaded;
        /// <summary>서버에 판이 있는데 이 빌드로는 이어 갈 수 없는지. 새 판을 저장하면 그 판은 지워진다.</summary>
        public static bool Stale { get; private set; }
        /// <summary>이어 할 판의 생존 시간.</summary>
        public static float Survived { get; private set; }
        /// <summary>마지막 요청이 서버에 닿지 못했거나 거절됐는지.</summary>
        public static bool Failed { get; private set; }
        /// <summary>다음에 여는 게임이 저장한 판을 이어 갈지. 시작 화면이 정한다.</summary>
        public static bool Resuming { get; set; }

        /// <summary>실패하면 이유를, 성공하면 null을 돌려준다. 저장이 없거나 낡았어도 성공이다.</summary>
        public static async Awaitable<string> Load()
        {
            var (status, body) = await Account.Post("/rest/v1/rpc/load_run", "{}");
            if (status != 200)
            {
                Debug.LogError($"저장 요청 실패 {status}: {body}");
                return "저장한 판을 받지 못했습니다. 잠시 뒤 다시 해 주세요";
            }
            var state = Read(body);
            latest = state == null ? null : body;
            Stale = Unusable(body);
            Survived = state?.survived ?? 0f;
            Loaded = true;
            return null;
        }

        /// <summary>저장한 판을 새로 만들어 돌려준다. 없으면 null.</summary>
        public static GameState Open() => latest == null ? null : Read(latest);

        /// <summary>이어 갈 수 없는 판이면 null을 돌려준다.</summary>
        public static GameState Read(string json)
        {
            try
            {
                var run = JsonUtility.FromJson<Run>(json);
                return run != null && run.version == Version && run.state.Fits(new GameConfig()) ? run.state : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>판이 들어 있는데 이어 갈 수 없는지. 저장이 없으면 서버는 빈 객체를 준다.</summary>
        public static bool Unusable(string json) => json.Trim() != "{}" && Read(json) == null;

        public static string Write(GameState state, float record) => JsonUtility.ToJson(new Run { version = Version, survived = record, state = state });

        /// <summary>지금 저장할 수 있는지. 저장에는 적이 들어가지 않으므로 적이 남아 있으면 저장하지 않는다.</summary>
        public static bool CanSave(GameState state) => Synced && state.Quiet && !state.Over;

        public static void Save(GameState state)
        {
            if (!CanSave(state)) return;
            best = Mathf.Max(best, state.survived);
            Survived = state.survived;
            Stale = false;
            latest = outbox = Write(state, best);
            Flush();
        }

        /// <summary>진 판은 이어 할 수 없으므로 저장을 지우고 기록만 남긴다.</summary>
        public static void Finish(GameState state)
        {
            if (!Synced) return;
            best = Mathf.Max(best, state.survived);
            latest = null;
            Stale = false;
            outbox = JsonUtility.ToJson(new Result { survived = best });
            Flush();
        }

        /// <summary>보내지 못한 요청을 보낸다. 앞서 보낸 저장이 뒤늦게 도착해 덮어쓰지 않게 하나씩만 보낸다.</summary>
        public static async void Flush()
        {
            if (sending) return;
            sending = true;
            try
            {
                while (outbox != null)
                {
                    string form = outbox;
                    outbox = null;
                    var (status, body) = await Account.Post("/rest/v1/rpc/save_run", form);
                    Failed = status != 200 && status != 204;
                    if (!Failed) continue;
                    Debug.LogWarning($"저장 실패 {status}: {body}");
                    outbox ??= form;
                    break;
                }
            }
            finally
            {
                sending = false;
            }
        }

        // 필드 이름이 곧 JSON 키이고 save_run의 인자 이름이다
        [Serializable] class Run { public int version; public float survived; public GameState state; }
        [Serializable] class Result { public float survived; }
    }
}

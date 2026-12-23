using System;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>로그인한 계정. 명령은 실패하면 이유를, 성공하면 null을 돌려준다.</summary>
    public static class Account
    {
        const string ServerFailed = "서버가 요청을 처리하지 못했습니다. 잠시 뒤 다시 해 주세요";

        public static string Nickname { get; private set; }
        /// <summary>로그인하지 않았으면 null이다.</summary>
        public static string AccessToken { get; private set; }
        static string refreshToken;

        public static async Awaitable<string> SignUp(string email, string password, string nickname)
        {
            // 닉네임이 겹쳐 가입이 취소되면 Auth는 까닭 없이 500만 돌려주므로 먼저 묻는다
            var (status, body) = await SupabaseApi.Post("/rest/v1/rpc/nickname_taken", JsonUtility.ToJson(new NicknameQuery { name = nickname }));
            if (status != 200) return ReadError(status, body);
            if (body.Trim() == "true") return "이미 쓰고 있는 닉네임입니다";

            var form = new SignUpForm { email = email, password = password, data = new Profile { nickname = nickname } };
            return Enter(await SupabaseApi.Post("/auth/v1/signup", JsonUtility.ToJson(form)));
        }

        public static async Awaitable<string> LogIn(string email, string password)
        {
            var form = new LogInForm { email = email, password = password };
            return Enter(await SupabaseApi.Post("/auth/v1/token?grant_type=password", JsonUtility.ToJson(form)));
        }

        /// <summary>로그인한 사람으로 요청한다. 토큰은 1시간이면 만료되므로, 거절되면 한 번 갱신해 다시 보낸다.</summary>
        public static async Awaitable<(long status, string body)> Post(string path, string json)
        {
            var response = await SupabaseApi.Post(path, json, AccessToken);
            if (response.status != 401 || refreshToken == null) return response;
            string form = JsonUtility.ToJson(new RefreshForm { refresh_token = refreshToken });
            if (Enter(await SupabaseApi.Post("/auth/v1/token?grant_type=refresh_token", form)) != null) return response;
            return await SupabaseApi.Post(path, json, AccessToken);
        }

        static string Enter((long status, string body) response)
        {
            if (response.status != 200) return ReadError(response.status, response.body);
            var reply = Parse(response.body);
            // 확인 메일이 켜져 있으면 가입은 되지만 토큰이 오지 않는다
            if (string.IsNullOrEmpty(reply.access_token)) return "보내 드린 메일의 링크를 누른 뒤 로그인해 주세요";
            AccessToken = reply.access_token;
            refreshToken = reply.refresh_token;
            Nickname = reply.user.user_metadata.nickname;
            return null;
        }

        public static string ReadError(long status, string body)
        {
            if (status == 0) return "서버에 연결하지 못했습니다. 인터넷 연결을 확인해 주세요";
            if (status == 429) return "요청이 너무 많습니다. 잠시 뒤 다시 해 주세요";
            switch (Parse(body).error_code)
            {
                case "user_already_exists":
                case "email_exists": return "이미 가입한 이메일입니다";
                case "invalid_credentials": return "이메일이나 비밀번호가 맞지 않습니다";
                case "email_not_confirmed": return "보내 드린 메일의 링크를 누른 뒤 로그인해 주세요";
                case "email_address_invalid": return "쓸 수 없는 이메일 주소입니다";
                case "weak_password": return "비밀번호가 너무 약합니다";
                default: return ServerFailed;
            }
        }

        static Reply Parse(string body)
        {
            // 게이트웨이 오류는 JSON이 아니라 HTML로 온다
            try { return JsonUtility.FromJson<Reply>(body) ?? new Reply(); }
            catch (ArgumentException) { return new Reply(); }
        }

        // 필드 이름이 곧 JSON 키다
        [Serializable] class NicknameQuery { public string name; }
        [Serializable] class LogInForm { public string email, password; }
        [Serializable] class RefreshForm { public string refresh_token; }
        [Serializable] class SignUpForm { public string email, password; public Profile data; }
        [Serializable] class Profile { public string nickname; }
        [Serializable] class User { public Profile user_metadata; }
        [Serializable] class Reply { public string access_token, refresh_token, error_code; public User user; }
    }
}

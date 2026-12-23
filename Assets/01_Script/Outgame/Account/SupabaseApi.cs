using UnityEngine;
using UnityEngine.Networking;

namespace DeepColony.Game
{
    // Supabase에 보내는 요청은 모두 이곳을 거친다. 공식 C# SDK는 웹 빌드에서 HttpClient를 쓸 수 없어 쓰지 않는다
    public static class SupabaseApi
    {
        const string Url = "https://nkuzvrylugdsxiffmghh.supabase.co";
        // 게임에 넣어도 되는 공개 키다. 남의 행은 테이블의 RLS가 막는다
        const string PublishableKey = "sb_publishable_RhZjos-TsoaKRbiS0CYr2Q_WubC5bnW";
        const int TimeoutSeconds = 15;

        /// <summary>서버에 닿지 못하면 status가 0이다.</summary>
        public static async Awaitable<(long status, string body)> Post(string path, string json, string token = null)
        {
            using var request = UnityWebRequest.Post(Url + path, json, "application/json");
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("apikey", PublishableKey);
            if (token != null) request.SetRequestHeader("Authorization", "Bearer " + token);
            await request.SendWebRequest();
            // 시간이 넘으면 앞서 받은 상태 코드가 남아 있을 수 있다
            bool reached = request.result == UnityWebRequest.Result.Success || request.result == UnityWebRequest.Result.ProtocolError;
            return (reached ? request.responseCode : 0, request.downloadHandler.text);
        }
    }
}

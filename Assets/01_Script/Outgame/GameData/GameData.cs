using System;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>로그인할 때 서버에서 받은 기획 표. 새로 받으려면 다시 로그인해야 한다.</summary>
    public static class GameData
    {
        const string Failed = "게임 수치를 받지 못했습니다. 잠시 뒤 다시 해 주세요";

        /// <summary>SampleScene을 바로 실행하면 null이고, 이때는 07_Data 에셋 값을 쓴다.</summary>
        public static GameTables Tables { get; private set; }

        /// <summary>실패하면 이유를, 성공하면 null을 돌려준다.</summary>
        public static async Awaitable<string> Load()
        {
            var (status, body) = await SupabaseApi.Post("/rest/v1/rpc/game_tables", "{}", Account.AccessToken);
            if (status != 200)
            {
                Debug.LogError($"기획 표 요청 실패 {status}: {body}");
                return Failed;
            }
            string error;
            GameTables tables = null;
            try
            {
                tables = JsonUtility.FromJson<GameTables>(body);
                error = tables == null ? "응답이 비어 있습니다" : tables.Apply(new GameConfig());
            }
            catch (ArgumentException e)
            {
                error = e.Message;
            }
            if (error != null)
            {
                Debug.LogError($"기획 표가 틀렸습니다: {error}");
                return Failed;
            }
            Tables = tables;
            return null;
        }
    }
}

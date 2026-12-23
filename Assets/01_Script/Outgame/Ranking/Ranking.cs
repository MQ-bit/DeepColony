using System;
using UnityEngine;

namespace DeepColony.Game
{
    /// <summary>오래 버틴 순서로 열 명. 한 사람은 가장 좋은 기록 하나만 올라간다.</summary>
    public static class Ranking
    {
        /// <summary>받지 못하면 null을 돌려준다.</summary>
        public static async Awaitable<Row[]> Load()
        {
            var (status, body) = await Account.Post("/rest/v1/rpc/top_records", "{}");
            if (status == 200) return JsonUtility.FromJson<Reply>(body).rows;
            Debug.LogWarning($"랭킹 요청 실패 {status}: {body}");
            return null;
        }

        // 필드 이름이 곧 JSON 키다
        [Serializable] public class Row { public string nickname; public float survived; }
        [Serializable] class Reply { public Row[] rows; }
    }
}

using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 작업 로봇은 인원 수만큼 보이며 GameSession이 정한 일(건설·채굴기·돌 캐기)을 맡아 움직인다.
    // 실제 건설·채굴 시간은 GameSession이 관리하고, 여기서는 걸어가서 드릴을 돌리는 모습만 맞춘다.
    public sealed class WorkerBot
    {
        public Transform t, auger;
        public Animator animator;
        /// <summary>길을 따라 걷는 위치와, 다른 유닛을 비키느라 거기서 벗어난 거리.</summary>
        public Vector3 pos, drift;
        public readonly Queue<Vector2Int> route = new Queue<Vector2Int>();
        public Vector2Int cell, site, end;
        public (int w, int h) siteSize = (1, 1);
        public object job;
        public float nextCheck;
        public bool walking, servicing, planned, off, carrying;
        /// <summary>지금 돌을 파거나 내려놓은 시간.</summary>
        public float dig;
        public GameObject cargo;
        /// <summary>메카가 되려고 들어가는 메카 공장. inside면 벽을 지나 안으로, leaving이면 취소돼 밖으로 걷는 중이다.</summary>
        public Building bay;
        public bool inside, leaving;
        public float wait, pace = 1f;
    }
}

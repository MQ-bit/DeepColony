using System;

namespace DeepColony.Core
{
    // 처음 하는 사람에게 순서대로 하나씩 보여 주는 목표
    public partial class GameSession
    {
        static readonly (string text, Func<GameSession, bool> done)[] Goals =
        {
            ("빈 땅을 눌러 채굴기를 지으세요", s => s.State.miners.Count > 0),
            ("침공이 오기 전에 본부 가까이에 기관포를 지으세요", s => s.Has(BuildingType.Gun)),
            ("태양광 패널을 지어 전력을 늘리세요", s => s.Has(BuildingType.Solar)),
            ("본부를 눌러 작업 로봇을 만드세요", s => s.State.crewQueue.Count > 0 || s.CrewTotal > s.Config.startCrew),
            ("몰려오는 몬스터를 막아 내세요", s => s.State.defenses > 0),
            ("메카 공장을 지으세요", s => s.Has(BuildingType.RepairBay)),
            ("메카 공장을 눌러 메카를 만드세요", s => s.State.mechs.Count > 0 || s.State.buildings.Exists(b => b.queue.Count > 0)),
            ("본부를 눌러 연구를 하나 해 보세요", s => Array.Exists(s.State.research, level => level > 0)),
        };

        public static int GoalCount => Goals.Length;

        /// <summary>지금 보여 줄 목표. 다 끝냈거나 본부를 잃었으면 null.</summary>
        public string GoalText => !State.hqLost && State.goal < Goals.Length ? Goals[State.goal].text : null;

        bool Has(BuildingType t) => State.buildings.Exists(b => b.type == t);

        void StepGoals()
        {
            if (State.goal >= Goals.Length) return;
            while (State.goal < Goals.Length && Goals[State.goal].done(this)) State.goal++;
            if (State.goal == Goals.Length) Notices.Add("이제 오래 버티세요. 생존 시간이 기록입니다");
        }
    }
}

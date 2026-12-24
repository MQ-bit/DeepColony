using System;
using System.Collections.Generic;

namespace DeepColony.Core
{
    // 처음 하는 사람에게 순서대로 하나씩 보여 주는 목표
    public class Goals
    {
        readonly GameConfig config;
        readonly GameState state;
        readonly List<Notice> notices;
        readonly Crew crew;

        internal Goals(GameConfig config, GameState state, List<Notice> notices, Crew crew)
        {
            this.config = config;
            this.state = state;
            this.notices = notices;
            this.crew = crew;
        }

        static readonly (string text, Func<Goals, bool> done)[] Steps =
        {
            ("빈 땅을 눌러 채굴기를 지으세요", g => g.state.miners.Count > 0),
            ("침공이 오기 전에 본부 가까이에 기관포를 지으세요", g => g.Has(BuildingType.Gun)),
            ("태양광 패널을 지어 전력을 늘리세요", g => g.Has(BuildingType.Solar)),
            ("본부를 눌러 엔지니어를 만드세요", g => g.state.crewQueue.Count > 0 || g.crew.CrewTotal > g.config.startCrew),
            ("몰려오는 몬스터를 막아 내세요", g => g.state.defenses > 0),
            ("오른쪽 위에서 업그레이드를 하나 사 보세요", g => Array.Exists(g.state.mechLevel, level => level > 0) || Array.Exists(g.state.research, level => level > 0)),
            ("메카 공장을 지으세요", g => g.Has(BuildingType.RepairBay)),
            ("메카 공장을 눌러 메카를 만드세요", g => g.state.mechs.Count > 0 || g.state.buildings.Exists(b => b.queue.Count > 0)),
            ("결정 정제소를 지어 광물을 결정으로 바꾸세요", g => g.Has(BuildingType.Depot)),
        };

        public static int GoalCount => Steps.Length;

        /// <summary>지금 보여 줄 목표. 다 끝냈거나 본부를 잃었으면 null.</summary>
        public string GoalText => !state.hqLost && state.goal < Steps.Length ? Steps[state.goal].text : null;

        bool Has(BuildingType t) => state.buildings.Exists(b => b.type == t);

        internal void StepGoals()
        {
            if (state.goal >= Steps.Length) return;
            while (state.goal < Steps.Length && Steps[state.goal].done(this)) state.goal++;
            if (state.goal == Steps.Length) notices.Add(new Notice(NoticeKind.Info, "이제 오래 버티세요", "생존 시간이 기록입니다"));
        }
    }
}

namespace DeepColony.Core
{
    public enum NoticeKind { Info, Alarm, Loss, Muster, Defended, Claim, Day, Night, Crew, Mech, Crystal, AllOut, Salvage, Boost, Blocked }

    // 화면에 잠깐 띄울 알림. title은 무슨 일인지, facts는 곁들일 수치나 짧은 사실이다
    public readonly struct Notice
    {
        public readonly NoticeKind kind;
        public readonly string title;
        public readonly string[] facts;
        /// <summary>일이 벌어진 월드 좌표. 자리가 없는 소식이면 null.</summary>
        public readonly (float x, float z)? at;

        public Notice(NoticeKind kind, string title, params string[] facts)
        {
            this.kind = kind;
            this.title = title;
            this.facts = facts;
            at = null;
        }

        Notice(Notice from, (float x, float z) at)
        {
            this = from;
            this.at = at;
        }

        public Notice At((float x, float z) place) => new Notice(this, place);

        public override string ToString() => facts.Length == 0 ? title : $"{title} — {string.Join(" · ", facts)}";
    }
}

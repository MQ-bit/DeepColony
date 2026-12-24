namespace DeepColony.Core
{
    public enum NoticeKind { Info, Alarm, Loss, Muster, Defended, Claim, Day, Night, Crew, Mech, Crystal, AllOut, Salvage, Boost, Blocked }

    // 화면에 잠깐 띄울 알림. title은 무슨 일인지, facts는 곁들일 수치나 짧은 사실이다
    public readonly struct Notice
    {
        public readonly NoticeKind kind;
        public readonly string title;
        public readonly string[] facts;

        public Notice(NoticeKind kind, string title, params string[] facts)
        {
            this.kind = kind;
            this.title = title;
            this.facts = facts;
        }

        public override string ToString() => facts.Length == 0 ? title : $"{title} — {string.Join(" · ", facts)}";
    }
}

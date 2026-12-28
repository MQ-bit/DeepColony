using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 언제 저장할지 정한다. 적이 없는 동안 30초마다, 그리고 경보가 울리거나 막아 내거나 진 순간
    public class AutoSave
    {
        const float Interval = 30f, Retry = 10f;

        readonly GameSession session;
        Phase phase;
        float next = Time.unscaledTime + Interval;
        bool failed;

        public AutoSave(GameSession session)
        {
            this.session = session;
            phase = session.State.phase;
        }

        /// <summary>틱을 돌린 뒤에 부른다.</summary>
        public void Step()
        {
            var s = session.State;
            bool turned = s.phase != phase, due = Time.unscaledTime >= next;
            phase = s.phase;
            if (failed != RunSave.Failed)
            {
                failed = RunSave.Failed;
                if (failed) session.Notices.Add(new Notice(NoticeKind.Blocked, "저장하지 못했습니다", "연결되면 다시 저장합니다"));
                next = Mathf.Min(next, Time.unscaledTime + Retry);
            }
            if (s.Over)
            {
                if (turned) RunSave.Finish(s);
                else if (due) RunSave.Flush();
                else return;
            }
            else if (RunSave.CanSave(s) && (turned || due)) RunSave.Save(s);
            else return;
            next = Time.unscaledTime + (failed ? Retry : Interval);
        }
    }
}

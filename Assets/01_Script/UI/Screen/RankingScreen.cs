using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 시작 화면과 끝 화면이 함께 쓰는 랭킹 창
    public class RankingScreen : OverlayWindow
    {
        readonly VisualElement rows;
        readonly Label message;

        public RankingScreen(VisualElement root) : base(root, "랭킹")
        {
            rows = Add(window, new VisualElement(), "screen ranks");
            message = Add(rows, new Label(), "rank-message");
            AddClose();
        }

        public override async void Open()
        {
            base.Open();
            Fill("불러오는 중입니다");
            var top = await Ranking.Load();
            Fill(top == null ? "랭킹을 불러오지 못했습니다" : top.Length == 0 ? "아직 기록이 없습니다" : "");
            for (int i = 0; i < (top?.Length ?? 0); i++)
            {
                var row = Add(rows, new VisualElement(), top[i].nickname == Account.Nickname ? "rank-row mine" : "rank-row");
                Add(row, new Label($"{i + 1}"), "rank-place");
                Add(row, new Label(top[i].nickname) { enableRichText = false }, "rank-name");
                Add(row, new Label(TopBar.Clock(top[i].survived)), "rank-time");
            }
        }

        void Fill(string text)
        {
            rows.Clear();
            message.text = text;
            if (text != "") rows.Add(message);
        }
    }
}

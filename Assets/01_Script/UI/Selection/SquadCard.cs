using System.Collections.Generic;
using System.Linq;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 고른 메카들의 상태와 해체 버튼. 이동과 공격은 오른쪽 클릭이라 버튼이 없다
    public class SquadCard : HudPanel
    {
        const int MaxShown = 12;

        public SquadCard(GameHud hud) : base(hud) { }

        HashSet<Mech> Picked => Game.View.Mechs.Picked;

        public void Build(VisualElement card) => Rebuild(card, () =>
        {
            var squad = Box(card, "screen squad");
            int count = Picked.Count;
            // 줄바꿈하는 상자는 내용에 맞춰 넓어지지 않아서 너비를 직접 준다
            squad.style.width = 16f + 52f * Mathf.Min(count, MaxShown / 2);
            foreach (var m in Picked.Take(MaxShown))
            {
                var chip = Box(squad, "mech");
                Thumb(chip, m.type.ToString());
                Gauge(chip, "gauge-thin", () => m.hp / m.maxHp);
                var off = Icon(chip, "power");
                Bind(() => Show(off, !m.Active));
                Tip(chip, () => Names.Of(m.type) + (m.Active ? "" : "\n<color=#ffa838>전력이 모자라 멈췄습니다</color>"), () => new[] { Fact("체력", $"{Mathf.CeilToInt(m.hp)}/{m.maxHp:0}") });
            }
            if (count > MaxShown) Text(squad, "mech-more", () => $"외 {count - MaxShown}기");
            var dismantle = Act(card, "remove", () => Leaving ? "<color=#ffc82e>해체하러 가는 중</color>" : $"해체 <color=#a3adc8>{Refund()} 환급</color>", Dismantle, () => !Leaving);
            Tip(dismantle, () => Leaving ? "다른 곳으로 이동시키면 취소됩니다" : "가까운 메카 공장으로 가서 엔지니어로 되돌립니다");
        });

        bool Leaving => Picked.All(m => m.dismantling);

        void Dismantle()
        {
            foreach (var m in Picked)
            {
                var err = S.Squad.OrderDismantle(m);
                Do(err);
                if (err != null) return;
            }
        }

        string Refund()
        {
            int crystal = Picked.Sum(S.Factory.CrystalRefundOf);
            return $"엔지니어 {Picked.Sum(m => C.mechs[(int)m.type].crew)}, 광물 {Picked.Sum(S.Factory.OreRefundOf):0}" + (crystal > 0 ? $", 결정 {crystal}" : "");
        }
    }
}

using UnityEngine;

namespace DeepColony.Game
{
    // 몬스터 동작 확인용 씬. 대기 → 걷기 → 공격 → 피격 → 사망을 되풀이한다.
    public sealed class MonsterDemo : MonoBehaviour
    {
        const float Beat = 2.2f;
        public MonsterRig[] monsters;
        int beat = -1;

        void Update()
        {
            int now = (int)(Time.time / Beat) % 5;
            foreach (var m in monsters)
            {
                m.walking = now == 1;
                if (m.walking) m.odometer += (m.kind == Core.MonsterType.Stomper ? 1.2f : 2f) * Time.deltaTime;
                if (now == 3 && Random.value < Time.deltaTime * 5f) m.Flinch();
                if (now != beat) m.Play(now == 2 ? MonsterRig.Motion.Attack : now == 4 ? MonsterRig.Motion.Death : MonsterRig.Motion.Idle);
            }
            beat = now;
        }
    }
}

using UnityEngine;

namespace DeepColony.Game
{
    // 시설이 늘어도 매 프레임 자식을 뒤지거나 색을 다시 칠하지 않게, 찾은 부품과 마지막 모습을 시설에 붙여 둔다
    public sealed class StructureLook : MonoBehaviour
    {
        public int level;
        public Color shown;
        public bool repainted;
        public Renderer skin;
        public Bounds body;
        public Transform drill, arms, stack, gauge;
        public LineRenderer arc;
        public (int lamps, Color lit) charge;
    }
}

using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    public enum FxKind { Tracer, Shell, Missile, Flash, Spark, Ore, Puddle }

    /// <summary>날아가거나 번쩍이는 효과 하나. FxPool이 다시 쓴다.</summary>
    public sealed class Fx
    {
        public FxKind kind;
        public Transform t;
        public Renderer r;
        public Color color;
        public Vector3 from, to, velocity;
        public float age, life, size;
        public Enemy target;
        public Mech mech;
        /// <summary>본부를 노린 탄.</summary>
        public bool hq;
    }
}

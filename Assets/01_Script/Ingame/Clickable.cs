using UnityEngine;

namespace DeepColony.Game
{
    public enum ClickKind { Ground, Tile, Hq }

    public class Clickable : MonoBehaviour
    {
        public ClickKind kind;
        public int a, b, c;
    }
}

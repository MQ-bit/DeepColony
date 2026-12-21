using UnityEngine;

namespace DeepColony.Game
{
    public enum ClickKind { Ground, Hq }

    public class Clickable : MonoBehaviour
    {
        public ClickKind kind;
    }
}

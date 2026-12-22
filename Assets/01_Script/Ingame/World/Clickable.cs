using UnityEngine;

namespace DeepColony.Game
{
    public enum ClickKind { Ground, Hq, Mech }

    public class Clickable : MonoBehaviour
    {
        public ClickKind kind;
        public int id;
    }
}

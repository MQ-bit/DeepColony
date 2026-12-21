using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // Play 전에도 지상과 카메라 시점을 에디터에서 보이게 한다. 미리보기 오브젝트는 씬에 저장되지 않는다.
    [ExecuteAlways]
    [RequireComponent(typeof(GameBootstrap))]
    public class EditModePreview : MonoBehaviour
    {
        WorldView preview;

        void OnEnable()
        {
            if (!Application.isPlaying) Rebuild();
        }

        void OnDisable() => Clear();

#if UNITY_EDITOR
        void OnValidate() => RequestRebuild();

        // OnValidate 안에서는 오브젝트를 만들 수 없어 다음 에디터 틱으로 미룬다
        public void RequestRebuild()
        {
            if (Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled && !Application.isPlaying) Rebuild();
            };
        }
#endif

        void Rebuild()
        {
            Clear();
            var game = GetComponent<GameBootstrap>();
            preview = new WorldView(new GameSession(new GameConfig { mapSeed = 7 }), transform, game.Art);
            preview.Sync(-1, default, null);
            preview.MarkPreview();
            var cam = Camera.main;
            if (cam != null) game.PlaceCamera(cam, -1);
        }

        void Clear()
        {
            preview?.Destroy();
            preview = null;
            // 도메인 리로드로 참조를 잃은 이전 미리보기도 치운다
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if ((child.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(child);
            }
        }
    }
}

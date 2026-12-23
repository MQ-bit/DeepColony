using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepColony.Game
{
    // 기지를 내려다보는 카메라. 옮기거나 확대하면 목표만 바꾸고 화면은 부드럽게 따라간다
    [System.Serializable]
    public class CameraRig
    {
        [SerializeField] float pitch = 58f;
        [SerializeField] float fov = 38f;
        [SerializeField] float surfaceDistance = 43f;
        [SerializeField] float minDistance = 12f;
        [SerializeField] float maxDistance = 108f;
        [Tooltip("휠 한 칸에 바뀌는 거리 비율")]
        [SerializeField] float zoomStep = 0.12f;
        [SerializeField] float panSpeed = 34f;
        [SerializeField] float edgeScrollPixels = 10f;
        // 에디터에서는 마우스가 Game 뷰 가장자리에 머물면 카메라가 계속 밀려 기본으로 끈다
        [SerializeField] bool edgeScrollInEditor;

        Camera cam;
        ViewStage stage;
        float distance, distanceTarget;
        Vector3 pan, panTarget;

        public void Open(Camera target)
        {
            cam = target;
            distance = distanceTarget = surfaceDistance;
        }

        /// <summary>새 판의 본부를 바로 비춘다.</summary>
        public void Enter(ViewStage world)
        {
            stage = world;
            pan = panTarget = stage.Hq;
        }

        public void FocusAt(Vector3 point) => panTarget = Clamp(point);

        // 휠 한 칸 값이 플랫폼마다 달라(Windows 120, WebGL 등) 방향만 쓴다
        public void Zoom(float wheel)
        {
            if (wheel != 0f)
                distanceTarget = Mathf.Clamp(distanceTarget * (1f - Mathf.Sign(wheel) * zoomStep), minDistance, maxDistance);
        }

        public void Pan(Keyboard kb, Mouse mouse)
        {
            var dir = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
                if (kb.spaceKey.wasPressedThisFrame) { panTarget = stage.Hq; distanceTarget = surfaceDistance; }
            }
            if (mouse != null && GameOptions.EdgeScroll && Application.isFocused && (!Application.isEditor || edgeScrollInEditor))
            {
                var p = mouse.position.ReadValue();
                bool inside = p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
                if (inside)
                {
                    if (p.x < edgeScrollPixels) dir.x -= 1f;
                    if (p.x > Screen.width - edgeScrollPixels) dir.x += 1f;
                    if (p.y < edgeScrollPixels) dir.y -= 1f;
                    if (p.y > Screen.height - edgeScrollPixels) dir.y += 1f;
                }
            }
            if (dir != Vector2.zero)
                panTarget = Clamp(panTarget + new Vector3(dir.x, 0f, dir.y).normalized * panSpeed * Time.unscaledDeltaTime);
        }

        Vector3 Clamp(Vector3 p)
        {
            // 맵 끝 절벽이 화면 가장자리에 걸리도록 가장자리보다 두 칸 안쪽까지만 움직인다
            float lim = stage.Session.Map.HalfWorld - stage.Session.Config.cellSize * 2f;
            return new Vector3(Mathf.Clamp(p.x, -lim, lim), 0f, Mathf.Clamp(p.z, -lim, lim));
        }

        public void Update()
        {
            float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            pan = Vector3.Lerp(pan, panTarget, k);
            distance = Mathf.Lerp(distance, distanceTarget, k);
            Place(cam, pan, distance);
        }

        /// <summary>편집 모드 미리보기용. 맵 가운데를 비춘다.</summary>
        public void Place(Camera target) => Place(target, Vector3.zero, surfaceDistance);

        void Place(Camera target, Vector3 focus, float dist)
        {
            // 세로로 좁은 화면에서도 같은 가로 폭이 보이게 한다
            dist *= Mathf.Max(1f, (16f / 9f) / target.aspect);
            target.orthographic = false;
            target.fieldOfView = fov;
            target.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            target.transform.position = focus - target.transform.forward * dist;
            Sky.ApplyHaze(target, dist);
        }
    }
}

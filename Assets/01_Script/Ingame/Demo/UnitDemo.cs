using UnityEngine;
using UnityEngine.InputSystem;
using Motion = DeepColony.Game.MechRig.Motion;

namespace DeepColony.Game
{
    public sealed class UnitDemo : MonoBehaviour
    {
        public Camera showcaseCamera;
        public Transform[] units;
        Vector3 home;
        Quaternion angle;
        float size;
        int focus = -1;
        float elapsed, nextAction;
        Motion current, next = Motion.Move;
        bool automatic = true;
        Vector3[] origins;
        Quaternion[] rotations;
        MechRig[] rigs;
        MonsterRig[] monsters;
        Animator worker;
        Transform drill;
        Quaternion drillRest;
        static readonly int Walk = Animator.StringToHash("Base Layer.Walking");
        static readonly int Idle = Animator.StringToHash("Base Layer.Idle");

        void Start()
        {
            home = showcaseCamera.transform.position;
            angle = showcaseCamera.transform.rotation;
            size = showcaseCamera.orthographicSize;
            origins = new Vector3[units.Length];
            rotations = new Quaternion[units.Length];
            rigs = new MechRig[units.Length];
            monsters = new MonsterRig[units.Length];
            for (int i = 0; i < units.Length; i++)
            {
                origins[i] = units[i].position;
                rotations[i] = units[i].rotation;
                rigs[i] = units[i].GetComponent<MechRig>();
                monsters[i] = units[i].GetComponent<MonsterRig>();
            }
            worker = units[0].GetComponent<Animator>();
            foreach (var child in worker.GetComponentsInChildren<Transform>())
                if (child.name == "Auger") { drill = child; drillRest = child.localRotation; break; }
            nextAction = Time.time + 0.8f;
        }

        bool Selected(int i) => focus < 0 || focus == i;

        static void Act(MonsterRig monster, Motion motion)
        {
            monster.walking = motion == Motion.Move;
            monster.Play(motion == Motion.Attack ? MonsterRig.Motion.Attack
                : motion == Motion.Death ? MonsterRig.Motion.Death : MonsterRig.Motion.Idle);
            if (motion == Motion.Hit) monster.Flinch();
        }

        public void Show(Motion motion)
        {
            current = motion;
            elapsed = 0;
            for (int i = 0; i < units.Length; i++)
            {
                units[i].SetPositionAndRotation(origins[i], rotations[i]);
                if (rigs[i]) rigs[i].Play(Selected(i) ? motion : Motion.Idle);
                if (monsters[i]) Act(monsters[i], Selected(i) ? motion : Motion.Idle);
            }
            if (drill) drill.localRotation = drillRest;
            bool walk = Selected(0) && motion == Motion.Move;
            worker.speed = walk ? 0 : 1;
            if (!walk) worker.CrossFadeInFixedTime(Idle, 0.12f);
            nextAction = Time.time + MechRig.Duration(motion) + 0.55f;
            next = motion == Motion.Death ? Motion.Move : motion + 1;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            var kb = Keyboard.current;
            if (kb != null)
            {
                int previous = focus;
                if (kb.escapeKey.wasPressedThisFrame || kb.digit0Key.wasPressedThisFrame) focus = -1;
                for (int i = 0; i < units.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) focus = i;
                if (previous != focus) Show(current);
                if (kb.aKey.wasPressedThisFrame) automatic = !automatic;
                if (kb.mKey.wasPressedThisFrame) Show(Motion.Move);
                if (kb.spaceKey.wasPressedThisFrame) Show(Motion.Attack);
                if (kb.hKey.wasPressedThisFrame) Show(Motion.Hit);
                if (kb.dKey.wasPressedThisFrame) Show(Motion.Death);
                if (kb.rKey.wasPressedThisFrame) Show(Motion.Idle);
            }
            if (current != Motion.Idle && elapsed >= MechRig.Duration(current))
            {
                float resume = nextAction;
                Motion queued = next;
                Show(Motion.Idle);
                nextAction = resume;
                next = queued;
            }
            if (automatic && Time.time >= nextAction) Show(next);
            if (current == Motion.Move)
            {
                float travel = MechRig.Travel(elapsed);
                for (int i = 0; i < units.Length; i++)
                {
                    if (!Selected(i)) continue;
                    units[i].position = origins[i] + rotations[i] * Vector3.forward * travel;
                    if (monsters[i]) monsters[i].odometer = travel;
                }
                if (Selected(0)) worker.Play(Walk, 0, travel / 0.85f);
            }
            float t = 1 - Mathf.Exp(-7f * Time.deltaTime);
            var target = focus < 0 ? home : origins[focus] + Vector3.up * 0.99f - angle * Vector3.forward * 20;
            showcaseCamera.transform.position = Vector3.Lerp(showcaseCamera.transform.position, target, t);
            float wide = Mathf.Max(1, 1.77778f / showcaseCamera.aspect);
            showcaseCamera.orthographicSize = Mathf.Lerp(showcaseCamera.orthographicSize,
                (focus < 0 ? size : 2.75f) * wide, t);
        }

        void LateUpdate()
        {
            if (!Selected(0)) return;
            float t = elapsed;
            float pitch = 0, roll = 0, height = 0;
            if (current == Motion.Attack)
            {
                float power = Mathf.SmoothStep(0, 1, Mathf.Min(t, 2 - t) * 3);
                pitch = power * (12 + Mathf.Sin(t * 36) * 1.4f);
                if (drill) drill.localRotation = drillRest * Quaternion.Euler(0, 1500 * t, 0);
            }
            else if (current == Motion.Hit)
            {
                pitch = -34 * Mathf.Sin(t * 22) * Mathf.Exp(-6 * t);
                roll = -pitch * 0.4f;
            }
            else if (current == Motion.Death)
            {
                float fall = Mathf.Clamp01(t / 0.55f);
                float bounce = Mathf.Clamp01((t - 0.55f) / 0.32f);
                roll = 90 * fall * fall - 11 * Mathf.Sin(Mathf.PI * bounce);
                height = 0.37f * Mathf.Sin(roll * Mathf.Deg2Rad);
            }
            else return;
            units[0].SetPositionAndRotation(origins[0] + Vector3.up * height,
                rotations[0] * Quaternion.Euler(pitch, 0, roll));
        }
    }
}

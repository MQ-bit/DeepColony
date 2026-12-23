using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 모델과 기본 도형을 만들고 놓는 도우미
    public static class ViewKit
    {
        // 편집 모드 미리보기에서는 Destroy를 쓸 수 없다
        public static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

        public static Vector3 Normal(int d) => V(Dirs.X[d], Dirs.Z[d]);

        // 정수 하나로 칸마다 다르지만 매번 같은 배치를 만든다
        public static int Hash(int a, int b) => (int)((uint)(a * 73856093 ^ b * 19349663) % 1000u);

        public static bool Every(float period, float offset) => Mathf.Repeat(Time.time + offset, period) < Time.deltaTime;

        public static void AddClick(GameObject go, ClickKind kind) => go.AddComponent<Clickable>().kind = kind;

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 worldPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Recolored(PlainMaterial(), color);
            return go;
        }

        // 모델을 가로 폭 footprint에 맞춰 줄이고 바닥을 basePos에 맞춘다
        public static GameObject Model(GameObject prefab, Transform parent, Vector3 basePos, float footprint, float yaw = 0f)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            var b = WorldBounds(go);
            float size = Mathf.Max(b.size.x, b.size.z);
            if (size > 0.001f) go.transform.localScale = Vector3.one * (footprint / size);
            b = WorldBounds(go);
            go.transform.position += basePos - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        public static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // 덧붙인 번개 선이나 로봇 팔까지 재면 효과 자리가 밀려나므로 첫 자식인 본체만 잰다
        public static Bounds BodyBounds(StructureLook look)
        {
            if (look.body.size != Vector3.zero) return look.body;
            var body = WorldBounds(look.transform.GetChild(0).gameObject);
            // 다 지은 직후에는 출렁이느라 크기가 달라서, 가라앉은 뒤의 값만 남긴다
            if (look.transform.localScale == Vector3.one) look.body = body;
            return body;
        }

        public static void SyncSet<T>(Dictionary<T, GameObject> objs, List<T> items, System.Func<T, GameObject> create, System.Action<T, GameObject> update)
        {
            foreach (var item in items)
            {
                if (!objs.TryGetValue(item, out var go)) objs[item] = go = create(item);
                update(item, go);
            }
            if (objs.Count == items.Count) return;
            var alive = new HashSet<T>(items);
            var dead = new List<T>();
            foreach (var kv in objs) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var k in dead) { Kill(objs[k]); objs.Remove(k); }
        }

        /// <summary>빛을 받지 않는 재질. 연기와 불빛, 바닥에 눕힌 선이 함께 쓴다.</summary>
        public static Material GlowMaterial => Resources.Load<Material>("BuildingFx");

        public static Vector3 Away(Vector3 at, Vector3 from)
        {
            var d = at - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.zero;
        }
    }
}

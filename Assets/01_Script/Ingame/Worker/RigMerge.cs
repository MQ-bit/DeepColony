using System.Collections.Generic;
using UnityEngine;

namespace DeepColony.Game
{
    // 웹에서는 그리는 시간이 렌더러 개수를 따라가는데, 로봇 한 대가 부품 40개다.
    // 관절 트랜스폼은 그대로 두고 부품 메시만 스킨 메시 하나로 합친다.
    // 메카와 몬스터는 부품이 적어 스킨 계산이 더 비싸므로 합치지 않는다
    public static class RigMerge
    {
        static readonly Dictionary<GameObject, GameObject> merged = new Dictionary<GameObject, GameObject>();
        static Transform shelf;

        /// <summary>prefab의 부품을 합쳐 둔 원본. prefab 대신 이것을 복제한다.</summary>
        public static GameObject Of(GameObject prefab)
        {
            if (prefab == null || !Application.isPlaying) return prefab;
            if (merged.TryGetValue(prefab, out var go) && go != null) return go;
            if (shelf == null)
            {
                shelf = new GameObject("Rigs").transform;
                shelf.gameObject.SetActive(false);
            }
            go = Object.Instantiate(prefab, shelf);
            go.name = prefab.name;
            Merge(go);
            return merged[prefab] = go;
        }

        /// <summary>팔다리를 뻗거나 튕겨 나가도 화면 가장자리에서 사라지지 않게 한다. 크기를 잰 뒤에 부른다.</summary>
        public static void Loosen(GameObject go)
        {
            if (!go.TryGetComponent<SkinnedMeshRenderer>(out var skin)) return;
            var bounds = skin.localBounds;
            bounds.extents *= 1.8f;
            skin.localBounds = bounds;
        }

        public static void Merge(GameObject go)
        {
            var toRoot = go.transform.worldToLocalMatrix;
            var bones = new List<Transform>();
            var binds = new List<Matrix4x4>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var faces = new Dictionary<Material, List<int>>();
            var bounds = new Bounds();
            foreach (var part in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = part.GetComponent<MeshFilter>();
                var mesh = filter.sharedMesh;
                if (!part.enabled || !mesh.isReadable) continue;
                var matrix = toRoot * part.transform.localToWorldMatrix;
                var turn = matrix.inverse.transpose;
                var (v, n, uv) = (mesh.vertices, mesh.normals, mesh.uv);
                for (int i = 0; i < 8; i++)
                {
                    var corner = mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    if (bones.Count == 0 && i == 0) bounds.center = matrix.MultiplyPoint3x4(corner);
                    bounds.Encapsulate(matrix.MultiplyPoint3x4(corner));
                }
                int start = vertices.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    vertices.Add(matrix.MultiplyPoint3x4(v[i]));
                    normals.Add(turn.MultiplyVector(n[i]).normalized);
                    uvs.Add(uv.Length > 0 ? uv[i] : Vector2.zero);
                    weights.Add(new BoneWeight { boneIndex0 = bones.Count, weight0 = 1f });
                }
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var material = part.sharedMaterials[sub];
                    if (!faces.TryGetValue(material, out var list)) faces[material] = list = new List<int>();
                    var triangles = mesh.GetTriangles(sub);
                    if (matrix.determinant < 0f) System.Array.Reverse(triangles);
                    foreach (int i in triangles) list.Add(start + i);
                }
                bones.Add(part.transform);
                binds.Add(matrix.inverse);
                Object.DestroyImmediate(part);
                Object.DestroyImmediate(filter);
            }
            if (bones.Count == 0) return;
            var all = new Mesh { name = go.name, hideFlags = HideFlags.DontSave };
            all.SetVertices(vertices);
            all.SetNormals(normals);
            all.SetUVs(0, uvs);
            all.boneWeights = weights.ToArray();
            all.bindposes = binds.ToArray();
            all.subMeshCount = faces.Count;
            int at = 0;
            foreach (var list in faces.Values) all.SetTriangles(list, at++, false);
            all.bounds = bounds;
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = all;
            skin.bones = bones.ToArray();
            skin.rootBone = go.transform;
            skin.localBounds = bounds;
            skin.quality = SkinQuality.Bone1;
            skin.sharedMaterials = new List<Material>(faces.Keys).ToArray();
        }
    }
}

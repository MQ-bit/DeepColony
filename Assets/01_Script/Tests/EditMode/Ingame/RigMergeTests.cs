using System.Collections.Generic;
using DeepColony.Game;
using NUnit.Framework;
using UnityEngine;

public class RigMergeTests
{
    // 관절을 움직여도 합친 메시가 원래 부품이 있을 자리를 따라가야 한다
    [Test]
    public void Merge_FollowsJoints_LikeTheSeparateParts()
    {
        var root = new GameObject("Rig").transform;
        root.localScale = Vector3.one * 0.35f;
        Transform Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type).transform;
            part.SetParent(parent, false);
            part.localPosition = at;
            part.localScale = scale;
            return part;
        }
        var arm = Part(PrimitiveType.Cube, root, new Vector3(1f, 2f, 0f), new Vector3(0.5f, 2f, 1f));
        var hand = Part(PrimitiveType.Sphere, arm, new Vector3(0f, 1f, 0f), new Vector3(1f, 0.4f, -1f));
        var parts = new List<(Transform t, Vector3[] vertices)>();
        foreach (var t in new[] { arm, hand }) parts.Add((t, t.GetComponent<MeshFilter>().sharedMesh.vertices));

        RigMerge.Merge(root.gameObject);
        Assert.IsEmpty(root.GetComponentsInChildren<MeshRenderer>());
        root.position = new Vector3(5f, 1f, -3f);
        arm.localRotation = Quaternion.Euler(20f, 60f, -35f);
        hand.localPosition += Vector3.right * 0.3f;

        var baked = new Mesh();
        root.GetComponent<SkinnedMeshRenderer>().BakeMesh(baked, true);
        var vertices = baked.vertices;
        int i = 0;
        foreach (var (t, own) in parts)
            foreach (var v in own)
                Assert.That(Vector3.Distance(root.TransformPoint(vertices[i++]), t.TransformPoint(v)), Is.LessThan(0.001f));
        Assert.AreEqual(vertices.Length, i);
        Object.DestroyImmediate(baked);
        Object.DestroyImmediate(root.gameObject);
    }
}

using DeepColony.Game;
using NUnit.Framework;
using UnityEngine;

public class SpringTests
{
    // 느린 프레임(0.1초)에서도 발산하지 않아야 한다
    [TestCase(1f / 60f)]
    [TestCase(1f / 30f)]
    [TestCase(0.1f)]
    public void Kick_PushesTowardReach_ThenSettlesAtRest(float dt)
    {
        var spring = new Spring();
        spring.Kick(Vector3.right);
        float peak = 0f;
        for (int i = 0; i < 90; i++)
        {
            spring.Step(dt);
            peak = Mathf.Max(peak, spring.value.x);
        }
        Assert.That(peak, Is.InRange(0.6f, 1.1f));
        Assert.That(spring.value.magnitude, Is.LessThan(0.001f));
    }
}

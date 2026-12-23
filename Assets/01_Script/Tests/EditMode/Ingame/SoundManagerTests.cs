using System;
using System.Linq;
using DeepColony.Game;
using NUnit.Framework;
using UnityEngine;

public class SoundManagerTests
{
    // 파일을 이름으로 불러오므로, 이름이 어긋나면 게임에서 조용히 소리만 빠진다
    [Test]
    public void EverySoundHasAClip()
    {
        var names = Enum.GetNames(typeof(Sfx)).Append("Flame").Append("Laser").Select(n => "Sfx/" + n)
            .Concat(SoundManager.Calm.Concat(SoundManager.Battle).Select(t => "Music/" + t.name));
        foreach (var n in names) Assert.IsNotNull(Resources.Load<AudioClip>(n), n);
    }
}

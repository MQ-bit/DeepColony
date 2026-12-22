using System.Collections.Generic;
using UnityEngine;

namespace DeepColony.Game
{
    // 죽는 동작을 끝까지 보여 준 뒤 치울 유닛
    public class Wrecks
    {
        readonly List<(GameObject go, float until)> wrecks = new List<(GameObject, float)>();

        public void Add(GameObject go, float seconds) => wrecks.Add((go, Time.time + seconds));

        public void Update()
        {
            for (int i = wrecks.Count - 1; i >= 0; i--)
                if (Time.time >= wrecks[i].until)
                {
                    ViewKit.Kill(wrecks[i].go);
                    wrecks.RemoveAt(i);
                }
        }
    }
}

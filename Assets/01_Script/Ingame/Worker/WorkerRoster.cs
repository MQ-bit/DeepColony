using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 화면에 나와 있는 작업 로봇 명단
    public class WorkerRoster
    {
        readonly ViewStage stage;
        readonly WorkerCargo cargo;

        public const int MaxBots = 16;

        public readonly List<WorkerBot> Bots = new List<WorkerBot>();
        /// <summary>메카 공장을 드나드는 중이라 다른 일을 맡지 않는 로봇.</summary>
        public readonly List<WorkerBot> Transit = new List<WorkerBot>();
        /// <summary>쉬는 로봇이 모이는 본부 앞 칸.</summary>
        public Vector2Int Home;
        readonly GameObject botPrefab = RigMerge.Of(Resources.Load<GameObject>("ColonyWorker"));

        public bool HasPrefab => botPrefab;

        public WorkerRoster(ViewStage stage, WorkerCargo cargo)
        {
            this.stage = stage;
            this.cargo = cargo;
        }

        public WorkerBot Add()
        {
            var bot = new WorkerBot { cell = Home, site = Home };
            bot.t = Object.Instantiate(botPrefab, stage.Surface).transform;
            bot.t.name = "ColonyWorker";
            RigMerge.Loosen(bot.t.gameObject);
            bot.animator = bot.t.GetComponent<Animator>();
            foreach (var part in bot.t.GetComponentsInChildren<Transform>())
                if (part.name == "Auger") bot.auger = part;
                else if (part.name == "CargoPack") bot.cargo = cargo.Load(part, new Vector3(0f, 0.27f, 0f), 0.85f);
            if (!Application.isPlaying)
                foreach (var clip in bot.animator.runtimeAnimatorController.animationClips)
                    if (clip.name.EndsWith("_Idle")) clip.SampleAnimation(bot.t.gameObject, 0f);
            bot.t.position = bot.pos = stage.Cell(Home.x, Home.y);
            bot.t.rotation = Quaternion.Euler(0f, 164f, 0f);
            Bots.Add(bot);
            return bot;
        }

        public void Remove(int i)
        {
            Kill(Bots[i].t.gameObject);
            Bots.RemoveAt(i);
        }

        public int Leaving
        {
            get
            {
                int n = 0;
                foreach (var bot in Transit) if (bot.leaving) n++;
                return n;
            }
        }

        // 로봇은 부품마다 재질 색이 달라서 흰색을 덮지 않고 덮어쓴 색을 지워 되돌린다
        public static void SetOff(WorkerBot bot, bool off)
        {
            if (bot.off == off) return;
            bot.off = off;
            foreach (var r in bot.t.GetComponentsInChildren<Renderer>())
                if (off) SetColor(r, OffColor);
                else r.SetPropertyBlock(null);
        }

        public IEnumerable<Vector3> Positions
        {
            get
            {
                foreach (var bot in Bots) if (bot.t.gameObject.activeSelf) yield return bot.t.position;
                foreach (var bot in Transit) yield return bot.t.position;
            }
        }
    }
}

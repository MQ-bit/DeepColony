using System;
using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeepColony.Game
{
    // 침공, 지반 진동, 멈춘 시설을 알리는 버튼. 누르면 그곳을 본다
    public class AlertPanel : HudPanel
    {
        int look;

        public AlertPanel(GameHud hud) : base(hud) => Build();

        void Build()
        {
            Alert("skull", () => Threatened && St.waveDirs.Length > 0 ? $"{Dirs.Text(St.waveDirs)}쪽에서 침공합니다" : null,
                () => Game.FocusDir(St.waveDirs[look++ % St.waveDirs.Length])).AddToClassList("alert-red");
            Alert("wave", () => S.Invasion.DisasterActive ? $"지반 진동으로 채굴기 진동이 {C.disasterNoiseMul}배입니다"
                : S.Invasion.DisasterWarning ? $"{Mathf.CeilToInt(C.disasterDelay - St.sinceMaintenance)}초 뒤 지반 진동" : null, null);
            SiteAlert("power", s => s.built && s.starved && s.linked, n => $"전력이나 엔지니어가 모자라 멈춘 시설 {n}곳");
            SiteAlert("unlink", s => s.built && !s.linked, n => $"전력 영역 밖이라 꺼진 시설 {n}곳. 중계기로 이으세요");
            SiteAlert("crew", s => !s.built && !s.builder && S.Crew.IdleCrew == 0, n => $"엔지니어를 기다리는 현장 {n}곳. 채굴기를 세우면 엔지니어가 빠져나옵니다");
        }

        Button Alert(string icon, Func<string> text, Action go)
        {
            var b = Slot(hud.Root.Q("alerts"), "alert", go ?? (() => { }));
            Icon(b, icon);
            Bind(() => Show(b, text() != null));
            Tip(b, () => go == null ? text() : text() + "\n<color=#a3adc8>누르면 그곳을 봅니다</color>");
            return b;
        }

        void SiteAlert(string icon, Predicate<Site> match, Func<int, string> text)
        {
            Alert(icon, () =>
            {
                int n = Sites().FindAll(match).Count;
                return n > 0 ? text(n) : null;
            }, () =>
            {
                var found = Sites().FindAll(match);
                if (found.Count == 0) return;
                var at = found[look++ % found.Count].at;
                Game.FocusAt(at.x, at.z);
            });
        }

        struct Site
        {
            public bool built, starved, linked, builder;
            public Vector3 at;
        }

        List<Site> Sites()
        {
            var list = new List<Site>();
            foreach (var m in St.miners)
                list.Add(new Site { built = m.Built, starved = m.starved, linked = m.linked, builder = m.builder, at = Game.View.Stage.AreaCenter(m.gx, m.gy, ColonyMap.MinerSize, ColonyMap.MinerSize) });
            foreach (var b in St.buildings)
            {
                var size = ColonyMap.SizeOf(b.type);
                list.Add(new Site { built = b.Built, starved = b.starved, linked = b.linked, builder = b.builder, at = Game.View.Stage.AreaCenter(b.gx, b.gy, size.w, size.h) });
            }
            return list;
        }
    }
}

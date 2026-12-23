using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 본부에서 뻗는 전력관. 격자를 따라 직각으로만 꺾인다. 관 하나가 메시 하나라 그리기 호출도 하나다
    public class PowerLineView
    {
        readonly GameSession s;
        readonly ArtSet art;
        readonly ViewStage stage;
        readonly AirFx air;

        const float GrowTime = 0.45f, PulseGap = 4f, PulseSpeed = 8f;
        const int PulseTail = 6;

        // spacebits_texture는 16×16칸 색상표다
        static readonly Vector2 PipeColor = Swatch(10, 8), RingColor = Swatch(4, 2), GrooveColor = Swatch(2, 6);
        static Vector2 Swatch(int col, int row) => new Vector2((col + 0.5f) / 16f, 1f - (row + 0.5f) / 16f);

        // 진행 방향에서 본 관의 단면. 가운데 칸이 전류가 흐르는 홈이다
        static readonly Vector2[] PipeSection =
        {
            new Vector2(-0.38f, 0f), new Vector2(-0.38f, 0.12f), new Vector2(-0.26f, 0.26f), new Vector2(-0.09f, 0.26f),
            new Vector2(0.09f, 0.26f), new Vector2(0.26f, 0.26f), new Vector2(0.38f, 0.12f), new Vector2(0.38f, 0f),
        };

        class Cable
        {
            public GameObject go;
            public Mesh mesh;
            public Vector3[] path;
            public Building to;
            public float born;
            public bool grown;
        }

        readonly Dictionary<(Building from, Building to), Cable> cables = new Dictionary<(Building from, Building to), Cable>();
        readonly ParticleSystem.Particle[] pulses = new ParticleSystem.Particle[1500];
        ParticleSystem current;
        float pulsePhase;
        int cableKey;

        public PowerLineView(ViewStage stage, AirFx air)
        {
            this.stage = stage;
            s = stage.Session;
            art = stage.Art;
            this.air = air;
        }

        public void Sync()
        {
            int key = s.State.hqLost ? 19 : 17;
            foreach (var b in s.State.buildings) if (s.Power.SendsPower(b)) key = key * 31 + b.id;
            if (key != cableKey)
            {
                cableKey = key;
                var links = s.Power.PowerLinks();
                foreach (var old in new List<(Building from, Building to)>(cables.Keys))
                    if (!links.Contains(old)) CutCable(old);
                foreach (var link in links)
                    if (!cables.ContainsKey(link)) cables[link] = CreateCable(link.from, link.to);
            }
            if (Application.isPlaying) RunCurrent();
        }

        void CutCable((Building from, Building to) link)
        {
            var cable = cables[link];
            cables.Remove(link);
            if (air.Ready)
                for (int i = 0; i < 10 && cable.path.Length > 0; i++)
                    air.Glow(cable.path[Random.Range(0, cable.path.Length)] + Vector3.up * 0.3f,
                        new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(1f, 3f), Random.Range(-1.5f, 1.5f)), 0.6f, 0.45f, PowerColor);
            Kill(cable.mesh);
            Kill(cable.go);
        }

        Cable CreateCable(Building from, Building to)
        {
            var path = CablePath(from, to);
            var mesh = PipeMesh(path);
            var go = new GameObject("PowerCable", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(stage.Surface, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = art.relay != null ? art.relay.GetComponentInChildren<Renderer>().sharedMaterial : PlainMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return new Cable { go = go, mesh = mesh, path = path, to = to, born = Time.time };
        }

        void RunCurrent()
        {
            if (current == null)
            {
                current = air.Create("Current", 1f, 1f, -60f);
                var fade = current.colorOverLifetime;
                fade.enabled = false;
            }
            pulsePhase = Mathf.Repeat(pulsePhase + Time.deltaTime * PulseSpeed, PulseGap);
            int n = 0;
            bool draining = s.Power.GeneratedPower < s.Power.PowerUsed;
            foreach (var cable in cables.Values)
            {
                if (cable.path.Length < 2) continue;
                if (!cable.grown) Grow(cable);
                if (cable.grown && cable.to.Active) AddPulses(cable, draining, ref n);
            }
            current.SetParticles(pulses, n);
        }

        // 받는 건물 쪽으로 뻗어 나가고, 닿는 순간 번쩍인다
        void Grow(Cable cable)
        {
            float t = Mathf.Clamp01((Time.time - cable.born) / GrowTime);
            int faces = Mathf.CeilToInt(cable.mesh.vertexCount / 4 * (1f - (1f - t) * (1f - t)));
            cable.mesh.SetSubMesh(0, new SubMeshDescriptor(0, faces * 6));
            cable.grown = t >= 1f;
            if (cable.grown && air.Ready) air.Glow(cable.path[cable.path.Length - 1] + Vector3.up * 0.5f, Vector3.zero, 2.6f, 0.45f, PowerColor);
        }

        void AddPulses(Cable cable, bool draining, ref int n)
        {
            // 태양광은 본부 쪽으로 보내고, 저장소는 모자랄 때만 내보낸다
            bool back = cable.to.type == BuildingType.Solar || cable.to.type == BuildingType.Hq || (cable.to.type == BuildingType.Battery && draining);
            float bright = cable.to.type == BuildingType.Solar ? Mathf.Lerp(0.3f, 1f, Sky.Daylight) : 1f;
            int last = cable.path.Length - 1;
            float step = s.Config.cellSize * 0.25f, length = last * step;
            for (float head = pulsePhase; head < length + PulseTail * 0.2f; head += PulseGap)
                for (int i = 0; i < PulseTail && n < pulses.Length; i++)
                {
                    float d = head - i * 0.2f;
                    if (d < 0f || d > length) continue;
                    float at = (back ? length - d : d) / step;
                    int k = Mathf.Min((int)at, last - 1);
                    float fade = 1f - (float)i / PulseTail;
                    var color = Color.Lerp(PowerColor, Color.white, i == 0 ? 0.6f : 0f);
                    color.a = fade * bright;
                    pulses[n++] = new ParticleSystem.Particle
                    {
                        position = Vector3.Lerp(cable.path[k], cable.path[k + 1], at - k) + Vector3.up * 0.32f,
                        startSize = 0.3f + 0.45f * fade,
                        startColor = color,
                        startLifetime = 1f,
                        remainingLifetime = 1f,
                    };
                }
        }

        // 꺾는 방향 둘 가운데 언덕을 덜 넘는 쪽으로 간다
        Vector3[] CablePath(Building from, Building to)
        {
            Vector3 a = from == null ? stage.Hq : stage.CenterOf(from), b = stage.CenterOf(to);
            var xFirst = Trace(a, V(b.x, a.z), b);
            var zFirst = Trace(a, V(a.x, b.z), b);
            var path = Climb(zFirst) < Climb(xFirst) ? zFirst : xFirst;
            float ra = Reach(from), rb = Reach(to);
            path.RemoveAll(p => Inside(p, a, ra) || Inside(p, b, rb));
            return path.ToArray();
        }

        // 관이 건물 모델 속까지 파고들지 않고 벽에 꽂히는 거리
        float Reach(Building b)
        {
            int w = b == null ? ColonyMap.HqSize : ColonyMap.SizeOf(b.type).w;
            return w * s.Config.cellSize * 0.5f * (b == null ? 0.8f : w == 1 ? 0.45f : 0.5f);
        }

        static bool Inside(Vector3 p, Vector3 center, float reach) =>
            Mathf.Abs(p.x - center.x) < reach && Mathf.Abs(p.z - center.z) < reach;

        static float Climb(List<Vector3> path)
        {
            float sum = 0f;
            foreach (var p in path) sum += p.y;
            return sum;
        }

        List<Vector3> Trace(Vector3 a, Vector3 corner, Vector3 b)
        {
            var path = new List<Vector3>();
            void Leg(Vector3 from, Vector3 to)
            {
                int n = Mathf.RoundToInt((to - from).magnitude / (s.Config.cellSize * 0.25f));
                for (int i = path.Count == 0 ? 0 : 1; i <= n; i++)
                {
                    var p = Vector3.Lerp(from, to, n == 0 ? 0f : (float)i / n);
                    p.y = stage.TopAt(p);
                    path.Add(p);
                }
            }
            Leg(a, corner);
            Leg(corner, b);
            return path;
        }

        Mesh PipeMesh(Vector3[] path)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            // 면마다 꼭짓점을 따로 두어야 모서리가 각져 보인다
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 color)
            {
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int i = 0; i < 4; i++) uvs.Add(color);
            }
            Vector3 At(Vector3 p, Vector3 right, int i, float k) => p + right * (PipeSection[i].x * k) + Vector3.up * (PipeSection[i].y * k);
            void Tube(Vector3 a, Vector3 b, Vector3 right, float k, Vector2 side, Vector2 groove)
            {
                for (int i = 0; i < PipeSection.Length - 1; i++)
                    Quad(At(a, right, i, k), At(b, right, i, k), At(b, right, i + 1, k), At(a, right, i + 1, k), i == 3 ? groove : side);
            }
            void Cap(Vector3 p, Vector3 right, float k, bool front)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector3 a = At(p, right, i, k), b = At(p, right, i + 1, k), c = At(p, right, 6 - i, k), d = At(p, right, 7 - i, k);
                    if (front) Quad(a, d, c, b, RingColor);
                    else Quad(a, b, c, d, RingColor);
                }
            }
            void Joint(Vector3 p)
            {
                Vector3 Rim(int i, float r, float y) => p + new Vector3(Mathf.Cos((i + 0.5f) * -Mathf.PI / 4f) * r, y, Mathf.Sin((i + 0.5f) * -Mathf.PI / 4f) * r);
                void Lid(float r, float y, Vector2 color)
                {
                    Quad(Rim(0, r, y), Rim(1, r, y), Rim(2, r, y), Rim(3, r, y), color);
                    Quad(Rim(0, r, y), Rim(3, r, y), Rim(4, r, y), Rim(7, r, y), color);
                    Quad(Rim(4, r, y), Rim(5, r, y), Rim(6, r, y), Rim(7, r, y), color);
                }
                for (int i = 0; i < 8; i++) Quad(Rim(i, 0.68f, 0f), Rim(i + 1, 0.68f, 0f), Rim(i + 1, 0.6f, 0.34f), Rim(i, 0.6f, 0.34f), RingColor);
                Lid(0.6f, 0.34f, RingColor);
                Lid(0.26f, 0.36f, GrooveColor);
            }

            float ringGap = s.Config.cellSize * 0.5f;
            Vector3 Ahead(int i) => V(path[i + 1].x - path[i].x, path[i + 1].z - path[i].z).normalized;
            for (int i = 0; i < path.Length - 1; i++)
            {
                var ahead = Ahead(i);
                var right = V(ahead.z, -ahead.x);
                if (i > 0 && Vector3.Dot(Ahead(i - 1), ahead) < 0.9f) Joint(path[i]);
                Tube(path[i], path[i + 1], right, 1f, PipeColor, GrooveColor);
                // 마디를 월드 좌표에 맞춰야 겹쳐 지나가는 관끼리 어긋나지 않는다
                float along = Mathf.Abs(Vector3.Dot(path[i], ahead)) / ringGap;
                if (Mathf.Abs(along - Mathf.Round(along)) > 0.1f) continue;
                Vector3 a = path[i] - ahead * 0.09f, b = path[i] + ahead * 0.09f;
                Tube(a, b, right, 1.16f, RingColor, RingColor);
                Cap(a, right, 1.16f, false);
                Cap(b, right, 1.16f, true);
            }

            var tris = new int[verts.Count / 4 * 6];
            for (int q = 0, t = 0; q < verts.Count; q += 4)
            {
                tris[t++] = q; tris[t++] = q + 1; tris[t++] = q + 2;
                tris[t++] = q; tris[t++] = q + 2; tris[t++] = q + 3;
            }
            var mesh = new Mesh { name = "PowerCable", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}

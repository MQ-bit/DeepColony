using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewColors;
using static DeepColony.Game.ViewKit;
using static DeepColony.Game.ViewPaint;

namespace DeepColony.Game
{
    // 바닥 전체에 까는 한 장의 흙 무늬
    public class SoilView
    {
        readonly GameSession s;
        readonly ViewStage stage;

        public const int RimRings = 6;

        Texture2D soilTexture;
        public Material Material { get; private set; }

        public SoilView(ViewStage stage)
        {
            this.stage = stage;
            s = stage.Session;
            Build();
        }

        public float GroundSize => (s.Map.HalfWorld + s.Config.cellSize * 2 * (RimRings + 2)) * 2;

        void Build()
        {
            const int res = 1024;
            soilTexture = new Texture2D(res, res, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[res * res];
            float half = s.Map.HalfWorld, size = GroundSize;
            uint seed = s.State.mapSeed;
            var clay = new Color(0.48f, 0.225f, 0.16f);
            var dust = new Color(0.81f, 0.47f, 0.30f);
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float wx = ((x + 0.5f) / res - 0.5f) * size, wz = ((y + 0.5f) / res - 0.5f) * size;
                    float rock = TerrainGen.Soil(seed, wx * 0.064f, wz * 0.064f);
                    float sand = TerrainGen.Soil(seed ^ 713u, wx * 0.13f + rock, wz * 0.31f + rock);
                    float v = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.85f, rock * 0.7f + sand * 0.3f));
                    float grain = 0.96f + Hash(x, y) * 0.00008f;
                    float edge = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz)) + (sand - 0.5f) * 6;
                    float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(half + 10, size / 2 - 3, edge));
                    var color = Color.Lerp(clay, dust, v);
                    // 경사로는 양 끝까지 부드럽게 이어지는 밝은 모래 길로 읽히게 한다.
                    if (stage.PointToCell(V(wx, wz), out int gx, out int gy))
                    {
                        int down = s.Map.RampDirs[gy / 2 * s.Map.BlocksPerSide + gx / 2];
                        if (down >= 0)
                        {
                            var local = (V(wx, wz) - stage.BlockCenter(gx / 2, gy / 2)) / s.Config.cellSize;
                            float across = Mathf.Abs(Vector3.Dot(local, Normal((down + 1) % 4)));
                            float along = Mathf.Abs(Vector3.Dot(local, Normal(down)));
                            float path = (1 - Mathf.SmoothStep(0, 1, across + (sand - 0.5f) * 0.25f)) *
                                Mathf.Clamp01((1 - along) * 4);
                            color = Color.Lerp(color, new Color(0.91f, 0.56f, 0.32f), path * 0.66f);
                        }
                    }
                    px[y * res + x] = Color.Lerp(color * grain, HazeColor, fade);
                }
            soilTexture.SetPixels32(px);
            soilTexture.Apply(true, true);
            Material = new Material(PlainMaterial()) { hideFlags = HideFlags.DontSave };
            Material.SetTexture("_BaseMap", soilTexture);
            Material.SetFloat("_Smoothness", 0f);
            Material.SetColor("_BaseColor", Color.white);
            // 맵 아래를 비워 패인 지형 안쪽으로 배경이 비치지 않게 한다.
            float extent = size * 1.5f;
            void Outside(float x, float z, float width, float depth)
            {
                var ground = Prim(PrimitiveType.Quad, stage.Surface, V(x, z), new Vector3(width, depth, 1), Color.white);
                ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Kill(ground.GetComponent<Collider>());
                var renderer = ground.GetComponent<Renderer>();
                renderer.sharedMaterial = Material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var props = new MaterialPropertyBlock();
                props.SetVector("_BaseMap_ST", new Vector4(width / size, depth / size,
                    0.5f + (x - width / 2) / size, 0.5f + (z - depth / 2) / size));
                renderer.SetPropertyBlock(props);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float offset = sign * (extent + half) / 2;
                Outside(0, offset, extent * 2, extent - half);
                Outside(offset, 0, extent - half, half * 2);
            }
        }

        public void Destroy()
        {
            Kill(Material);
            Kill(soilTexture);
        }
    }
}

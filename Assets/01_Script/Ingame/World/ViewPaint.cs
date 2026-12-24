using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;

namespace DeepColony.Game
{
    // 모델에 색을 입히는 도우미
    public static class ViewPaint
    {
        static readonly Color HurtTint = new Color(1f, 0.42f, 0.34f);

        /// <summary>맞은 유닛을 하얗게 켜 두는 시간과, 다시 켜기까지 쉬는 시간.</summary>
        public const float FlashTime = 0.05f, FlashGap = 0.2f;

        static MaterialPropertyBlock mpb;
        static MaterialPropertyBlock mpbFlat;

        // MaterialPropertyBlock은 SRP Batcher 묶음에서 빠져 드로우콜이 늘어난다. 색만 다른 재질을 만들어 공유한다
        static readonly Dictionary<(Material, int), Material> recolored = new Dictionary<(Material, int), Material>();
        // 덧칠한 재질에 또 칠하면 색이 곱해지므로 원래 재질을 기억해 둔다
        static readonly Dictionary<Material, Material> unpainted = new Dictionary<Material, Material>();

        static readonly Dictionary<(Color, float), Material> outlines = new Dictionary<(Color, float), Material>();

        static Material plainMat, hotMat;

        public static void SetColor(Renderer r, Color c, bool flat = false)
        {
            if (flat)
            {
                if (mpbFlat == null)
                {
                    mpbFlat = new MaterialPropertyBlock();
                    mpbFlat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                }
                mpbFlat.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpbFlat);
                return;
            }
            mpb ??= new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb);
        }

        // flat이면 텍스처를 흰색으로 덮어 색을 그대로 보이게 한다 (주황 지형 메시를 광산 남색으로 쓰기 위해)
        public static void Tint(GameObject go, Color c, bool flat = false)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) SetColor(r, c, flat);
        }

        public static void ClearTint(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(null);
        }

        public static Color Worn(Color c, float harm, float maxHp) => c * Color.Lerp(Color.white, HurtTint, harm / maxHp);

        // 색을 1/40 단위로 끊어 재질 수가 무한히 늘지 않게 한다
        public static Material Recolored(Material m, Color c)
        {
            int r8 = Mathf.RoundToInt(c.r * 40f), g8 = Mathf.RoundToInt(c.g * 40f), b8 = Mathf.RoundToInt(c.b * 40f);
            int key = r8 << 16 | g8 << 8 | b8;
            if (recolored.TryGetValue((m, key), out var v) && v != null) return v;
            v = new Material(m) { hideFlags = HideFlags.DontSave, name = m.name + "_" + key };
            v.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(r8 / 40f, g8 / 40f, b8 / 40f));
            recolored[(m, key)] = v;
            return v;
        }

        public static void Recolor(GameObject go, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) mats[i] = Recolored(mats[i], c);
                r.sharedMaterials = mats;
            }
        }

        /// <summary>몸의 색은 그대로 두고 바깥 윤곽에만 선을 두른다. width는 1080p 화면의 픽셀이다.</summary>
        public static void Outline(GameObject go, Color c, float width)
        {
            if (!outlines.TryGetValue((c, width), out var line) || line == null)
            {
                line = new Material(Resources.Load<Material>("Outline")) { hideFlags = HideFlags.DontSave };
                line.SetColor("_OutlineColor", c);
                line.SetFloat("_Width", width);
                outlines[(c, width)] = line;
            }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = new[] { r.sharedMaterial, line };
        }

        public static void ClearOutline(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = new[] { r.sharedMaterial };
        }

        /// <summary>몇 번을 칠해도 원래 재질에 c를 곱한 색이 된다.</summary>
        public static void Paint(Renderer r, Color c)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                var source = unpainted.TryGetValue(mats[i], out var m) && m != null ? m : mats[i];
                mats[i] = Recolored(source, c);
                unpainted[mats[i]] = source;
            }
            r.sharedMaterials = mats;
        }

        /// <summary>색이 달라졌을 때만 시설 전체를 칠하고 true를 돌려준다.</summary>
        public static bool Repaint(StructureLook look, Color c)
        {
            if (look.shown == c) return false;
            look.shown = c;
            foreach (var r in look.GetComponentsInChildren<MeshRenderer>()) Paint(r, c);
            look.repainted = true;
            look.charge = default;
            return true;
        }

        // CreatePrimitive가 주는 URP 기본 재질은 에디터에만 있어서 빌드에서는 분홍색이 된다
        public static Material PlainMaterial() => plainMat != null ? plainMat : plainMat = Resources.Load<Material>("Plain");

        /// <summary>조명을 받지 않아 밤에도 제 밝기로 빛나는 재질. 1을 넘는 색을 입히면 블룸이 번진다.</summary>
        public static Material HotMaterial() => hotMat != null ? hotMat : hotMat = Resources.Load<Material>("Hot");
    }
}

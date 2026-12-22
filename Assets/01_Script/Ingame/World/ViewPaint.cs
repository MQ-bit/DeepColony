using System.Collections.Generic;
using DeepColony.Core;
using UnityEngine;
using static DeepColony.Game.ViewKit;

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

        static Material plainMat;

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

        // 흙 표면과 바퀴 자국의 기본 재질
        public static Material PlainMaterial()
        {
            if (plainMat != null) return plainMat;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plainMat = tmp.GetComponent<Renderer>().sharedMaterial;
            Kill(tmp);
            return plainMat;
        }
    }
}

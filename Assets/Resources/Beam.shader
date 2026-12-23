Shader "DeepColony/Beam"
{
    Properties { [HDR] _Color ("Halo", Color) = (0.05, 0.75, 1.5, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            // 땅이 밝은 주황이라 더하기만 하면 푸른빛이 하얗게 뜬다. 빛무리가 바탕을 조금 덮게 한다
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Point { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Point vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Point o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.color = color;
                return o;
            }

            half4 frag(Point p) : SV_Target
            {
                float across = abs(p.uv.y - 0.5) * 2;
                float flow = 0.5 + 0.5 * sin(p.uv.x * 5 - _Time.y * 45) * sin(p.uv.x * 2.3 - _Time.y * 28);
                float halo = pow(saturate(1 - across), 2.2) * (0.75 + 0.35 * flow);
                float core = smoothstep(0.17 + 0.04 * flow, 0.06, across);
                float power = p.color.a;
                return half4((_Color.rgb * halo + core * half3(1.8, 2.2, 2.4)) * power, saturate(halo * 1.1 + core) * power);
            }
            ENDHLSL
        }
    }
}

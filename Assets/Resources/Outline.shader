Shader "DeepColony/Outline"
{
    Properties
    {
        _OutlineColor ("Color", Color) = (1, 1, 1, 1)
        _Width ("Width (1080p pixels)", Float) = 3
        _Push ("Push back (m)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _Width;
                float _Push;
            CBUFFER_END

            float4 vert(float3 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position);
                float4 clip = TransformWorldToHClip(world);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(normal)).xy;
                dir.x *= _ScreenParams.x / _ScreenParams.y;
                dir = normalize(dir + 1e-5);
                clip.xy += dir * float2(_ScreenParams.y / _ScreenParams.x, 1) * (_Width / 540.0) * clip.w;
                // 다른 부위 뒤로 물려서 팔과 몸 사이의 선은 가려지고 바깥 윤곽만 남는다
                float4 back = TransformWorldToHClip(world - GetWorldSpaceNormalizeViewDir(world) * _Push);
                clip.z = back.z / back.w * clip.w;
                return clip;
            }

            half4 frag() : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}

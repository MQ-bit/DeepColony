Shader "DeepColony/Monster"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0.11
        _Smoothness ("Smoothness", Range(0, 1)) = 0.32
        [HDR] _RimColor ("Rim", Color) = (0.35, 0.6, 1.3, 1)
        [HDR] _EmberColor ("Ember", Color) = (5, 1.3, 0.15, 1)
        _Burn ("Burn", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _RimColor;
            half4 _EmberColor;
            half _Metallic;
            half _Smoothness;
            half _Burn;
        CBUFFER_END

        float Hash(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float Noise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + 1.0), f.x), f.y), f.z);
        }

        // 다 타기까지 남은 정도. 부위마다 따로 움직이므로 월드가 아니라 모델 좌표로 구해야 무늬가 흐르지 않는다
        float BurnLeft(float3 positionOS)
        {
            if (_Burn <= 0) return 1;
            float left = Noise(positionOS * 5.0) * 0.7 + Noise(positionOS * 13.0) * 0.3 - (_Burn * 1.15 - 0.1);
            clip(left);
            return left;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            // Sky가 넣는다. 낮 0, 한밤 1
            half _Night;

            struct Input { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Point
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 model : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Point vert(Input v)
            {
                Point o;
                o.model = v.position.xyz;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 frag(Point p) : SV_Target
            {
                float left = BurnLeft(p.model);

                InputData light = (InputData)0;
                light.positionWS = p.world;
                light.positionCS = p.position;
                light.normalWS = normalize(p.normal);
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p.world);
                light.shadowCoord = TransformWorldToShadowCoord(p.world);
                light.bakedGI = SampleSH(light.normalWS);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.position);
                light.shadowMask = half4(1, 1, 1, 1);

                SurfaceData skin = (SurfaceData)0;
                skin.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).rgb * _BaseColor.rgb;
                skin.metallic = _Metallic;
                skin.smoothness = _Smoothness;
                skin.occlusion = 1;
                skin.alpha = 1;

                half rim = pow(1 - saturate(dot(light.normalWS, light.viewDirectionWS)), 3);
                skin.emission = _RimColor.rgb * rim * lerp(0.25, 1, _Night);
                if (_Burn > 0)
                {
                    // 구멍 둘레는 숯처럼 검게 그을고 맨 끝만 불씨로 빛난다
                    skin.albedo *= smoothstep(0.05, 0.3, left);
                    skin.emission = skin.emission * (1 - _Burn) + _EmberColor.rgb * smoothstep(0.09, 0.0, left);
                }

                half4 color = UniversalFragmentPBR(light, skin);
                color.rgb = MixFog(color.rgb, p.fog);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Point { float4 position : SV_POSITION; float3 model : TEXCOORD0; };

            Point vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Point o;
                float3 world = TransformObjectToWorld(position.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 toLight = normalize(_LightPosition - world);
                #else
                    float3 toLight = _LightDirection;
                #endif
                o.position = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), toLight)));
                o.model = position.xyz;
                return o;
            }

            half4 frag(Point p) : SV_Target
            {
                BurnLeft(p.model);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Point { float4 position : SV_POSITION; float3 model : TEXCOORD0; };

            Point vert(float4 position : POSITION)
            {
                Point o;
                o.position = TransformObjectToHClip(position.xyz);
                o.model = position.xyz;
                return o;
            }

            half frag(Point p) : SV_Target
            {
                BurnLeft(p.model);
                return p.position.z;
            }
            ENDHLSL
        }

        // PC 품질의 SSAO가 읽는다. 없으면 몬스터 자리에 뒤쪽 땅의 그늘이 비친다
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Point { float4 position : SV_POSITION; float3 model : TEXCOORD0; float3 normal : TEXCOORD1; };

            Point vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Point o;
                o.position = TransformObjectToHClip(position.xyz);
                o.model = position.xyz;
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }

            half4 frag(Point p) : SV_Target
            {
                BurnLeft(p.model);
                return half4(NormalizeNormalPerPixel(p.normal), 0);
            }
            ENDHLSL
        }
    }
}

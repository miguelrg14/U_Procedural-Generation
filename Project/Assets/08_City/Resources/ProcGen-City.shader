// Everything in the city: walls with windows laid out in metres, roofs, ground, water, trees and lights. What a surface
// is comes in the alpha of its colour. Day and night are the same scene with other light: at night each window decides
// by itself whether someone is home.
Shader "Hidden/ProcGen/City"
{
    Properties
    {
        _SunDirection ("Towards the sun", Vector) = (0.5, 0.6, -0.4, 0)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _SkyColor ("Sky", Color) = (0.4, 0.55, 0.75, 1)
        _HazeColor ("Haze", Color) = (0.6, 0.7, 0.8, 1)
        _Night ("Night", Range(0, 1)) = 0
        _Grown ("Grown", Float) = 10
        _Haze ("Haze per metre", Float) = 0.0004
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _SunDirection;
        half4 _SunColor, _SkyColor, _HazeColor;
        float _Night, _Grown, _Haze;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 along : TEXCOORD0;
            float2 own : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Buildings rise out of the ground, the ones in the middle first
        float3 Rise(Attributes input)
        {
            float3 p = input.positionOS.xyz;
            if (input.own.y > 0)
            {
                float t = saturate(_Grown * 1.6 - input.own.y - input.own.x * 0.25);
                p.y *= t * t * (3 - 2 * t);
            }
            return TransformObjectToWorld(p);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 along : TEXCOORD2;
                nointerpolation float2 own : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings vert (Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = Rise(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.along = input.along;
                output.own = input.own;
                output.color = input.color;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half3 Sky(float3 way)
            {
                half3 up = _SkyColor.rgb, low = _HazeColor.rgb;
                half3 sky = lerp(low, up, saturate(way.y * 1.6));
                return sky + _SunColor.rgb * pow(saturate(dot(way, _SunDirection.xyz)), 60) * 1.2;
            }

            half4 frag (Varyings input) : SV_Target
            {
                int surface = (int)floor(input.color.a * 8);
                float3 n = normalize(input.normalWS);
                float3 look = normalize(_WorldSpaceCameraPos - input.positionWS);
                float away = distance(_WorldSpaceCameraPos, input.positionWS);
                half3 albedo = input.color.rgb, glow = 0;
                float mirror = 0;

                if (surface <= 1)
                {
                    // Bays 3 m wide and floors 3.3 m high; a shop front is one tall floor with wide panes
                    float glassy = albedo.b > albedo.r ? 1 : 0;
                    float2 size = surface == 1 ? float2(4.5, 4.2) : float2(lerp(2.7, 1.7, glassy), 3.3);
                    float2 cell = input.along / size, inside = frac(cell), id = floor(cell);
                    float2 half_ = surface == 1 ? float2(0.42, 0.36) : lerp(float2(0.22, 0.27), float2(0.44, 0.38), glassy);
                    float2 blur = max(fwidth(cell), 1e-4);
                    float2 edge = saturate((half_ - abs(inside - 0.5)) / blur + 0.5);
                    // Far away the windows are smaller than a pixel: they turn into their average instead of flickering
                    float fine = saturate(1.6 - max(blur.x, blur.y) * 2.2);
                    float pane = lerp(half_.x * half_.y * 4, edge.x * edge.y, fine);
                    float who = Hash(float3(id, input.own.x * 977));
                    float awake = surface == 1 ? 0.8 : lerp(0.32, 0.45, glassy);
                    float lit = lerp(awake, step(1 - awake, who), fine);
                    half3 warm = lerp(half3(1.0, 0.62, 0.28), half3(0.85, 0.9, 1.0), step(0.75, frac(who * 17.3)) * 0.8);
                    glow = warm * pane * lit * _Night * (0.35 + 0.9 * frac(who * 7.7)) * (surface == 1 ? 1.5 : 1.0);
                    albedo = lerp(albedo, half3(0.05, 0.065, 0.085), pane);
                    // A line of shade under each floor
                    albedo *= 1 - 0.18 * fine * step(0.94, inside.y) * (1 - glassy);
                    mirror = pane * 0.75;
                    // Streets are deep: less sky reaches the lower floors
                    albedo *= lerp(0.55, 1, saturate(input.positionWS.y / 16));
                }
                else if (surface == 5)
                {
                    float2 p = input.positionWS.xz;
                    float t = _Time.y;
                    float2 wave = float2(sin(p.x * 0.55 + p.y * 0.3 + t * 1.1) + sin(p.x * 1.3 - p.y * 0.8 + t * 1.7), sin(p.y * 0.6 - p.x * 0.25 + t * 0.9) + sin(p.y * 1.5 + p.x * 0.7 + t * 1.9));
                    n = normalize(float3(wave.x * 0.03, 1, wave.y * 0.03) + float3(0, away * 0.002, 0));
                    mirror = 0.9;
                }
                else if (surface == 4)
                {
                    // Lamps every so often leave pools of light on the road
                    float2 p = input.positionWS.xz / 26;
                    float2 q = frac(p) - 0.5;
                    glow = half3(1.0, 0.6, 0.27) * (0.05 + 0.17 * exp(-dot(q, q) * 14)) * _Night;
                }
                else if (surface == 3) glow = half3(1.0, 0.6, 0.27) * albedo * 0.12 * _Night;
                else if (surface == 7) return half4(input.color.rgb * lerp(0.55, 2.4, _Night), 1);

                float sun = saturate(dot(n, _SunDirection.xyz));
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                sun *= MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS));
                #endif
                half3 ambient = lerp(_HazeColor.rgb * 0.35, _SkyColor.rgb * 0.75 + _HazeColor.rgb * 0.2, n.y * 0.5 + 0.5);
                half3 color = albedo * (_SunColor.rgb * sun + ambient);

                if (mirror > 0)
                {
                    float3 back = reflect(-look, n);
                    back.y = abs(back.y);
                    float fresnel = 0.06 + 0.94 * pow(1 - saturate(dot(n, look)), 5);
                    color = lerp(color, Sky(back), mirror * saturate(fresnel + 0.14));
                }
                color += glow;
                float haze = 1 - exp(-away * _Haze);
                return half4(lerp(color, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 vert (Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = Rise(input), n = TransformObjectToWorldNormal(input.normalOS);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
                #if UNITY_REVERSED_Z
                clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }

            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}

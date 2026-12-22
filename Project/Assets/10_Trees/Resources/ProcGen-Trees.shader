// Bark, leaves, ground, grass and points of light, all of them meshes whose vertices know the place they grow from and
// when. Growth, wind and seasons happen here, so nothing has to be sent again while they change.
Shader "Hidden/ProcGen/Trees"
{
    Properties
    {
        _Kind ("0 bark, 1 leaf, 2 ground, 3 grass, 4 light", Float) = 0
        _Cull ("Cull", Float) = 2
        _SunDirection ("Towards the sun", Vector) = (0.5, 0.6, -0.4, 0)
        _Grown ("Grown", Float) = 1
        _Season ("Season: 0 spring, 1 summer, 2 autumn, 3 winter", Float) = 1
        _Wind ("Wind", Float) = 0.4
        _ByTree ("Colour by tree", Float) = 0
        _Haze ("Haze", Color) = (0.6, 0.7, 0.8, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _SunDirection;
        half4 _Haze;
        float _Kind, _Cull, _Grown, _Season, _Wind, _ByTree;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float4 how : TEXCOORD0;   // along, around (or corner), how much it sways, a number of its own
            float4 from : TEXCOORD1;  // the place it grows from, and when
        };

        // How far a leaf has fallen: 0 on its twig, 1 on the ground
        float Fallen(float own)
        {
            float t = _Season - 2.15 - own * 0.65;
            return saturate(t * 6);
        }

        float3 Place(Attributes input)
        {
            float3 p = input.positionOS.xyz, from = input.from.xyz;
            float own = input.how.w, sway = input.how.z, t = _Time.y;
            float size = 1;
            if (_Kind < 0.5) size = pow(saturate((_Grown - input.from.w) / max(1.02 - input.from.w, 0.02)), 0.6);
            else if (_Kind < 1.5)
            {
                // Buds in spring, and nothing left in the middle of winter
                size = saturate((_Grown - input.from.w - 0.04) * 7) * lerp(0.55, 1, saturate(_Season * 1.6 + own * 0.3));
                size *= 1 - saturate((_Season - 2.95 - own * 0.25) * 5);
            }
            else if (_Kind > 3.5)
            {
                size = step(_Grown, input.from.w);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                return from + (right * input.how.x + up * input.how.y) * size * 0.035;
            }
            p = from + (p - from) * size;
            float gust = sin(t * 0.7 + from.x * 0.15 + from.z * 0.1) * 0.5 + 0.7;
            float3 push = float3(sin(t * 1.3 + from.x * 0.35 + from.y * 0.2), 0, cos(t * 1.1 + from.z * 0.3) * 0.6) * sway * _Wind * gust;
            if (_Kind > 0.5 && _Kind < 1.5)
            {
                push += float3(sin(t * 5 + own * 40), sin(t * 6.3 + own * 70), cos(t * 5.7 + own * 90)) * 0.018 * _Wind * gust;
                float f = Fallen(own);
                float ground = 0.03 + own * 0.03;
                p.y = lerp(p.y, ground + (p.y - from.y) * 0.2, f);
                push *= 1 - f;
                push.xz += float2(sin(f * 9 + own * 50), cos(f * 7 + own * 30)) * 0.5 * f * (1 - f) + float2(cos(own * 91), sin(own * 77)) * f * 1.1;
            }
            return p + push;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 how : TEXCOORD2;
                half4 color : COLOR;
            };

            // Spring, summer, autumn; each leaf turns at its own time
            half3 LeafColor(half3 tint, float own)
            {
                half3 spring = lerp(half3(0.34, 0.46, 0.09), half3(0.44, 0.55, 0.16), own);
                half3 summer = lerp(half3(0.07, 0.19, 0.035), half3(0.16, 0.3, 0.06), own);
                half3 autumn = lerp(lerp(half3(0.62, 0.36, 0.04), half3(0.62, 0.14, 0.025), frac(own * 7.3)), half3(0.3, 0.12, 0.04), saturate(_Season - 2.4));
                float turn = saturate((_Season - 1.25 - own * 0.45) * 2.6);
                return lerp(lerp(spring, summer, saturate(_Season * 1.3)), autumn, turn) * tint;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = Place(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = input.normalOS;
                output.how = input.how;
                output.color = input.color;
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float snow = smoothstep(2.75, 3, _Season), own = input.how.w;
                half3 albedo = input.color.rgb;
                float through = 0;
                if (_Kind > 3.5)
                {
                    clip(0.8 - dot(input.how.xy, input.how.xy));
                    return half4(1.0, 0.75, 0.25, 1);
                }
                if (_Kind < 0.5)
                {
                    // Furrows along the branch, finer on the thin ones
                    float around = input.how.y, along = input.how.x;
                    float furrow = Noise(float2(around * 14, along * 1.6)) * 0.6 + Noise(float2(around * 31, along * 5)) * 0.4;
                    albedo *= 0.62 + 0.7 * furrow;
                    albedo = lerp(albedo, half3(0.4, 0.43, 0.48), snow * smoothstep(0.45, 0.8, n.y));
                }
                else if (_Kind < 1.5)
                {
                    albedo = LeafColor(input.color.rgb, own);
                    through = 0.75;
                }
                else
                {
                    float patch = Noise(input.positionWS.xz * 0.35) * 0.6 + Noise(input.positionWS.xz * 1.7) * 0.4;
                    half3 green = lerp(half3(0.1, 0.17, 0.035), half3(0.19, 0.26, 0.07), patch);
                    green = lerp(green, half3(0.3, 0.26, 0.1), saturate(_Season - 1.6) * 0.65);
                    albedo = _Kind > 2.5 ? green * input.color.rgb * lerp(0.75, 1.7, input.how.x) : green * 0.85;
                    albedo = lerp(albedo, half3(0.4, 0.43, 0.48), snow * (_Kind > 2.5 ? 0.5 + 0.5 * input.how.x : 1));
                    through = _Kind > 2.5 ? 0.4 : 0;
                }
                if (_ByTree > 0.5 && _Kind < 1.5) albedo = lerp(0.12, input.color.a < 0 ? 1 : saturate(abs(frac(input.color.a * 3.236 + float3(0, 0.667, 0.333)) * 6 - 3) - 1), 0.75) * 0.5;

                float facing = dot(n, _SunDirection.xyz);
                float sun = saturate(facing) + through * saturate(-facing) * 0.55 + through * 0.12;
                float shade = 1;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS));
                #endif
                float3 look = normalize(input.positionWS - _WorldSpaceCameraPos);
                // Leaves between the eye and the sun shine
                float glow = through * pow(saturate(dot(look, _SunDirection.xyz)), 4) * 0.8;
                half3 light = half3(1.75, 1.55, 1.2) * (sun + glow) * shade;
                half3 sky = lerp(half3(0.2, 0.2, 0.15), half3(0.38, 0.47, 0.62), n.y * 0.5 + 0.5);
                half3 color = albedo * (light + sky);
                float away = distance(_WorldSpaceCameraPos, input.positionWS);
                float edge = _Kind > 1.5 ? smoothstep(16, 42, length(input.positionWS.xz)) : 0;
                return half4(lerp(color, _Haze.rgb, max(edge, 1 - exp(-away * 0.004))), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 vert (Attributes input) : SV_POSITION
            {
                float3 p = Place(input);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(p, _Kind > 0.5 ? _LightDirection : input.normalOS, _LightDirection));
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

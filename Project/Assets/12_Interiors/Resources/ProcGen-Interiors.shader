// The house: sun with shadows that come in through the windows, a lamp in each room that never leaves it, since every
// vertex knows its room, and shade in the corners worked out from the walls of the room instead of from the screen.
Shader "Hidden/ProcGen/Interiors"
{
    Properties
    {
        _SunDirection ("Towards the sun", Vector) = (0.5, 0.6, -0.4, 0)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _SkyColor ("Sky", Color) = (0.4, 0.55, 0.75, 1)
        _Fog ("Colour far away", Color) = (0.6, 0.7, 0.8, 1)
        _LampColor ("Lamps", Color) = (1, 0.72, 0.42, 1)
        _Own ("Room of what moves", Float) = -1
        _OwnRoom ("Its walls", Vector) = (0, 0, 0, 0)
        _Alpha ("How see-through", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 0
        _Write ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _SunDirection;
        half4 _SunColor, _SkyColor, _Fog, _LampColor;
        float4 _OwnRoom;
        float _Alpha, _Src, _Dst, _Write, _Own;
        CBUFFER_END
        float _RoomLamps[16];

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float4 kind : TEXCOORD0; // what it is made of, its room, and its place on the quad
            float4 room : TEXCOORD1; // the walls of its room: low x, low z, high x, high z
        };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            Blend [_Src] [_Dst]
            ZWrite [_Write]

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
                float4 kind : TEXCOORD2;
                nointerpolation float4 room : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.kind = input.kind;
                output.room = input.room;
                // Whoever walks is in no room of its own: the one they are in now
                if (input.kind.y < -1.5) { output.kind.y = _Own; output.room = _OwnRoom; }
                output.color = input.color;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // Lines of a pattern that fade out before they are thinner than a pixel
            float Joint(float x, float width)
            {
                float w = fwidth(x), e = abs(frac(x + 0.5) - 0.5);
                return (1 - smoothstep(width, width + max(w, 0.002), e)) * saturate(width * 2.5 / max(w, 0.001));
            }

            half3 Paint(int kind, half3 color, float3 p, inout float shine)
            {
                if (kind == 1)
                {
                    // Boards 14 cm wide, each cut somewhere else and with its own tone
                    float row = floor(p.z / 0.14), x = p.x / 1.3 + Hash(float2(row, 3)) * 7;
                    float own = Hash(float2(row, floor(x)));
                    color *= 0.8 + 0.34 * own;
                    color *= 0.93 + 0.14 * Noise(float2(p.x * 5 + own * 40, p.z * 60));
                    color *= 1 - 0.5 * max(Joint(p.z / 0.14, 0.02), Joint(x, 0.0025));
                    shine = 0.22;
                }
                else if (kind == 2)
                {
                    float2 q = p.xz / 0.4;
                    color *= 0.94 + 0.1 * Hash(floor(q + 0.5));
                    color *= 1 - 0.25 * max(Joint(q.x, 0.012), Joint(q.y, 0.012));
                    shine = 0.35;
                }
                else if (kind == 3)
                {
                    float n = Noise(p.xz * 0.45) * 0.6 + Noise(p.xz * 2.3) * 0.4;
                    color *= 0.75 + 0.5 * n;
                    color *= 0.88 + 0.24 * Noise(p.xz * 23);
                }
                else if (kind == 6) color *= 0.92 + 0.16 * Noise(p.xz * 60 + p.y * 45);
                else if (kind == 7)
                {
                    float row = floor(p.z / 0.5);
                    float x = p.x / 0.5 + row * 0.5;
                    color *= 0.86 + 0.24 * Hash(float2(floor(x + 0.5), row));
                    color *= 1 - 0.35 * max(Joint(x, 0.02), Joint(p.z / 0.5, 0.02));
                }
                else if (kind == 8)
                {
                    color *= 0.88 + 0.24 * Noise(float2(p.x + p.z, p.y) * float2(4, 45));
                    shine = 0.15;
                }
                return color;
            }

            half4 frag (Varyings input) : SV_Target
            {
                int kind = (int)round(input.kind.x), room = (int)round(input.kind.y);
                float3 p = input.positionWS, n = normalize(input.normalWS), look = normalize(_WorldSpaceCameraPos - p);
                if (kind == 10)
                {
                    // Shade under a piece of furniture: soft towards the edge of the quad
                    float2 e = 1 - abs(input.kind.zw);
                    float2 s = smoothstep(0, input.room.xy, e);
                    return half4(0, 0, 0, s.x * s.y * input.color.a);
                }
                float sun = saturate(dot(n, _SunDirection.xyz)), shine = 0;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (sun > 0) sun *= MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                #endif
                half3 color = Paint(kind, input.color.rgb, p, shine);

                // Corners get less light: how far each pair of walls and the floor are, except the one this belongs to
                float shade = 1;
                bool inside = room >= 0;
                if (inside)
                {
                    float2 far = min(p.xz - input.room.xy, input.room.zw - p.xz);
                    float2 corner = lerp(0.5, 1, saturate(1 - exp(-max(far, 0) * 3.2)));
                    corner = lerp(corner, 1, abs(n.xz));
                    float low = lerp(0.62, 1, saturate(1 - exp(-max(p.y, 0) * 4)));
                    shade = corner.x * corner.y * lerp(low, 1, abs(n.y));
                }
                // Light that has already bounced: from above, and warm from the floor
                half3 bounced = lerp(half3(0.3, 0.24, 0.19), half3(1, 1, 1), n.y * 0.5 + 0.5) * _SkyColor.rgb;
                // A little of each side, so that two walls never look the same
                bounced *= 0.88 + 0.1 * n.x + 0.12 * n.z * -1;
                half3 light = _SunColor.rgb * sun * (inside ? 1 : 0.62) + bounced * shade * (inside ? 1.15 : 0.62);
                half3 gloss = 0;
                if (shine > 0)
                {
                    float3 h = normalize(look + _SunDirection.xyz);
                    gloss = _SunColor.rgb * sun * pow(saturate(dot(n, h)), 60) * shine * 2;
                }
                if (inside)
                {
                    // The lamp hangs in the middle of the room
                    float3 lamp = float3((input.room.x + input.room.z) * 0.5, 2.15, (input.room.y + input.room.w) * 0.5) - p;
                    float d = length(lamp), on = _RoomLamps[min(room, 15)];
                    float facing = saturate(dot(n, lamp / d) * 0.75 + 0.25);
                    light += _LampColor.rgb * on * facing * shade * 5.5 / (1.5 + d * d);
                }
                if (kind == 5) light = 0.35 + 2.6 * (inside ? _RoomLamps[min(room, 15)] : 0);
                if (kind == 9)
                {
                    // Glass: the sky seen at a slant
                    float f = 0.1 + 0.9 * pow(1 - saturate(abs(dot(n, look))), 4);
                    return half4(_SkyColor.rgb * 1.4 + _SunColor.rgb * 0.08, saturate(f) * 0.75 + 0.1);
                }
                color = color * light + gloss;
                color = lerp(color, _Fog.rgb, smoothstep(24, 70, length(p.xz)));
                // Highlights roll off instead of being cut
                return half4(color / (1 + max(max(color.r, color.g), color.b) * 0.28) * 1.1, _Alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 vert (Attributes input) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(input.positionOS.xyz), n = TransformObjectToWorldNormal(input.normalOS);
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

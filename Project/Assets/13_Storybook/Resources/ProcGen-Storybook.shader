// Everything of the hamlet. Pieces grow from their own middle since the moment they were born, which goes in their vertices;
// grass, ground and paths read one picture of what has been built.
Shader "Hidden/ProcGen/Storybook"
{
    Properties { _Mode ("0 pieces, 1 ground, 2 grass, 3 sky", Float) = 0 _Still ("Grown already", Float) = 0 _Glow ("Marked", Float) = 0 _Test ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float _Mode, _Still, _Glow, _Test;
        CBUFFER_END
        float4 _SbSun, _SbSunColor, _SbHigh, _SbLow, _SbLamps[12];
        float _SbTime, _SbNight;
        sampler2D _SbMap;

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 kind : TEXCOORD0; float4 birth : TEXCOORD1; };

        float Hash (float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float Noise (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
        float2 MapAt (float2 p) { return p / 64 + 0.5; }

        float3 Place (Attributes v)
        {
            float3 p = v.positionOS.xyz;
            if (_Mode > 1.5 && _Mode < 2.5)
            {
                // One blade, narrower far away than a pixel would like, bent by the wind
                float3 root = p;
                float side = v.kind.x, tip = side == 0 ? 1 : 0;
                float room = tex2Dlod(_SbMap, float4(MapAt(root.xz), 0, 0)).r;
                room *= step(abs(root.x), 31.9) * step(abs(root.z), 31.9) + step(31.9, max(abs(root.x), abs(root.z)));
                float h = v.kind.y * room;
                float far = distance(root, _WorldSpaceCameraPos), w = (0.022 + far * 0.0009) * (v.kind.w > 0.5 ? 1.8 : 1);
                float2 d = float2(cos(v.kind.z), sin(v.kind.z));
                float wind = Noise(root.xz * 0.25 + _SbTime * float2(0.6, 0.35)) - 0.35;
                p.xz += d * side * w * step(0.01, h);
                p.xz += tip * h * (float2(0.7, 0.4) * wind * 1.1 + d.yx * 0.35);
                p.y += tip * h - (1 - tip) * 0.02;
                return p;
            }
            if (_Mode > 0.5) return p;
            float sway = v.kind.w;
            if (v.kind.x > 5.5 && v.kind.x < 6.5) p.z += sin(_SbTime * 5 - sway * 6) * sway * 0.13;
            else p.xz += sway * sin(_SbTime * float2(1.7, 1.3) + p.xz * 2.1 + p.y * 1.3 + unity_ObjectToWorld._m03_m23);
            if (_Still < 0.5)
            {
                float t = saturate((_SbTime - v.birth.w) / 0.42), b = t - 1;
                p = v.birth.xyz + (p - v.birth.xyz) * (t <= 0 ? 0 : 1 + 2.4 * b * b * b + 1.4 * b * b);
            }
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZTest [_Test]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 kind : TEXCOORD2; float3 local : TEXCOORD3; half4 color : COLOR; };

            Varyings vert (Attributes v)
            {
                Varyings o; float3 p = Place(v);
                o.world = TransformObjectToWorld(p); o.positionCS = TransformWorldToHClip(o.world); o.normal = _Mode > 1.5 ? float3(0, 1, 0) : TransformObjectToWorldNormal(v.normalOS);
                o.kind = v.kind; o.color = v.color; o.local = v.positionOS.xyz - v.birth.xyz;
                if (_Mode > 1.5 && _Mode < 2.5) o.kind.y = v.kind.x == 0 ? 1 : 0;
                return o;
            }

            half3 Sky (float3 d)
            {
                half3 c = lerp(_SbLow.rgb, _SbHigh.rgb, smoothstep(-0.05, 0.6, d.y));
                c += _SbSunColor.rgb * pow(saturate(dot(d, _SbSun.xyz)), 24) * 0.35 * (1 - _SbNight);
                return c;
            }

            half3 Meadow (float2 p)
            {
                float a = Noise(p * 0.09 + 3), b = Noise(p * 0.45);
                half3 c = lerp(half3(0.23, 0.37, 0.1), half3(0.42, 0.5, 0.15), a);
                return lerp(c, half3(0.5, 0.52, 0.2), saturate(b * 1.4 - 0.75) * 0.6);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 away = _WorldSpaceCameraPos - i.world, view = normalize(away), n = normalize(i.normal);
                if (_Mode > 2.5)
                {
                    float3 d = -view; half3 s = Sky(d);
                    float2 q = d.xz / max(0.08, d.y + 0.12) * 1.3 + _SbTime * 0.006;
                    float cloud = Noise(q) * 0.5 + Noise(q * 2.1 + 7) * 0.28 + Noise(q * 4.3) * 0.15 + Noise(q * 9) * 0.07;
                    cloud = smoothstep(0.5, 0.78, cloud) * saturate(d.y * 5);
                    s = lerp(s, _SbLow.rgb * 0.5 + _SbSunColor.rgb * 0.45 + 0.05, cloud * 0.85);
                    float star = Hash(floor(d.xz / (abs(d.y) + 0.3) * 160));
                    return half4(s + _SbNight * step(0.9965, star) * saturate(d.y * 3) * (1 - cloud), 1);
                }
                bool leafy = false; half3 albedo, glow = 0; float shine = 0, ao = 1, through = 0;
                if (_Mode > 1.5)
                {
                    albedo = Meadow(i.world.xz) * lerp(0.55, 1.35, i.kind.y); through = 0.3 * i.kind.y;
                    if (i.kind.w > 0.5 && i.kind.y > 0.45) albedo = i.kind.w < 1.35 ? half3(0.95, 0.93, 0.85) : i.kind.w < 1.7 ? half3(0.98, 0.75, 0.2) : half3(0.8, 0.42, 0.75);
                    ao = 1 - 0.5 * tex2D(_SbMap, MapAt(i.world.xz)).b;
                }
                else if (_Mode > 0.5)
                {
                    float2 p = i.world.xz; half4 map = max(abs(p.x), abs(p.y)) < 31.9 ? tex2D(_SbMap, MapAt(p)) : half4(1, 0, 0, 1);
                    albedo = Meadow(p) * 0.8;
                    half3 dirt = lerp(half3(0.4, 0.29, 0.17), half3(0.5, 0.38, 0.24), Noise(p * 3));
                    albedo = lerp(dirt, albedo, smoothstep(0.15, 0.7, map.r + (Noise(p * 7) - 0.5) * 0.4));
                    float edge = map.g + (Noise(p * 5) - 0.5) * 0.45;
                    if (edge > 0.35)
                    {
                        // Cobbles: the nearest of nine points, and how much nearer than the next
                        float2 q = p * 3.6, c = floor(q); float a = 9, b = 9, own = 0; float2 to = 0;
                        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                        {
                            float2 k = c + float2(x, y), h = float2(Hash(k), Hash(k + 57)), d = k + 0.2 + 0.6 * h - q; float l = dot(d, d);
                            if (l < a) { b = a; a = l; own = h.x; to = d; } else b = min(b, l);
                        }
                        float gap = sqrt(b) - sqrt(a), stone = smoothstep(0.05, 0.16, gap) * smoothstep(0.35, 0.55, edge + own * 0.15);
                        half3 rock = lerp(half3(0.5, 0.45, 0.38), half3(0.66, 0.6, 0.5), own);
                        albedo = lerp(albedo * 0.85, rock, stone); n = normalize(n + float3(-to.x, 0, -to.y) * 0.5 * stone); shine = 0.1 * stone;
                    }
                    ao = 1 - 0.6 * map.b * map.b;
                }
                else
                {
                    int kind = (int)round(i.kind.x); if (kind == 7) { clip(dot(n, view)); return half4(lerp(half3(0.25, 0.13, 0.02), i.color.rgb * (0.9 + _Glow * 0.08), smoothstep(0.3, 0.45, dot(n, view))), 1); }
                    albedo = i.color.rgb * i.color.rgb;
                    if (kind == 2)
                    {
                        float2 q = i.kind.yz * 2 - 1; clip(1 - dot(q, q) - 0.35 * abs(q.x * q.y) * 2);
                        leafy = true; through = 0.45; ao = 0.8 + 0.2 * n.y;
                    }
                    else if (kind == 1)
                    {
                        float2 q = abs(n.y) > 0.5 ? i.world.xz : float2(dot(i.local.xz, float2(-n.z, n.x)), i.local.y);
                        albedo *= 0.86 + 0.2 * Noise(q * 1.3) + 0.09 * Noise(q * 9); albedo = lerp(albedo, albedo * half3(0.74, 0.7, 0.56), smoothstep(0.9, 0.0, i.world.y) * 0.75 * Noise(q * 2.3 + 5));
                    }
                    else if (kind == 4 || kind == 5) albedo *= 0.86 + 0.28 * Noise(kind == 4 ? i.local.xz * 9 + i.local.y * 11 + i.color.r * 50 : float2(dot(i.local, 1) * 3, i.kind.y * 14));
                    else if (kind == 3)
                    {
                        float3 r = reflect(-view, n); float on = smoothstep(0.25, 0.6, _SbNight) * step(i.color.a, 1.01) * (i.color.a > 0.2 || i.color.a == 1);
                        albedo = 0.05; glow = lerp(Sky(r) * (0.1 + 0.3 * i.kind.z) * half3(0.7, 0.9, 1.1) + 0.02, half3(1.5, 0.82, 0.32), on);
                    }
                    if (dot(n, view) < 0 && !leafy) n = -n;
                    ao *= 0.62 + 0.38 * smoothstep(0, 0.55, i.world.y);
                }
                float4 at = TransformWorldToShadowCoord(i.world + n * 0.02); float shade = 1;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                shade = MainLightRealtimeShadow(at); shade = lerp(shade, 1, saturate(length(away) / 30 - 2));
                #endif
                float lit = dot(n, _SbSun.xyz); half3 sun = _SbSunColor.rgb * shade;
                lit = leafy || _Mode > 1.5 ? saturate(lit * 0.65 + 0.35) : saturate(lit);
                half3 ambient = lerp(_SbLow.rgb * half3(0.5, 0.46, 0.38), _SbHigh.rgb * 0.45 + _SbLow.rgb * 0.5, n.y * 0.5 + 0.5);
                half3 c = albedo * (ambient * ao + sun * lit * 1.42);
                c += albedo * sun * through * pow(saturate(dot(-view, _SbSun.xyz)), 3) * 2.5;
                c += sun * shine * pow(saturate(dot(n, normalize(view + _SbSun.xyz))), 30);
                if (_SbNight > 0.05) for (int k = 0; k < 12; k++)
                {
                    float3 to = _SbLamps[k].xyz - i.world; float d2 = dot(to, to);
                    c += albedo * half3(1, 0.6, 0.26) * _SbLamps[k].w * _SbNight * saturate(dot(n, to / sqrt(d2 + 1e-4)) * 0.7 + 0.3) * 3.2 / (0.5 + d2) * saturate(1 - d2 / 40);
                }
                c += glow + _Glow * half3(0.1, 0.09, 0.05) + _Glow * pow(1 - saturate(dot(n, view)), 2) * half3(0.3, 0.26, 0.16);
                float far = length(away); c = lerp(c, Sky(normalize(float3(-view.x, 0.02, -view.z))), 1 - exp(-pow(max(0, far - 25) / 130, 1.6)));
                return half4(c, 1);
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
            struct Varyings { float4 positionCS : SV_POSITION; float3 kind : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o; float4 c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(Place(v)), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = c; o.kind = v.kind.xyz; return o;
            }

            half4 frag (Varyings i) : SV_Target { if (i.kind.x > 1.5 && i.kind.x < 2.5) { float2 q = i.kind.yz * 2 - 1; clip(1 - dot(q, q)); } return 0; }
            ENDHLSL
        }
    }
}

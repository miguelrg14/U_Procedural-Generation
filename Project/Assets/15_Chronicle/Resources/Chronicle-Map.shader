// The sheet of an old map, painted in one pass: paper, sea with lines along the coast, and the realms washed by hand.
// Who holds what comes from two small textures, so a border moves without drawing anything again.
Shader "Hidden/ProcGen/ChronicleMap"
{
    Properties
    {
        _Field ("Coast, height, rain", 2D) = "black" {}
        _Ids ("Districts", 2D) = "white" {}
        _Palette ("Colours", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Field); SAMPLER(sampler_Field);
            TEXTURE2D(_Ids); SAMPLER(sampler_Ids);
            TEXTURE2D(_Palette); SAMPLER(sampler_Palette);
            float4 _Sheet; // x, y, width, height in map units
            float _Blend;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Cloud(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.3 + 7) * 0.3 + Noise(p * 5.1 + 3) * 0.15; }

            // Who holds the point: colour and number of the holder, before or after the change
            void Holder(float2 uv, float row, out float4 colour, out float owner)
            {
                float id = SAMPLE_TEXTURE2D_LOD(_Ids, sampler_Ids, uv, 0).r * 255.0;
                float u = (id + 0.5) / 256.0;
                float4 who = SAMPLE_TEXTURE2D_LOD(_Palette, sampler_Palette, float2(u, 2.5 / 3.0), 0);
                owner = row < 0.5 ? who.r : who.g;
                colour = SAMPLE_TEXTURE2D_LOD(_Palette, sampler_Palette, float2(u, (row + 0.5) / 3.0), 0);
            }

            float3 Paint(float3 paper, float2 uv, float2 unit, float row, float grain)
            {
                float4 colour, other; float owner, their;
                Holder(uv, row, colour, owner);
                if (owner < 0.001) return paper;
                // How near the edge of the holder's ground: two rings of eight looks
                float near = 0, edge_ = 0;
                const float2 around[8] = { float2(1, 0), float2(0.707, 0.707), float2(0, 1), float2(-0.707, 0.707), float2(-1, 0), float2(-0.707, -0.707), float2(0, -1), float2(0.707, -0.707) };
                for (int i = 0; i < 8; i++)
                {
                    Holder(uv + around[i] * unit * 1.35, row, other, their);
                    if (abs(their - owner) > 0.001 && other.a >= 0) near += 0.34;
                    Holder(uv + around[i] * unit * 0.32, row, other, their);
                    if (abs(their - owner) > 0.001) edge_ = 1;
                }
                near = saturate(near);
                float3 wash = paper * lerp(1, colour.rgb * 1.25, 0.55 * colour.a);
                float brush = 0.75 + 0.5 * grain;
                wash = lerp(wash, colour.rgb, saturate(near * 0.72 * brush) * colour.a);
                return lerp(wash, float3(0.24, 0.15, 0.1), edge_ * 0.7);
            }

            half4 frag (Varyings input) : SV_Target
            {
                float2 p = _Sheet.xy + input.uv * _Sheet.zw;
                float stain = Cloud(p * 0.055), grain = Cloud(p * 1.7), fine = Noise(p * 7);
                float3 paper = lerp(float3(0.93, 0.86, 0.69), float3(0.84, 0.73, 0.52), smoothstep(0.35, 0.8, stain));
                paper *= 0.95 + 0.07 * grain + 0.04 * fine;
                // Browned at the edges, as sheets that have been handled are
                float2 inside = min(input.uv, 1 - input.uv) * _Sheet.zw;
                float edge = min(inside.x, inside.y) + (stain - 0.5) * 5;
                paper = lerp(paper * float3(0.62, 0.48, 0.33), paper, smoothstep(-0.5, 5, edge));

                float2 wobble = (float2(Noise(p * 0.9), Noise(p * 0.9 + 31)) - 0.5) * 0.55 + (float2(Noise(p * 3.1), Noise(p * 3.1 + 11)) - 0.5) * 0.16;
                float2 uv = input.uv + wobble / _Sheet.zw;
                float4 field = SAMPLE_TEXTURE2D(_Field, sampler_Field, uv);
                float d = (field.r - 0.5) * 16.0;
                float w = max(fwidth(p.x), 0.02);
                float3 c;
                if (d < 0)
                {
                    c = lerp(paper, paper * float3(0.72, 0.84, 0.86), 0.75);
                    c *= lerp(0.93, 1.0, saturate(-d / 5));
                    float lines = 0;
                    lines = max(lines, 0.55 * saturate(1 - abs(d + 0.75) / (w * 1.3)));
                    lines = max(lines, 0.38 * saturate(1 - abs(d + 1.65) / (w * 1.2)));
                    lines = max(lines, 0.24 * saturate(1 - abs(d + 2.8) / (w * 1.1)));
                    c = lerp(c, float3(0.24, 0.30, 0.34), lines);
                }
                else
                {
                    c = paper * lerp(1.0, 0.9, saturate(field.g * 1.3));
                    c = lerp(c, c * float3(0.88, 0.97, 0.78), saturate(field.b - 0.35) * 0.55);
                    float2 unit = 1.0 / _Sheet.zw;
                    float3 now = Paint(c, uv, unit, 1, grain);
                    c = _Blend < 0.999 ? lerp(Paint(c, uv, unit, 0, grain), now, _Blend) : now;
                }
                c = lerp(c, float3(0.2, 0.13, 0.08), saturate(1.6 - abs(d) / (w * 1.1)) * 0.92);
            #ifdef UNITY_COLORSPACE_GAMMA
                return half4(c, 1);
            #else
                return half4(SRGBToLinear(saturate(c)), 1);
            #endif
            }
            ENDHLSL
        }
    }
}

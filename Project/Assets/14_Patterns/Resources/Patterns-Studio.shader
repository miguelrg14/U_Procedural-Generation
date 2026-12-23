// The studio: glazed pots, the wheel, the table, the shelf and the wall, lit by a big window on the left.
Shader "Hidden/ProcGen/Patterns-Studio"
{
    Properties { _Mode ("0 pot, 1 tile, 2 wood, 3 wall, 4 wheel", Float) = 0 _Cover ("Pattern", 2D) = "black" {} _Heat ("Just fired", Float) = 0 _Raw ("Unfired", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _Cover; float4 _Cover_TexelSize, _Base, _One, _Two, _Three, _Pots[8]; float _Mode, _Heat, _Raw, _Relief, _Top;

            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 extra : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; float2 extra : TEXCOORD3; float3 along : TEXCOORD4; };

            float Hash (float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float Noise (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }

            V Vert (A v)
            {
                V o; o.pos = UnityObjectToClipPos(v.vertex); o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.normal = UnityObjectToWorldNormal(v.normal); o.uv = v.uv; o.extra = v.extra;
                o.along = mul((float3x3)unity_ObjectToWorld, _Mode > 0.5 ? float3(1, 0, 0) : float3(-v.vertex.z, 0, v.vertex.x)); return o;
            }

            static const float3 Window = normalize(float3(-0.75, 0.62, -0.55));

            // What a shiny thing sees: a window with its frame on the left, a dimmer one on the right, and a warm room
            float3 Room (float3 d, float blur)
            {
                float3 c = lerp(float3(0.14, 0.1, 0.075), float3(0.3, 0.26, 0.22), saturate(d.y * 0.5 + 0.5));
                float3 r = normalize(cross(Window, float3(0, 1, 0))), u = cross(r, Window); float f = dot(d, Window); float2 p = float2(dot(d, r), dot(d, u)) / max(f, 0.01); float s = 0.02 + blur;
                float2 q = smoothstep(0.52 + s, 0.52 - s, abs(p)); float bars = smoothstep(0.02, 0.02 + s, abs(p.x)) * smoothstep(0.02, 0.02 + s, abs(p.y - 0.08)); c += (f > 0) * q.x * q.y * bars * float3(3.1, 3.2, 3.4);
                float3 w = normalize(float3(0.95, 0.3, -0.35)); f = dot(d, w); c += smoothstep(0.93 - blur, 0.97, f) * float3(0.75, 0.55, 0.35); return c;
            }

            // How much of the window and of the room the pots hide, from what is known about them: place, width and height
            float2 Shade (float3 p, float3 n, float skip)
            {
                float2 s = 1; [loop] for (int i = 0; i < 8; i++)
                {
                    float4 q = _Pots[i]; if (q.w <= 0 || abs(i - skip) < 0.5) continue; float r = abs(q.w) * 0.8, tall = r * 2.3; float2 to = p.xz - q.xz; float d = length(to);
                    float under = saturate(1 - abs(p.y - q.y) / (tall * 0.6)); s.y *= 1 - 0.75 * under * exp(-max(0, d - r * 0.62) / (r * 0.38));
                    // Towards the window: how close the ray goes to the axis of the pot
                    float2 l = normalize(Window.xz); float t = max(0, dot(q.xz - p.xz, l)), miss = length(p.xz + l * t - q.xz), y = p.y + Window.y / length(Window.xz) * t - q.y; float soft = 0.08 + t * 0.22;
                    if (t > 0.01) s.x *= 1 - smoothstep(r + soft, r - soft, miss) * smoothstep(tall + soft, tall - soft, y) * step(-0.05, y);
                }
                return s;
            }

            float3 Wood (float2 p, float3 a, float3 b) { float plank = floor(p.y / 0.62); p.x += plank * 3.7; float g = Noise(float2(p.x * 0.9, p.y * 13 + plank * 9)), k = Noise(float2(p.x * 3, p.y * 55)); float3 c = lerp(a, b, g * 0.65 + k * 0.35) * (0.9 + 0.2 * Hash(float2(plank, 2))); float e = abs(frac(p.y / 0.62) - 0.5); return c * (1 - 0.55 * smoothstep(0.488, 0.497, e)); }

            float4 Frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.normal); if (dot(n, v) < 0 && _Mode > 0.5) n = -n; float3 c = 1; float gloss = 0, blur = 0.3, skip = -1, dim = 1;
                if (_Mode < 1.5)
                {
                    float inside = _Mode < 0.5 ? i.extra.x : 0; if (_Mode < 0.5) skip = _Relief < 0 ? -1 : floor(_Relief);
                    float2 e = _Cover_TexelSize.xy; float3 m = tex2D(_Cover, i.uv).rgb; float2 g = float2(dot(tex2D(_Cover, i.uv + float2(e.x, 0)).rgb - tex2D(_Cover, i.uv - float2(e.x, 0)).rgb, 1), dot(tex2D(_Cover, i.uv + float2(0, e.y)).rgb - tex2D(_Cover, i.uv - float2(0, e.y)).rgb, 1));
                    float dip = 0.17 + 0.03 * sin(i.uv.x * 6.2831853 * 3) + 0.018 * sin(i.uv.x * 6.2831853 * 7 + 2), glazed = _Mode > 0.5 ? 1 : max(smoothstep(dip, dip + 0.012, i.extra.y), step(0.5, inside)); m *= 1 - smoothstep(0.05, 0.4, inside); g *= glazed * (1 - saturate(inside * 4));
                    float3 clay = float3(0.5, 0.27, 0.16) * (0.85 + 0.3 * Noise(float2(i.uv.x * 30, i.uv.y * 260)));
                    float pool = 0.86 + 0.2 * Noise(i.uv * float2(9, 14)) + 0.06 * Hash(floor(i.uv * 900)); c = _Base.rgb; c = lerp(c, _Two.rgb, m.g); c = lerp(c, _One.rgb, m.r); c = lerp(c, _Three.rgb, m.b);
                    c *= pool * (1 - 0.22 * saturate(length(g) * 1.6)); // glaze is thinner at the edges of what stands out
                    c = lerp(c, clay, 1 - glazed); float rim = smoothstep(dip + 0.05, dip + 0.012, i.extra.y) * glazed * (_Mode < 0.5); c *= 1 - 0.35 * rim;
                    float3 t = normalize(i.along), b = cross(n, t); if (b.y < 0) b = -b; n = normalize(n - (t * g.x + b * g.y) * 0.55);
                    gloss = glazed * (1 - 0.75 * _Raw); blur = 0.03 + 0.35 * _Raw; dim = lerp(1, 0.16 + 0.5 * saturate(i.extra.y / max(_Top, 0.1)), smoothstep(0.3, 1, inside)); c *= lerp(1, 0.82, _Raw);
                }
                else if (_Mode < 2.5) { c = Wood(abs(n.y) > 0.5 ? i.world.xz : i.world.xy * float2(1, 1.7), float3(0.2, 0.105, 0.055), float3(0.42, 0.25, 0.14)); gloss = 0.35; blur = 0.35; }
                else if (_Mode < 3.5) { c = float3(0.6, 0.56, 0.5) * (0.9 + 0.14 * Noise(i.world.xy * 1.3) + 0.05 * Noise(i.world.xy * 11)); }
                else { float r = length(i.uv); c = float3(0.36, 0.35, 0.34) * (0.92 + 0.1 * sin(r * 160)); gloss = 0.4; blur = 0.25; }
                float2 s = Shade(i.world, n, skip); float sun = saturate(dot(n, Window) * 0.85 + 0.15) * s.x; float3 room = lerp(float3(0.13, 0.095, 0.075), float3(0.3, 0.32, 0.36), n.y * 0.5 + 0.5) * s.y + float3(0.16, 0.1, 0.06) * saturate(dot(n, normalize(float3(0.95, 0.3, -0.35)))) * s.y;
                float3 o = c * dim * (sun * float3(1.12, 1.08, 1) + room); float f = 0.045 + 0.955 * pow(1 - saturate(dot(n, v)), 5); o += Room(reflect(-v, n), blur) * f * gloss * dim * lerp(0.45, 1, s.x) * s.y;
                if (_Mode > 2.5 && _Mode < 3.5) o *= 0.55 + 0.45 * smoothstep(5, -3, i.world.x);
                o = lerp(o, float3(1.9, 0.42, 0.07) * (0.5 + 0.7 * dot(c, 0.33)), _Heat * 0.85 * (_Mode < 0.5)); o = o * (1 + o * 0.12) / (1 + o * 0.42);
                #if UNITY_COLORSPACE_GAMMA
                o = LinearToGammaSpace(o);
                #endif
                return float4(o, 1);
            }
            ENDHLSL
        }
    }
}

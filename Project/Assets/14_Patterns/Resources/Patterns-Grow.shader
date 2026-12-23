// The three growers, as pictures that are worked out from the one before. No compute shaders, so that they run in a browser.
Shader "Hidden/ProcGen/Patterns-Grow"
{
    Properties { _MainTex ("Before", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 3.0
        #include "UnityCG.cginc"
        #define PI2 6.2831853
        sampler2D _MainTex, _Trail; float _Size, _Clock;
        float _Feed, _Kill, _Lean, _Map;
        float4 _Bands[8]; float _BandCount; float3 _Reach; // inner radius, and where the outer ring starts and ends
        float4 _Look; float _Fade, _Spread, _Rivals, _Kinds, _Born, _Side; // look, angle, turn, speed
        float4 _Brush; float _BrushKind; // where, radius, on or off

        float4 At (float2 uv) { return tex2Dlod(_MainTex, float4(frac(uv), 0, 0)); }
        float Hash (float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }

        // Gray and Scott: the same sum as Reaction.Step
        float4 React (v2f_img i) : SV_Target
        {
            float e = 1 / _Size; float2 uv = i.uv; float2 c = At(uv).xy;
            float2 side = At(uv + float2(e, 0)).xy + At(uv - float2(e, 0)).xy, tall = At(uv + float2(0, e)).xy + At(uv - float2(0, e)).xy;
            float2 corner = At(uv + e).xy + At(uv - e).xy + At(uv + float2(e, -e)).xy + At(uv + float2(-e, e)).xy;
            float2 spread = 0.2 * (side * float2(1, 1 + _Lean) + tall * float2(1, 1 - _Lean)) + 0.05 * corner - c;
            float feed = _Map > 0.5 ? lerp(0.012, 0.1, uv.y) : _Feed, kill = _Map > 0.5 ? sqrt(feed) * 0.5 - feed + lerp(-0.011, 0.008, uv.x) : _Kill, // Reaction.OnMap
                   eaten = c.x * c.y * c.y;
            return float4(saturate(c.x + spread.x - eaten + feed * (1 - c.x)), saturate(c.y + 0.5 * spread.y + eaten - (kill + feed) * c.y), 0, 1);
        }

        // Alive or not in red, and in green the memory of the last moments, which is what is seen
        float4 Ring (v2f_img i) : SV_Target
        {
            float e = 1 / _Size; float4 was = At(i.uv); float2 sum = 0, all = 0;
            [loop] for (int y = -9; y <= 9; y++) [loop] for (int x = -9; x <= 9; x++)
            {
                float d = sqrt(float(x * x + y * y)); float2 ring = float2(d > 0.5 && d <= _Reach.x, d > _Reach.y && d <= _Reach.z);
                all += ring; sum += ring * tex2Dlod(_MainTex, float4(frac(i.uv + float2(x, y) * e), 0, 0)).r;
            }
            float2 share = sum / max(all, 1); float now = was.r;
            [loop] for (int k = 0; k < 8; k++) { float v = _Bands[k].x > 0.5 ? share.y : share.x; if (k < _BandCount && v >= _Bands[k].y && v <= _Bands[k].z) now = _Bands[k].w; }
            return float4(now, lerp(was.g, now, 0.12), 0, 1);
        }

        float Smell (float kind, float2 at, float way)
        {
            float3 t = tex2Dlod(_Trail, float4(frac(at + float2(cos(way), sin(way)) * _Look.x / _Size), 0, 0)).rgb;
            float3 own = float3(kind < 0.5, abs(kind - 1) < 0.5, kind > 1.5); return dot(t, own - _Rivals * (1 - own));
        }

        // A walker for each point of this picture: place, heading and kind
        float4 Walk (v2f_img i) : SV_Target
        {
            float2 id = floor(i.uv * _Side); float kind = fmod(id.x + id.y * _Side, _Kinds);
            if (_Born > 0.5) return float4(Hash(id + _Clock), Hash(id.yx + _Clock + 31.7), Hash(id + _Clock + 71.3) * PI2, kind);
            float4 a = tex2Dlod(_MainTex, float4(i.uv, 0, 0)); float m = Smell(kind, a.xy, a.z), l = Smell(kind, a.xy, a.z + _Look.y), r = Smell(kind, a.xy, a.z - _Look.y);
            float luck = Hash(id + frac(_Clock * 0.317) * 97) < 0.5 ? 1 : -1; a.z += m >= l && m >= r ? 0 : (m < l && m < r ? luck : l > r ? 1 : -1) * _Look.z; a.z = frac(a.z / PI2) * PI2;
            return float4(frac(a.xy + float2(cos(a.z), sin(a.z)) * _Look.w / _Size), a.z, kind);
        }

        struct Dot { float4 pos : SV_POSITION; float kind : TEXCOORD0; float size : PSIZE; };
        Dot DropVert (float4 vertex : POSITION)
        {
            Dot o; float4 a = tex2Dlod(_MainTex, float4(vertex.xy, 0, 0)); o.pos = float4((floor(a.xy * _Size) + 0.5) / _Size * 2 - 1, 0.5, 1); o.kind = a.w; o.size = 1;
            #if UNITY_UV_STARTS_AT_TOP
            o.pos.y = -o.pos.y;
            #endif
            return o;
        }
        float4 DropFrag (Dot i) : SV_Target { return float4(i.kind < 0.5, abs(i.kind - 1) < 0.5, i.kind > 1.5, 0); }

        float4 Wear (v2f_img i) : SV_Target
        {
            float e = 1 / _Size; float4 s = 0; [loop] for (int y = -1; y <= 1; y++) [loop] for (int x = -1; x <= 1; x++) s += At(i.uv + float2(x, y) * e);
            return lerp(At(i.uv), s / 9, _Spread) * (1 - _Fade);
        }

        float4 Paint (v2f_img i) : SV_Target
        {
            float4 c = At(i.uv); float2 d = abs(i.uv - _Brush.xy); d = min(d, 1 - d); if (length(d) > _Brush.z) return c; bool on = _Brush.w > 0.5;
            if (_BrushKind < 0.5) return on ? float4(0.5, 0.5, 0, 1) : float4(1, 0, 0, 1);
            if (_BrushKind < 1.5) return on ? float4(Hash(floor(i.uv * _Size) + _Clock) < 0.6, c.g, 0, 1) : 0;
            return on ? c + float4(1.2, 0, 0, 0) : 0;
        }

        // What the glaze reads: how much of each of the three colours there is
        float4 Cover (v2f_img i) : SV_Target
        {
            if (_BrushKind < 0.5) { float b = At(i.uv).y; float h = smoothstep(0.1, 0.27, b); return float4(h, smoothstep(0.015, 0.09, b) * (1 - h), smoothstep(0.3, 0.42, b), 1); }
            if (_BrushKind < 1.5)
            {
                float e = 1 / _Size; float2 s = 0; float w = 0; [loop] for (int y = -1; y <= 1; y++) [loop] for (int x = -1; x <= 1; x++) { float k = 1.0 / (1 + x * x + y * y); s += At(i.uv + float2(x, y) * e).rg * k; w += k; } s /= w;
                float moving = saturate(abs(s.x - s.y) * 1.6); return float4(smoothstep(0.25, 0.75, lerp(s.x, s.y, 0.7)), moving * moving, 0, 1);
            }
            float3 t = 1 - exp(-At(i.uv).rgb * 0.22); return float4(smoothstep(0.08, 0.75, t), 1);
        }
        ENDHLSL

        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment React
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Ring
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Walk
            ENDHLSL }
        Pass { Blend One One
            HLSLPROGRAM
            #pragma vertex DropVert
            #pragma fragment DropFrag
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Wear
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Paint
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Cover
            ENDHLSL }
    }
}

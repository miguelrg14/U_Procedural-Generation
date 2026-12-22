// The dungeon: the light of the torches is already in the mesh, and the lantern of whoever walks is added here. Each
// vertex knows its room or corridor, so what has not been seen yet can be left out.
Shader "Hidden/ProcGen/Dungeon"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Walker ("Lantern: place and reach", Vector) = (0, 1, 0, 0)
        _WalkerColor ("Lantern", Color) = (1, 0.8, 0.55, 1)
        _Shift ("Where the tiles start", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _Seen ("What has been seen", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _WalkerColor;
            float4 _Walker, _Shift;
            CBUFFER_END
            TEXTURE2D(_Seen);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;      // what it is made of
                float4 light : TEXCOORD0; // torches, and the number of its room
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 light : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float seen = SAMPLE_TEXTURE2D_LOD(_Seen, sampler_PointClamp, float2((input.light.w + 0.5) / 256, 0.5), 0).r;
                // Every room flickers at its own pace
                float t = _Time.y * 7 + input.light.w * 13.7;
                output.light = input.light.rgb * (1 + 0.07 * sin(t) * sin(t * 1.7 + 1.3));
                output.color = half4(input.color.rgb * _Tint.rgb, seen);
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                clip(input.color.a - 0.004);
                float3 to = _Walker.xyz - input.positionWS;
                float away = length(to), facing = saturate(dot(normalize(input.normalWS), to / max(away, 0.01)) * 0.7 + 0.3);
                half3 lantern = _WalkerColor.rgb * facing * pow(saturate(1 - away / max(_Walker.w, 0.01)), 2);
                // Joints between the tiles, that fade out before they are thinner than a pixel
                float2 uv = input.positionWS.xz + _Shift.xy, wide = fwidth(uv), edge = abs(frac(uv + 0.5) - 0.5);
                float2 joints = (1 - smoothstep(0.02, 0.02 + max(wide, 0.02), edge)) * saturate(1.3 - wide * 6);
                bool floorTile = abs(input.positionWS.y) < 0.005 && input.normalWS.y > 0.9;
                half3 color = input.color.rgb * (input.light + lantern) * input.color.a;
                if (floorTile) color *= 1 - 0.6 * max(joints.x, joints.y);
                // Highlights roll off instead of being cut
                return half4(color / (1 + max(max(color.r, color.g), color.b) * 0.35), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}

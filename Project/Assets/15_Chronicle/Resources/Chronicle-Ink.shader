// Ink on the old map: colours of the vertices, written as they look on screen, with the grain of the paper showing through.
Shader "Hidden/ProcGen/ChronicleInk"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 at : TEXCOORD0; };

            Varyings vert (Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.at = TransformObjectToWorld(input.positionOS.xyz).xy;
                return o;
            }

            half4 frag (Varyings input) : SV_Target
            {
                float2 p = floor(input.at * 6.0);
                float grain = frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
                half4 c = input.color;
                c.rgb *= 0.94 + 0.11 * grain;
            #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = SRGBToLinear(saturate(c.rgb));
            #endif
                return c;
            }
            ENDHLSL
        }
    }
}

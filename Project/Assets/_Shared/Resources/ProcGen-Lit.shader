// Vertex-coloured mesh lit by one directional light and a soft ambient. Back faces are drawn too, in a dull
// red, so holes and wrongly wound triangles show at a glance.
Shader "Hidden/ProcGen/Lit"
{
    Properties
    {
        _LightDirection ("Light direction", Vector) = (0.4, 0.8, -0.45, 0)
        _BackColor ("Back face colour", Color) = (0.45, 0.12, 0.1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _LightDirection;
            half4 _BackColor;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; half4 color : COLOR; };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            half4 frag (Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float3 l = normalize(_LightDirection.xyz);
                float diffuse = saturate(dot(n, l));
                // A little light from below so the shadowed side keeps its shape
                float fill = saturate(-n.y) * 0.15;
                half3 albedo = front ? input.color.rgb : _BackColor.rgb;
                return half4(albedo * (0.22 + 0.78 * diffuse + fill), 1);
            }
            ENDHLSL
        }
    }
}

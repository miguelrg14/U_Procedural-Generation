// Draws the triangles the terraform compute shader appended: one instance per triangle, three vertices each.
// Coloured by height above the planet's base radius and by slope: sand, grass, rock, snow, and dark stone below.
Shader "Hidden/ProcGen/TerraformSurface"
{
    Properties
    {
        _LightDirection ("Light direction", Vector) = (0.5, 0.7, -0.5, 0)
        _BaseRadius ("Base radius", Float) = 0.6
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
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Vertex { float3 position; float3 normal; };
            struct Triangle { Vertex a; Vertex b; Vertex c; };
            StructuredBuffer<Triangle> _Triangles;

            float4 _LightDirection;
            float _BaseRadius;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert (uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Triangle tri = _Triangles[instanceID];
                // HLSL has no ternary on structs
                Vertex v = tri.c;
                if (vertexID == 0) v = tri.a;
                else if (vertexID == 1) v = tri.b;
                Varyings output;
                output.positionWS = v.position;
                output.positionCS = TransformWorldToHClip(v.position);
                output.normalWS = v.normal;
                return output;
            }

            half4 frag (Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float3 up = normalize(input.positionWS);
                float height = length(input.positionWS) - _BaseRadius;
                float flat = saturate(dot(n, up));

                half3 sand = half3(0.82, 0.74, 0.52);
                half3 grass = half3(0.33, 0.52, 0.25);
                half3 rock = half3(0.45, 0.41, 0.38);
                half3 snow = half3(0.93, 0.95, 0.98);
                half3 deep = half3(0.30, 0.24, 0.22);

                half3 color = lerp(sand, grass, smoothstep(-0.045, -0.03, height));
                color = lerp(color, snow, smoothstep(0.045, 0.06, height));
                color = lerp(color, deep, smoothstep(-0.07, -0.11, height));
                color = lerp(rock, color, smoothstep(0.55, 0.8, flat));
                if (!front) color = half3(0.45, 0.12, 0.1);

                float diffuse = saturate(dot(n, normalize(_LightDirection.xyz)));
                return half4(color * (0.12 + 0.88 * diffuse), 1);
            }
            ENDHLSL
        }
    }
}

// Business Empire - Greybox grid shader (URP)
// Draws a 1 m world-space grid on any object, whatever its size or scale,
// so greybox blocks always show true real-world scale.
Shader "BusinessEmpire/GreyboxGrid"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.62, 0.62, 0.62, 1)
        _LineColor ("Line Color", Color) = (0.38, 0.38, 0.38, 1)
        _CellSize ("Cell Size (m)", Float) = 1
        _LineWidth ("Line Width (cells)", Range(0, 0.2)) = 0.03
        _CheckerStrength ("Checker Strength", Range(0, 0.5)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _LineColor;
                float _CellSize;
                float _LineWidth;
                float _CheckerStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert (Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 an = abs(n);

                // Pick the projection plane from the dominant normal axis.
                float2 uv;
                if (an.y >= an.x && an.y >= an.z)      uv = i.positionWS.xz;
                else if (an.x >= an.z)                 uv = i.positionWS.zy;
                else                                   uv = i.positionWS.xy;
                uv /= max(_CellSize, 0.001);

                // Anti-aliased grid lines.
                float2 distToLine = 0.5 - abs(frac(uv) - 0.5);
                float2 aa = fwidth(uv);
                float2 g = 1.0 - smoothstep(_LineWidth * 0.5, _LineWidth * 0.5 + aa, distToLine);
                float gridLine = max(g.x, g.y);

                // Subtle checker so distance and movement are easy to read.
                float2 cell = floor(uv);
                float checker = fmod(abs(cell.x + cell.y), 2.0);

                half3 albedo = _BaseColor.rgb * (1.0 - _CheckerStrength * checker);
                albedo = lerp(albedo, _LineColor.rgb, gridLine);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(n, mainLight.direction));
                half3 lighting = mainLight.color * ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation
                               + SampleSH(n);

                return half4(albedo * lighting, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }

    FallBack "Universal Render Pipeline/Lit"
}

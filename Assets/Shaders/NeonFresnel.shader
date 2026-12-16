Shader "Custom/NeonFresnel"
{
    Properties
    {
        _Color("Color", Color) = (1, 1, 1, 1)
        _RimColor("Rim Color", Color) = (0.7, 0.95, 1, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        _RimIntensity("Rim Intensity", Float) = 1.2
        _EmissionIntensity("Emission Intensity", Float) = 0.6
        _Smoothness("Smoothness", Range(0, 1)) = 0.35
        _Metallic("Metallic", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXVAR0;
                float3 normalWS : TEXVAR1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float _EmissionIntensity;
                float _Smoothness;
                float _Metallic;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(mul(IN.normalOS, (float3x3)UNITY_MATRIX_I_M));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetCameraPositionWS() - IN.positionWS);

                Light mainLight = GetMainLight();
                float3 L = mainLight.direction;
                float3 albedo = _Color.rgb;

                float NdotL = saturate(dot(N, L));
                float3 diffuse = albedo * mainLight.color * NdotL;

                float3 ambient = SampleSH(N) * albedo;

                float shininess = 8.0 + _Smoothness * 120.0;
                float3 H = normalize(L + V);
                float3 F0 = lerp(0.04, albedo, _Metallic);
                float specTerm = pow(saturate(dot(N, H)), shininess) * NdotL;
                float3 specular = F0 * specTerm * mainLight.color * (0.25 + _Smoothness);

                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float3 emission = albedo * _EmissionIntensity
                    + _RimColor.rgb * fresnel * _RimIntensity;

                float3 col = ambient + diffuse + specular + emission;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}

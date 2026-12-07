Shader "KhiVanChiTu/VFX/XianxiaEnergyStream"
{
    Properties
    {
        _MainTex ("Pattern / Mask Texture", 2D) = "white" {}
        [HDR] _MainColor ("Primary Energy HDR", Color) = (0.35, 1.45, 1.15, 0.90)
        [HDR] _RimColor ("Rim / Core Highlight HDR", Color) = (2.0, 1.85, 1.10, 1.0)
        _FresnelPower ("Fresnel Rim Power", Range(0.5, 6.0)) = 2.2
        _ScrollX ("UV Scroll X", Float) = 0.0
        _ScrollY ("UV Scroll Y", Float) = -1.6
        _VerticalFade ("Vertical Top/Bottom Soft Fade", Range(0.0, 1.0)) = 1.0
        _Dissolve ("Dissolve Progress", Range(0.0, 1.0)) = 0.0
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "EnergyForward"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float4 color      : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _MainColor;
                half4 _RimColor;
                half _FresnelPower;
                half _ScrollX;
                half _ScrollY;
                half _VerticalFade;
                half _Dissolve;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 scrolledUv = IN.uv + float2(_ScrollX, _ScrollY) * _Time.y;
                half4 texSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledUv);

                // Flowing harmonic ribbons so even default white texture renders silky energy strands!
                half wave1 = sin(scrolledUv.y * 12.56 + scrolledUv.x * 6.28) * 0.5 + 0.5;
                half wave2 = sin(scrolledUv.y * 25.12 - _Time.y * 4.2 + IN.uv.x * 9.42) * 0.5 + 0.5;
                half strand = saturate(0.48 + wave1 * 0.34 + wave2 * 0.26) * texSample.r * texSample.a;

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                half ndotv = abs(dot(N, V));
                half fresnel = pow(saturate(1.0 - ndotv), _FresnelPower);
                half centerSoft = smoothstep(0.0, 0.35, ndotv);

                half vFade = lerp(1.0, smoothstep(0.0, 0.16, IN.uv.y) * (1.0 - smoothstep(0.68, 1.0, IN.uv.y)), _VerticalFade);
                half dissolveMask = smoothstep(_Dissolve, _Dissolve + 0.22, strand + fresnel * 0.35);

                half alpha = saturate((strand * 0.72 + fresnel * 0.68) * vFade * dissolveMask * _MainColor.a * IN.color.a);
                half3 col = lerp(_MainColor.rgb, _RimColor.rgb, saturate(fresnel * 0.85 + centerSoft * wave2 * 0.35));
                col *= IN.color.rgb;

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}

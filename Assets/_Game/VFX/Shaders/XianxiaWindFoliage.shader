Shader "KhiVanChiTu/Environment/XianxiaWindFoliage"
{
    Properties
    {
        _BaseMap ("Foliage Texture", 2D) = "white" {}
        _BaseColor ("Sunlit Top Color", Color) = (0.48, 0.84, 0.42, 1.0)
        _RootColor ("Grounded Base Tint", Color) = (0.20, 0.48, 0.26, 1.0)
        _WindSpeed ("Wind Speed", Range(0.0, 5.0)) = 1.85
        _WindStrength ("Wind Sway Amplitude", Range(0.0, 0.5)) = 0.11
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
        }

        Pass
        {
            Name "WindFoliageForward"
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   height01   : TEXCOORD1;
                half   sunTerm    : TEXCOORD2;
                float  fogCoord   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _RootColor;
                half _WindSpeed;
                half _WindStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                half tipMask = saturate(IN.positionOS.y * 1.45 + IN.uv.y * 0.35);
                float phase = _Time.y * _WindSpeed + posWS.x * 0.65 + posWS.z * 0.52;
                posWS.x += sin(phase) * _WindStrength * tipMask * tipMask;
                posWS.z += cos(phase * 0.83) * (_WindStrength * 0.55) * tipMask * tipMask;

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.height01 = tipMask;

                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.sunTerm = saturate(dot(nWS, normalize(float3(0.35, 0.88, -0.32))) * 0.5 + 0.5);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 grad = lerp(_RootColor.rgb, _BaseColor.rgb, saturate(IN.height01 * 0.85 + IN.sunTerm * 0.25));
                half3 col = tex.rgb * grad * lerp(0.88, 1.14, IN.sunTerm);
                col *= unity_AmbientSky.rgb * 0.45 + 0.68;
                col = MixFog(col, IN.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}

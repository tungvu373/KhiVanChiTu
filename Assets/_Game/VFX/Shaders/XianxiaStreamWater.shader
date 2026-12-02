Shader "KhiVanChiTu/Environment/XianxiaStreamWater"
{
    Properties
    {
        _ShallowColor ("Shallow Jade Water", Color) = (0.30, 0.86, 0.78, 0.82)
        _DeepColor ("Deep Stream Center", Color) = (0.12, 0.54, 0.62, 0.90)
        [HDR] _SparkleColor ("Sunlit Ripple Glint", Color) = (1.45, 1.42, 1.25, 1.0)
        _FlowSpeed ("Stream Flow Speed", Range(0.1, 3.0)) = 0.85
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
        }

        Pass
        {
            Name "StreamWaterForward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  fogCoord   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SparkleColor;
                half _FlowSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.x = across stream bank (0..1), uv.y = along stream flow
                half bankDist = 1.0 - abs(IN.uv.x * 2.0 - 1.0);
                half bankSoft = smoothstep(0.0, 0.18, bankDist);

                float t = _Time.y * _FlowSpeed;
                half r1 = sin(IN.uv.y * 22.0 - t * 3.4 + sin(IN.uv.x * 9.0) * 1.4) * 0.5 + 0.5;
                half r2 = sin(IN.uv.y * 37.0 - t * 5.1 - cos(IN.uv.x * 13.0) * 1.2) * 0.5 + 0.5;
                half caustic = pow(saturate(r1 * r2 * 1.35), 3.0);
                half shoreFoam = (1.0 - smoothstep(0.08, 0.24, bankDist)) * bankSoft * (0.55 + 0.45 * r1);

                half3 baseCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.15, 0.85, bankDist));
                half3 col = baseCol + _SparkleColor.rgb * (caustic * 0.55 + shoreFoam * 0.45);
                col *= unity_AmbientSky.rgb * 0.50 + 0.62;
                col = MixFog(col, IN.fogCoord);

                half alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, bankDist) * bankSoft + shoreFoam * 0.25);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}

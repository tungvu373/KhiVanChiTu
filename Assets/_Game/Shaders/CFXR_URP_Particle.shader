Shader "KhiVanChiTu/VFX/CFXR_URP_Particle"
{
    Properties
    {
        _BaseMap ("Particle Texture", 2D) = "white" {}
        [HDR] _BaseColor ("Tint Color", Color) = (1,1,1,1)
        _Intensity ("Color Boost", Range(0.5, 4.0)) = 1.65
        _ProcMode ("Procedural Mode (0=Tex,1=Glow,2=Ring)", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Pass
        {
            Name "CFXR_URP_Cartoon"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Intensity;
                half _ProcMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color * _BaseColor;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_ProcMode > 1.5h)
                {
                    half dist = length(IN.uv - half2(0.5h, 0.5h)) * 2.0h;
                    half ring = exp(-pow((dist - 0.78h) * 8.0h, 2.0h)) * saturate(1.0h - smoothstep(0.92h, 1.0h, dist));
                    half alpha = saturate(ring * IN.color.a);
                    return half4(IN.color.rgb * _Intensity, alpha);
                }
                if (_ProcMode > 0.5h)
                {
                    half dist = length(IN.uv - half2(0.5h, 0.5h)) * 2.0h;
                    half radialSoft = saturate(1.0h - smoothstep(0.0h, 1.0h, dist));
                    half alpha = saturate(radialSoft * radialSoft * IN.color.a * 0.72h);
                    return half4(IN.color.rgb * _Intensity, alpha);
                }

                // Flipbook-safe black-to-alpha masking (no UV center clip!):
                // Pure black pixels (0,0,0) -> alpha=0 (zero black squares), bright cartoon shapes -> crisp high-contrast Alpha Blend!
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half maxCh = max(tex.r, max(tex.g, tex.b));
                half mask = saturate(smoothstep(0.06h, 0.45h, maxCh) * tex.a);
                half alpha = saturate(mask * IN.color.a);
                half3 rgb = tex.rgb * IN.color.rgb * _Intensity;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}

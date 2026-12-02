Shader "KhiVanChiTu/VFX/XianxiaSlashArc"
{
    Properties
    {
        _MainTex ("Noise / Streak Map", 2D) = "white" {}
        [HDR] _CoreColor ("Core Blade HDR", Color) = (2.2, 2.1, 1.8, 1.0)
        [HDR] _EdgeColor ("Elemental Edge HDR", Color) = (0.25, 1.35, 1.05, 1.0)
        _Progress ("Slash Progress (0..1)", Range(0, 1)) = 0.35
        _ArcLength ("Visible Arc Span", Range(0.15, 1.0)) = 0.72
        _ErodeStrength ("Noise Erosion", Range(0.0, 1.0)) = 0.45
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashForward"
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
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CoreColor;
                half4 _EdgeColor;
                half _Progress;
                half _ArcLength;
                half _ErodeStrength;
            CBUFFER_END

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = Hash21(i);
                half b = Hash21(i + float2(1.0, 0.0));
                half c = Hash21(i + float2(0.0, 1.0));
                half d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.x: 0 = trailing tail, 1 = leading sharp sword tip
                // uv.y: 0 = inner concave fade, 1 = outer convex razor edge
                float2 uv = IN.uv;

                half head = saturate(_Progress * 1.35 + 0.15);
                half tail = saturate((_Progress - _ArcLength * 0.55) * 1.45);

                half headMask = 1.0 - smoothstep(head - 0.08, head + 0.06, uv.x);
                half tailMask = smoothstep(tail - 0.05, tail + 0.32, uv.x);
                half arcMask = headMask * tailMask;

                // Dual-octave flowing qi turbulence along the arc
                float2 flowUv = float2(uv.x * 7.5 - _Progress * 5.0, uv.y * 4.5);
                half n1 = ValueNoise(flowUv);
                half n2 = ValueNoise(flowUv * 2.1 + 3.7);
                half noise = n1 * 0.65 + n2 * 0.35;

                // Soft inner feather + sharp glowing outer crescent rim (zero hard box edges!)
                half radialInner = smoothstep(0.02, 0.42, uv.y);
                half radialOuter = 1.0 - smoothstep(0.90, 1.00, uv.y);
                half bladeRim = smoothstep(0.60, 0.90, uv.y) * radialOuter;

                half erodeThreshold = lerp(0.0, 0.72, _Progress * _ErodeStrength) * (1.0 - bladeRim * 0.65);
                half eroded = smoothstep(erodeThreshold, erodeThreshold + 0.25, noise * arcMask + bladeRim * 0.45);

                half alpha = saturate(arcMask * radialInner * radialOuter * eroded * IN.color.a);
                half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, saturate(bladeRim * 1.15 + pow(arcMask, 3.0) * 0.35));
                col *= IN.color.rgb;

                return half4(col * (1.0 + bladeRim * 0.65), alpha);
            }
            ENDHLSL
        }
    }
}

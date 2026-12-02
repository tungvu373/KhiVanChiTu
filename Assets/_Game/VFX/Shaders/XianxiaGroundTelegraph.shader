Shader "KhiVanChiTu/VFX/XianxiaGroundTelegraph"
{
    Properties
    {
        [HDR] _BorderColor ("Warning Border HDR", Color) = (2.1, 0.32, 0.18, 0.95)
        [HDR] _FillColor ("Sweep Fill Color", Color) = (1.35, 0.22, 0.12, 0.45)
        _FillProgress ("Charge Progress (0..1)", Range(0, 1)) = 0.5
        _ShapeMode ("Shape (0=Circle, 1=LineBox, 2=ExpandingWave, 3=CrackAftermath)", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundTelegraphForward"
            Blend SrcAlpha OneMinusSrcAlpha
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BorderColor;
                half4 _FillColor;
                half _FillProgress;
                half _ShapeMode;
            CBUFFER_END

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
                float2 p = IN.uv * 2.0 - 1.0;
                half prog = saturate(_FillProgress);
                half pulse = 0.85 + 0.15 * sin(_Time.y * 14.0);

                if (_ShapeMode < 0.5)
                {
                    // 0: Circle Slam Telegraph (crisp outer ring + expanding inner charge disc)
                    float r = length(p);
                    if (r > 0.99) return half4(0, 0, 0, 0);
                    half outerRim = (1.0 - smoothstep(0.94, 0.98, r)) * smoothstep(0.89, 0.935, r);
                    half innerCharge = (1.0 - smoothstep(max(0.0, prog - 0.03), prog + 0.02, r)) * (0.35 + 0.55 * r);
                    half chargeEdge = (1.0 - smoothstep(0.0, 0.032, abs(r - prog))) * step(0.02, prog);
                    half baseTint = (1.0 - smoothstep(0.85, 0.95, r)) * 0.18;

                    half alpha = saturate(max(outerRim * 0.92, innerCharge * 0.55 + chargeEdge * 0.85 + baseTint)) * IN.color.a;
                    half3 col = lerp(_FillColor.rgb, _BorderColor.rgb * pulse, saturate(outerRim + chargeEdge));
                    return half4(col, alpha);
                }
                else if (_ShapeMode < 1.5)
                {
                    // 1: Directional Line / Wave Slash Telegraph (sweeps from y=-1 boss side to y=+1 target end)
                    float ax = abs(p.x);
                    float ay = abs(p.y);
                    if (ax > 0.98 || ay > 0.98) return half4(0, 0, 0, 0);
                    float uLen = IN.uv.y; // 0..1 forward
                    half borderX = smoothstep(0.86, 0.94, ax) * (1.0 - smoothstep(0.94, 0.98, ax));
                    half borderY = smoothstep(0.91, 0.96, ay) * (1.0 - smoothstep(0.96, 0.98, ay));
                    half border = max(borderX, borderY);
                    half sweep = (1.0 - smoothstep(max(0.0, prog - 0.04), prog + 0.03, uLen)) * 0.52;
                    half chevron = step(0.65, frac(uLen * 5.0 - _Time.y * 2.6)) * (1.0 - ax * 0.7) * 0.24;

                    half alpha = saturate(max(border * 0.90, sweep + chevron + 0.14)) * IN.color.a;
                    half3 col = lerp(_FillColor.rgb, _BorderColor.rgb * pulse, saturate(border + chevron));
                    return half4(col, alpha);
                }
                else if (_ShapeMode < 2.5)
                {
                    // 2: Arena-Wide Expanding Shockwave Ring (dodgeable via Khinh Cong i-frames!)
                    float r = length(p);
                    if (r > 0.99) return half4(0, 0, 0, 0);
                    half outerGuide = (1.0 - smoothstep(0.95, 0.98, r)) * smoothstep(0.92, 0.95, r) * 0.55;
                    half waveBand = exp(-pow((r - prog) / 0.055, 2.0));
                    half wake = (1.0 - smoothstep(max(0.0, prog - 0.18), prog + 0.01, r)) * smoothstep(max(0.0, prog - 0.30), max(0.01, prog - 0.08), r) * 0.30;
                    half alpha = saturate(max(outerGuide, waveBand * 0.92 + wake)) * IN.color.a;
                    half3 col = lerp(_FillColor.rgb, _BorderColor.rgb * 1.25, saturate(waveBand));
                    return half4(col, alpha);
                }
                else
                {
                    // 3: Glowing Ground Fissure / Starburst Cracks Aftermath
                    float r = length(p);
                    if (r > 0.96) return half4(0, 0, 0, 0);
                    float ang = atan2(p.y, p.x);
                    float spokes = abs(sin(ang * 5.0 + sin(r * 9.0) * 1.35));
                    half crackW = max(0.02, 0.14 * (1.0 - r * 0.65));
                    half crack = (1.0 - smoothstep(0.015, crackW, spokes)) * (1.0 - smoothstep(0.15, 0.94, r));
                    half crater = exp(-r * r * 14.0) * 0.85;
                    half fade = 1.0 - prog;
                    half alpha = saturate((crack * 0.92 + crater) * fade) * IN.color.a;
                    half3 col = lerp(_FillColor.rgb, _BorderColor.rgb * 1.4, saturate(crack + crater * 0.5));
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
}

Shader "KhiVanChiTu/VFX/XianxiaSoftParticle"
{
    Properties
    {
        _MainTex ("Particle Sprite", 2D) = "white" {}
        [HDR] _TintColor ("HDR Tint", Color) = (1.35, 1.35, 1.35, 1.0)
        _ShapeType ("Analytical SDF (0=Orb, 1=SpindleStreak, 2=Star4, 3=SoftRing)", Float) = 0
        _DstBlendMode ("Dst Blend (1=Additive, 10=AlphaBlend)", Float) = 1
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SoftParticleForward"
            Blend SrcAlpha [_DstBlendMode]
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
                half4 _TintColor;
                half _ShapeType;
                half _DstBlendMode;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Guaranteed zero-square-border SDF evaluation directly in fragment shader!
                float2 p = IN.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 0.99) return half4(0, 0, 0, 0);

                half sdfAlpha = 0.0;
                half coreHot = 0.0;

                if (_ShapeType < 0.5)
                {
                    // 0: Ethereal Soft Halo + Bright Core Orb (fake HDR bloom halo built-in!)
                    half outerHalo = exp(-r2 * 4.2) * (1.0 - smoothstep(0.65, 0.98, r2));
                    coreHot = exp(-r2 * 16.0);
                    sdfAlpha = saturate(outerHalo * 0.78 + coreHot * 0.65);
                }
                else if (_ShapeType < 1.5)
                {
                    // 1: Razor Spindle Blade Streak
                    float ax = abs(p.x);
                    float ay = abs(p.y);
                    float taper = max(0.035, (1.0 - ax * ax) * 0.42);
                    float d = ay / taper;
                    sdfAlpha = (d < 1.0 && ax < 0.98) ? pow(1.0 - d, 2.2) * pow(1.0 - ax, 1.15) : 0.0;
                    coreHot = (d < 0.45 && ax < 0.85) ? (1.0 - d / 0.45) : 0.0;
                }
                else if (_ShapeType < 2.5)
                {
                    // 2: Crisp 4-Point Xianxia Glint Star + Halo
                    float ax = abs(p.x);
                    float ay = abs(p.y);
                    half rayX = exp(-ay * 11.0) * pow(saturate(1.0 - ax), 1.6);
                    half rayY = exp(-ax * 11.0) * pow(saturate(1.0 - ay), 1.6);
                    half halo = exp(-r2 * 5.5) * 0.45;
                    coreHot = exp(-r2 * 22.0);
                    sdfAlpha = saturate(max(rayX, rayY) + halo + coreHot) * (1.0 - smoothstep(0.75, 0.98, r2));
                }
                else
                {
                    // 3: Feathered Qi Shockwave Ring
                    float dist = sqrt(r2);
                    float ringDist = abs(dist - 0.76) / 0.11;
                    sdfAlpha = exp(-ringDist * ringDist) * (1.0 - smoothstep(0.84, 0.98, dist));
                    coreHot = exp(-ringDist * ringDist * 3.5) * 0.65;
                }

                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half alpha = saturate(sdfAlpha * texCol.a * _TintColor.a * IN.color.a);
                half3 rgb = lerp(IN.color.rgb * _TintColor.rgb * texCol.rgb, half3(1.0, 0.99, 0.94) * 1.45, coreHot * 0.55);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}

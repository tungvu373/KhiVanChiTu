Shader "KhiVanChiTu/VFX/URP_GoldenGatePortal"
{
    Properties
    {
        [HDR] _CoreColor ("Core Gold Color", Color) = (1.45, 1.12, 0.34, 1)
        [HDR] _OuterColor ("Outer Rune Color", Color) = (0.98, 0.64, 0.10, 1)
        _DrawProgress ("Stroke Draw Progress", Range(0, 1)) = 1.0
        _PulseWave ("Outward Light Wave", Range(0, 1)) = 0.0
        _Alpha ("Master Alpha", Range(0, 1)) = 1.0
        _SpinSpeed ("Counter Spin Speed", Float) = 1.65
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 150

        Pass
        {
            Name "GoldenGatePortal"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _OuterColor;
                half  _DrawProgress;
                half  _PulseWave;
                half  _Alpha;
                half  _SpinSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half RingBand(half r, half center, half width)
            {
                return saturate(1.0h - abs(r - center) / max(0.004h, width));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 p = IN.uv * 2.0 - 1.0;
                half r = (half)length(p);
                if (r > 1.0h) discard;

                float angle = atan2(p.y, p.x); // -PI..PI
                half ang01 = (half)((angle + 3.14159265) / 6.2831853);

                // 1. Progressive calligraphic stroke reveal (vẽ dần từng nét vòng phép!)
                half drawEdge = smoothstep(_DrawProgress + 0.04h, _DrawProgress - 0.04h, ang01);
                half drawHeadGlow = saturate(1.0h - abs(ang01 - _DrawProgress) / 0.06h) * step(0.02h, _DrawProgress) * step(_DrawProgress, 0.99h);

                // 2. Two counter-rotating ornate geometric rune layers!
                float t = _Time.y * _SpinSpeed;
                float angOuter = angle + t * 1.15;
                float angInner = angle - t * 1.65;

                // Outer ornate ring + 12 celestial rune notches (clockwise)
                half outerRim = RingBand(r, 0.88h, 0.055h) + RingBand(r, 0.77h, 0.025h) * 0.85h;
                half outerRunes = RingBand(r, 0.825h, 0.052h) * (half)smoothstep(0.15, 0.85, sin(angOuter * 12.0) * 0.5 + 0.5);
                half outerStars = RingBand(r, 0.93h, 0.032h) * (half)smoothstep(0.55, 0.95, cos(angOuter * 6.0));

                // Inner hexagram / lotus rune ring (counter-clockwise!)
                half innerRim = RingBand(r, 0.56h, 0.040h) + RingBand(r, 0.43h, 0.022h) * 0.75h;
                half innerRunes = RingBand(r, 0.495h, 0.055h) * (half)smoothstep(0.20, 0.85, sin(angInner * 8.0) * 0.5 + 0.5);
                // 6-pointed sacred star spokes inside the inner circle
                half hexStar = saturate(1.0h - abs(r - (0.36h + 0.14h * (half)abs(cos(angInner * 3.0)))) / 0.026h);

                // Deep amber-bronze vortex disc behind the golden runes so portals pop sharply against sunlit maps!
                half backdropDisc = smoothstep(0.96h, 0.74h, r) * 0.62h * saturate(_DrawProgress * 1.4h);
                half coreGlow = exp(-r * r * 6.0h) * 0.92h;

                // 3. Expanding light wave running from center outward!
                half wavePos = frac(_Time.y * 1.35 + _PulseWave);
                half outwardWave = RingBand(r, wavePos * 0.95h, 0.085h) * (1.0h - wavePos * 0.45h) * 0.95h;

                half pattern = saturate(outerRim * 1.25h + outerRunes * 1.15h + outerStars * 0.85h + innerRim * 1.15h + innerRunes * 1.0h + hexStar * 0.85h);
                half runeGlow = saturate(pattern * drawEdge + outwardWave * drawEdge + drawHeadGlow * outerRim * 1.4h);

                half3 darkVortex = half3(0.24h, 0.12h, 0.02h);
                half3 brightGold = lerp(_OuterColor.rgb, _CoreColor.rgb, saturate(coreGlow + innerRim + outwardWave * 0.75h + drawHeadGlow));
                half3 finalCol = lerp(darkVortex, brightGold, saturate(runeGlow * 1.15h + coreGlow * 0.75h));
                half alpha = saturate(max(backdropDisc, runeGlow + coreGlow * 0.75h)) * _Alpha;
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}

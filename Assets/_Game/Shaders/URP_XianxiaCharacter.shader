Shader "KhiVanChiTu/Character/URP_XianxiaCharacter"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (Diffuse)", 2D) = "white" {}
        [MainColor]   _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        _MetallicGlossMap ("Metallic Smoothness Map", 2D) = "black" {}
        _Metallic ("Metallic", Range(0, 1)) = 0.08
        _Smoothness ("Smoothness", Range(0, 1)) = 0.38
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Xianxia Customization Masks)]
        _RegionMaskMap ("Region Mask (R=Robe1 G=Robe2 B=Hair A=Face)", 2D) = "black" {}
        _RobePrimaryColor ("Robe Primary Dye", Color) = (1, 1, 1, 1)
        _RobePrimaryStrength ("Robe Primary Strength", Range(0, 1)) = 0.0
        _RobeAccentColor ("Robe Accent Dye", Color) = (1, 1, 1, 1)
        _RobeAccentStrength ("Robe Accent Strength", Range(0, 1)) = 0.0
        _HairColor ("Hair Dye Color", Color) = (0.14, 0.15, 0.20, 1)
        _HairTintStrength ("Hair Dye Strength", Range(0, 1)) = 0.0

        [Header(Face Expression and Meditation)]
        _FaceOverlayMap ("Face Expression Overlay (RGBA)", 2D) = "black" {}
        _FaceBlend ("Face Overlay Blend", Range(0, 1)) = 0.0

        [Header(High Tier Equipment Aura Rim)]
        [HDR] _RimAuraColor ("Rim Aura Color", Color) = (1.0, 0.82, 0.30, 1)
        _RimAuraPower ("Rim Aura Intensity", Range(0, 2.5)) = 0.0
        _RimAuraExponent ("Rim Aura Sharpness", Range(1.2, 6.0)) = 2.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_RegionMaskMap);    SAMPLER(sampler_RegionMaskMap);
            TEXTURE2D(_FaceOverlayMap);   SAMPLER(sampler_FaceOverlayMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _Metallic;
                half   _Smoothness;
                half4  _EmissionColor;

                half4  _RobePrimaryColor;
                half   _RobePrimaryStrength;
                half4  _RobeAccentColor;
                half   _RobeAccentStrength;
                half4  _HairColor;
                half   _HairTintStrength;

                half   _FaceBlend;

                half4  _RimAuraColor;
                half   _RimAuraPower;
                half   _RimAuraExponent;
            CBUFFER_END

            // Luminance-preserving fabric/hair recolor: keeps sculpted folds, ink contours, and shading crisp
            half3 RecolorPreservingDetail(half3 baseRgb, half3 targetColor, half strength, half baseLumScale, half minLift)
            {
                half lum = dot(baseRgb, half3(0.299h, 0.587h, 0.114h));
                half detail = saturate(lum * baseLumScale + minLift);
                // Preserve crisp dark embroidery/crease lines while tinting mid-to-bright cloth cleanly
                half lineMask = smoothstep(0.05h, 0.24h, lum);
                half3 dyed = targetColor * lerp(detail * 0.45h, detail, lineMask);
                return lerp(baseRgb, dyed, saturate(strength));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // 1. Multi-region dye (R=RobePrimary, G=RobeAccent, B=Hair, A=FaceProtect)
                half4 mask = SAMPLE_TEXTURE2D(_RegionMaskMap, sampler_RegionMaskMap, IN.uv);
                half faceProtect = 1.0h - saturate(mask.a * 1.4h);

                if (_RobePrimaryStrength > 0.005h && mask.r > 0.01h)
                {
                    half m = mask.r * faceProtect * _RobePrimaryStrength;
                    albedo = RecolorPreservingDetail(albedo, _RobePrimaryColor.rgb, m, 1.25h, 0.12h);
                }
                if (_RobeAccentStrength > 0.005h && mask.g > 0.01h)
                {
                    half m = mask.g * faceProtect * _RobeAccentStrength;
                    albedo = RecolorPreservingDetail(albedo, _RobeAccentColor.rgb, m, 1.55h, 0.16h);
                }
                if (_HairTintStrength > 0.005h && mask.b > 0.01h)
                {
                    half m = mask.b * faceProtect * _HairTintStrength;
                    // Hair starts dark on original textures (~0.10-0.30 lum), so boost detail curve for silver/white/gold hair!
                    half lum = dot(baseSample.rgb, half3(0.299h, 0.587h, 0.114h));
                    half strand = saturate((lum - 0.04h) * 2.85h + 0.34h);
                    half3 dyedHair = _HairColor.rgb * strand;
                    albedo = lerp(albedo, dyedHair, saturate(m));
                }

                // 2. UV-projected Face Expression / Meditation Closed-Eyes & Furrowed-Eyebrows Overlay
                if (_FaceBlend > 0.005h)
                {
                    half4 faceOv = SAMPLE_TEXTURE2D(_FaceOverlayMap, sampler_FaceOverlayMap, IN.uv);
                    albedo = lerp(albedo, faceOv.rgb, saturate(faceOv.a * _FaceBlend));
                }

                // 3. Normal mapping
                half3 nWS = normalize(IN.normalWS);
                half3 tWS = normalize(IN.tangentWS.xyz);
                half3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half3 normalWS = normalize(tWS * nTS.x + bWS * nTS.y + nWS * nTS.z);

                // 4. Metallic/Smoothness + stylized Daylight Xianxia PBR Lighting
                half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(ms.r + _Metallic);
                half smoothness = saturate(ms.a * 0.5h + _Smoothness);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half ndlRaw = dot(normalWS, mainLight.direction);
                // Soft wrap diffuse so Chibi face & silk robes stay bright, clean, and never muddy
                half wrapNdl = saturate(ndlRaw * 0.62h + 0.38h);
                half shadowAtten = lerp(0.58h, 1.0h, mainLight.shadowAttenuation);
                half3 diffuseLight = mainLight.color * (wrapNdl * shadowAtten);

                // Crisp silk specular highlight
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half ndh = saturate(dot(normalWS, halfVec));
                half specPow = lerp(10.0h, 64.0h, smoothness);
                half3 specColor = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                half3 specular = specColor * pow(ndh, specPow) * mainLight.color * (0.35h + smoothness * 0.55h) * shadowAtten;

                // Additional point/preview lights (e.g. Character Profile 3D preview turntable key light!)
                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    half addNdl = saturate(dot(normalWS, addL.direction) * 0.65h + 0.35h);
                    diffuseLight += addL.color * (addNdl * addL.distanceAttenuation * addL.shadowAttenuation);
                }
                #endif

                half3 ambient = SampleSH(normalWS) * 0.82h;
                half3 lit = albedo * (diffuseLight + ambient) + specular;

                // 5. Emission + High-Tier Equipment Pulsing Fresnel Aura Rim
                half3 emissive = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb;
                if (_RimAuraPower > 0.005h)
                {
                    half fresnel = pow(saturate(1.0h - saturate(dot(normalWS, viewDirWS))), _RimAuraExponent);
                    half pulse = 0.82h + 0.18h * sin(_Time.y * 3.4h);
                    // Apply aura strongest on clothes/body, softer on face so face stays super readable
                    half auraMask = lerp(0.25h, 1.0h, faceProtect);
                    emissive += _RimAuraColor.rgb * (fresnel * _RimAuraPower * pulse * auraMask);
                }

                lit += emissive;
                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}

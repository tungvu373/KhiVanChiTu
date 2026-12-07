Shader "KhiVanChiTu/VFX/URP_PortalClipWeapon"
{
    Properties
    {
        _BaseMap ("Weapon Texture", 2D) = "white" {}
        _BaseColor ("Golden Blade Tint", Color) = (0.94, 0.66, 0.14, 1)
        [HDR] _EdgeGlintColor ("Blade Glint Color", Color) = (1.65, 1.35, 0.55, 1)
        _PortalPlanePos ("Portal Plane World Pos", Vector) = (0, -999, 0, 0)
        _PortalPlaneNormal ("Portal Plane Forward Normal", Vector) = (0, 0, 1, 0)
        _ClipEnabled ("Enable Portal Clip (0/1)", Float) = 0.0
        _GlintProgress ("Running Blade Glint (0..1)", Range(-0.4, 1.4)) = -0.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+10"
        }
        LOD 150

        Pass
        {
            Name "PortalClipWeapon"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  bladeAxis  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4  _BaseColor;
                half4  _EdgeGlintColor;
                float4 _PortalPlanePos;
                float4 _PortalPlaneNormal;
                float  _ClipEnabled;
                half   _GlintProgress;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(norm.normalWS);
                OUT.uv = IN.uv;
                // Normalized local axis along blade for running glint sweep!
                OUT.bladeAxis = saturate((IN.positionOS.z + 0.65) * 0.78);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                // Exact world-space plane clipping so the sword genuinely emerges tip-first through the portal!
                half portalEdgeFlash = 0.0h;
                if (_ClipEnabled > 0.5)
                {
                    float planeDist = dot(IN.positionWS - _PortalPlanePos.xyz, normalize(_PortalPlaneNormal.xyz));
                    clip(planeDist);
                    // Hot incandescent golden rim right where the blade pierces the portal plane!
                    portalEdgeFlash = saturate(1.0h - (half)(planeDist / 0.14)) * 1.45h;
                }

                half3 texRgb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half3 n = normalize(IN.normalWS);
                Light mainLight = GetMainLight();
                half3 vDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half3 hDir = normalize(mainLight.direction + vDir);

                // Crisp metallic gold shading with deep antique bronze shadow contrast (never washes out to grey/white!)
                half ndl = saturate(dot(n, mainLight.direction) * 0.5h + 0.5h);
                half spec = pow(saturate(dot(n, hDir)), 28.0h);
                half fresnel = pow(saturate(1.0h - saturate(dot(n, vDir))), 2.6h);

                half3 shadowGold = half3(0.32h, 0.17h, 0.03h);
                half3 midGold = texRgb * _BaseColor.rgb;
                half3 litGold = lerp(shadowGold, midGold * 1.25h, ndl);

                // Running glint band traveling along the emerging blade tip!
                half glint = saturate(1.0h - abs((half)IN.bladeAxis - _GlintProgress) / 0.15h);
                half3 col = litGold + _EdgeGlintColor.rgb * (spec * 0.95h + fresnel * 0.42h + glint * 1.15h + portalEdgeFlash * 0.85h);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}

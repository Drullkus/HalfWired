// Written by Claude Code; conversation transcript: llm/transcripts/transcript_2026-12-07_07-41_b43df53c-7c52-4d77-ba3e-53c0d3c136b5.md.
// CloudScreenFeature.cs draws the pass that has the CloudSurface tag.
Shader "Custom/Cloud"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        // This pass writes the encoded world normal and the linear depth of the mesh.
        Pass
        {
            Name "CloudSurface"
            Tags { "LightMode" = "CloudSurface" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct CloudAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct CloudVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
            };

            struct CloudTargets
            {
                float4 surface : SV_Target0;
                float4 depth : SV_Target1;
            };

            CloudVaryings SurfaceVertex(CloudAttributes input)
            {
                CloudVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                return output;
            }

            CloudTargets SurfaceFragment(CloudVaryings input)
            {
                CloudTargets output;
                output.surface = float4(normalize(input.normalWS) * 0.5 + 0.5, 1.0);
                // _ProjectionParams.w is one divided by the far clip distance.
                output.depth = float4(saturate(input.eyeDepth * _ProjectionParams.w), 0.0, 0.0, 1.0);
                return output;
            }
            ENDHLSL
        }
    }

    Fallback Off
}

// Written by Claude Code; conversation transcript: llm/transcripts/transcript_2026-12-07_07-41_b43df53c-7c52-4d77-ba3e-53c0d3c136b5.md.
// CloudScreenFeature.cs selects each pass by its index in this file.
Shader "Hidden/CloudScreen"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        // Pass 0 blurs the normals on one axis and spreads the nearest depth.
        Pass
        {
            Name "CloudBlur"

            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment BlurFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // CloudScreenFeature.cs holds the same value in BlurTaps.
            #define CLOUD_TAPS 10
            #define CLOUD_SIGMA 4.0

            TEXTURE2D(_CloudDepth);
            float4 _CloudBlurStep;

            struct CloudBlurTargets
            {
                float4 surface : SV_Target0;
                float4 depth : SV_Target1;
            };

            CloudBlurTargets BlurFragment(Varyings input)
            {
                float2 uv = input.texcoord;

                float4 sum = 0.0;
                float weightSum = 0.0;
                float nearest = 1.0;

                for (int i = -CLOUD_TAPS; i <= CLOUD_TAPS; i++)
                {
                    float offset = (float)i;
                    float2 tapUV = uv + _CloudBlurStep.xy * offset;
                    float weight = exp(-(offset * offset) / (2.0 * CLOUD_SIGMA * CLOUD_SIGMA));

                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, tapUV, 0) * weight;
                    weightSum += weight;
                    nearest = min(nearest, SAMPLE_TEXTURE2D_LOD(_CloudDepth, sampler_PointClamp, tapUV, 0).r);
                }

                CloudBlurTargets output;
                output.surface = sum / weightSum;
                output.depth = float4(nearest, 0.0, 0.0, 1.0);
                return output;
            }
            ENDHLSL
        }

        // Pass 1 lights the blurred normals and blends the cloud onto the camera color.
        Pass
        {
            Name "CloudComposite"

            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment CompositeFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CloudDepth);
            TEXTURE2D(_CloudNoise);

            float4 _CloudLightColor;
            float4 _CloudShadowColor;
            // x is the light wrap, y is the edge power, z is the fade distance.
            float4 _CloudShape;
            // xyz is the wind, w is one divided by the noise size.
            float4 _CloudNoiseParams;
            // x is the normal noise, y is the shape noise in world units.
            float4 _CloudNoiseStrength;

            float3 SampleCloudNoise(float3 positionWS, float3 normalWS)
            {
                float3 position = (positionWS + _Time.y * _CloudNoiseParams.xyz) * _CloudNoiseParams.w;
                float3 weight = normalWS * normalWS;

                float3 sampled =
                    SAMPLE_TEXTURE2D(_CloudNoise, sampler_LinearRepeat, position.xy).rgb * weight.z +
                    SAMPLE_TEXTURE2D(_CloudNoise, sampler_LinearRepeat, position.yz).rgb * weight.x +
                    SAMPLE_TEXTURE2D(_CloudNoise, sampler_LinearRepeat, position.xz).rgb * weight.y;

                return sampled - 0.5;
            }

            half4 CompositeFragment(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;

                float4 surface = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float cloudDepth01 = SAMPLE_TEXTURE2D_LOD(_CloudDepth, sampler_PointClamp, uv, 0).r;
                // _ProjectionParams.z is the far clip distance.
                float cloudEyeDepth = cloudDepth01 * _ProjectionParams.z;

                float3 normalWS = SafeNormalize(surface.xyz - 0.5);

                // The ray ends at the far clip distance, so linear depth scales it.
                float3 farPositionWS = ComputeWorldSpacePosition(screenUV, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 positionWS = _WorldSpaceCameraPos + (farPositionWS - _WorldSpaceCameraPos) * cloudDepth01;

                float3 cloudNoise = SampleCloudNoise(positionWS, normalWS);

                float2 shift = cloudNoise.xy * (_CloudNoiseStrength.y / max(cloudEyeDepth, 0.01)) * sqrt(saturate(surface.a));
                shift.x *= _ScaledScreenParams.y / _ScaledScreenParams.x;

                surface = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + shift, 0);
                normalWS = SafeNormalize(SafeNormalize(surface.xyz - 0.5) + cloudNoise * _CloudNoiseStrength.x);

                float wrap = _CloudShape.x;
                float light = saturate((dot(normalWS, _MainLightPosition.xyz) + wrap) / (1.0 + wrap));
                float3 color = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, light);

                cloudEyeDepth += max(cloudNoise.x, 0.0) * _CloudNoiseStrength.z;
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fade = _CloudShape.z;

                float alpha = pow(saturate(surface.a), _CloudShape.y);
                alpha *= 1.0 - saturate((cloudEyeDepth + fade - sceneEyeDepth) / fade);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}

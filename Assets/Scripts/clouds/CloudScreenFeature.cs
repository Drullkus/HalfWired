using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws each mesh that has a material with the cloud shader as a soft cloud.
/// </summary>
/// <remarks>Written by Claude Code; conversation transcript: <c>llm/transcripts/transcript_2026-12-07_07-41_b43df53c-7c52-4d77-ba3e-53c0d3c136b5.md</c>.</remarks>
public class CloudScreenFeature : ScriptableRendererFeature
{
    [Serializable]
    public class Settings
    {
        [Tooltip("The cloud textures use the screen size divided by this value.")]
        [Range(1, 4)] public int resolutionDivider = 2;

        [Tooltip("The blur radius as a fraction of the screen height.")]
        [Range(0f, 0.1f)] public float blurRadius = 0.035f;

        [Tooltip("A high value makes the soft edge thin.")]
        [Range(0.5f, 4f)] public float edgePower = 1.5f;

        [Tooltip("The cloud fades across this distance in front of a solid surface.")]
        [Min(0.01f)] public float fadeDistance = 1f;

        [Tooltip("The color of the side that faces the main light.")]
        [ColorUsage(false, true)] public Color lightColor = Color.white;

        [Tooltip("The color of the side that faces away from the main light.")]
        [ColorUsage(false, true)] public Color shadowColor = new Color(0.6f, 0.72f, 0.84f);

        [Tooltip("A high value moves the light color around to the dark side.")]
        [Range(0f, 1f)] public float lightWrap = 0.75f;

        [Tooltip("An empty field turns the noise off.")]
        public Texture2D noise;

        [Tooltip("The noise moves at this speed in world units for each second.")]
        public Vector3 wind = new Vector3(0.4f, 0.2f, 0.6f);

        [Tooltip("One copy of the noise texture covers this many world units.")]
        [Min(0.01f)] public float noiseSize = 40f;

        [Tooltip("The quantity of noise in the light on the cloud.")]
        [Range(0f, 2f)] public float normalNoise = 1f;

        [Tooltip("The noise moves the cloud edge by this many world units.")]
        [Min(0f)] public float shapeNoise = 4f;

        [Min(0f)] public float depthNoise = 20f;
    }

    private const string ShaderName = "Hidden/CloudScreen";

    [SerializeField] private Settings settings = new();

    private Material _material;
    private CloudScreenPass _pass;

    public override void Create()
    {
        _pass = new CloudScreenPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;
        if (!TryGetMaterial()) return;

        _pass.Setup(settings, _material);
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        _material = null;
    }

    private bool TryGetMaterial()
    {
        if (_material != null) return true;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null) return false;

        _material = CoreUtils.CreateEngineMaterial(shader);
        return true;
    }

    private sealed class CloudScreenPass : ScriptableRenderPass
    {
        // These indexes match the sequence of the passes in CloudScreen.shader.
        private const int BlurPass = 0;
        private const int CompositePass = 1;

        // This value matches CLOUD_TAPS in CloudScreen.shader.
        private const int BlurTaps = 10;

        private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int CloudDepthId = Shader.PropertyToID("_CloudDepth");
        private static readonly int BlurStepId = Shader.PropertyToID("_CloudBlurStep");
        private static readonly int NoiseId = Shader.PropertyToID("_CloudNoise");
        private static readonly int LightColorId = Shader.PropertyToID("_CloudLightColor");
        private static readonly int ShadowColorId = Shader.PropertyToID("_CloudShadowColor");
        private static readonly int ShapeId = Shader.PropertyToID("_CloudShape");
        private static readonly int NoiseParamsId = Shader.PropertyToID("_CloudNoiseParams");
        private static readonly int NoiseStrengthId = Shader.PropertyToID("_CloudNoiseStrength");

        private static readonly Vector4 IdentityScaleBias = new Vector4(1f, 1f, 0f, 0f);

        // This tag matches the LightMode tag in Cloud.shader.
        private static readonly ShaderTagId SurfaceTag = new ShaderTagId("CloudSurface");

        private readonly MaterialPropertyBlock _block = new();
        private readonly GraphicsFormat _surfaceFormat;
        private readonly GraphicsFormat _depthFormat;

        private Settings _settings;
        private Material _material;

        public CloudScreenPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);

            _surfaceFormat = FirstSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.R8G8B8A8_UNorm);
            _depthFormat = FirstSupported(GraphicsFormat.R32_SFloat, GraphicsFormat.R16_UNorm, GraphicsFormat.R16_SFloat);
        }

        public void Setup(Settings settings, Material material)
        {
            _settings = settings;
            _material = material;

            bool hasNoise = settings.noise != null;
            Vector3 wind = settings.wind;

            material.SetTexture(NoiseId, hasNoise ? settings.noise : Texture2D.grayTexture);
            material.SetVector(LightColorId, ToShaderColor(settings.lightColor));
            material.SetVector(ShadowColorId, ToShaderColor(settings.shadowColor));
            material.SetVector(ShapeId, new Vector4(settings.lightWrap, settings.edgePower, Mathf.Max(settings.fadeDistance, 0.001f), 0f));
            material.SetVector(NoiseParamsId, new Vector4(wind.x, wind.y, wind.z, 1f / Mathf.Max(settings.noiseSize, 0.001f)));
            material.SetVector(NoiseStrengthId, hasNoise ? new Vector4(settings.normalNoise, settings.shapeNoise, settings.depthNoise, 0f) : Vector4.zero);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();

            if (resourceData.isActiveTargetBackBuffer) return;

            int divider = Mathf.Max(1, _settings.resolutionDivider);
            int width = Mathf.Max(1, cameraData.cameraTargetDescriptor.width / divider);
            int height = Mathf.Max(1, cameraData.cameraTargetDescriptor.height / divider);

            // The gray clear color is the encoded zero normal.
            TextureDesc surfaceDesc = new TextureDesc(width, height)
            {
                format = _surfaceFormat,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = new Color(0.5f, 0.5f, 0.5f, 0f),
                name = "_CloudSurface"
            };

            // The white clear color is the far clip distance.
            TextureDesc depthDesc = new TextureDesc(width, height)
            {
                format = _depthFormat,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.white,
                name = "_CloudDepth"
            };

            TextureDesc depthStencilDesc = new TextureDesc(width, height)
            {
                depthBufferBits = DepthBits.Depth32,
                clearBuffer = true,
                name = "_CloudDepthStencil"
            };

            TextureHandle surface = renderGraph.CreateTexture(surfaceDesc);
            TextureHandle depth = renderGraph.CreateTexture(depthDesc);
            TextureHandle depthStencil = renderGraph.CreateTexture(depthStencilDesc);

            surfaceDesc.clearBuffer = false;
            depthDesc.clearBuffer = false;

            surfaceDesc.name = "_CloudSurfaceBlurX";
            depthDesc.name = "_CloudDepthBlurX";
            TextureHandle surfaceBlurX = renderGraph.CreateTexture(surfaceDesc);
            TextureHandle depthBlurX = renderGraph.CreateTexture(depthDesc);

            surfaceDesc.name = "_CloudSurfaceBlurY";
            depthDesc.name = "_CloudDepthBlurY";
            TextureHandle surfaceBlurY = renderGraph.CreateTexture(surfaceDesc);
            TextureHandle depthBlurY = renderGraph.CreateTexture(depthDesc);

            AddSurfacePass(renderGraph, renderingData, cameraData, lightData, surface, depth, depthStencil);

            float stepY = _settings.blurRadius / BlurTaps;
            float stepX = stepY * height / width;
            AddBlurPass(renderGraph, "Cloud Blur X", surface, depth, surfaceBlurX, depthBlurX, new Vector2(stepX, 0f));
            AddBlurPass(renderGraph, "Cloud Blur Y", surfaceBlurX, depthBlurX, surfaceBlurY, depthBlurY, new Vector2(0f, stepY));

            AddCompositePass(renderGraph, resourceData, surfaceBlurY, depthBlurY);
        }

        private void AddSurfacePass(RenderGraph renderGraph, UniversalRenderingData renderingData,
            UniversalCameraData cameraData, UniversalLightData lightData,
            TextureHandle surface, TextureHandle depth, TextureHandle depthStencil)
        {
            using var builder = renderGraph.AddRasterRenderPass<SurfaceData>("Cloud Surface", out SurfaceData data);

            DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                SurfaceTag, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);

            FilteringSettings filteringSettings = new FilteringSettings(RenderQueueRange.all);

            data.rendererList = renderGraph.CreateRendererList(
                new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings));

            builder.UseRendererList(data.rendererList);
            builder.SetRenderAttachment(surface, 0, AccessFlags.Write);
            builder.SetRenderAttachment(depth, 1, AccessFlags.Write);
            builder.SetRenderAttachmentDepth(depthStencil, AccessFlags.Write);

            builder.SetRenderFunc(static (SurfaceData passData, RasterGraphContext context) =>
            {
                context.cmd.DrawRendererList(passData.rendererList);
            });
        }

        private void AddBlurPass(RenderGraph renderGraph, string passName,
            TextureHandle sourceSurface, TextureHandle sourceDepth,
            TextureHandle targetSurface, TextureHandle targetDepth, Vector2 step)
        {
            using var builder = renderGraph.AddRasterRenderPass<FullScreenData>(passName, out FullScreenData data);

            data.material = _material;
            data.block = _block;
            data.materialPass = BlurPass;
            data.surface = sourceSurface;
            data.depth = sourceDepth;
            data.blurStep = step;

            builder.UseTexture(sourceSurface, AccessFlags.Read);
            builder.UseTexture(sourceDepth, AccessFlags.Read);
            builder.SetRenderAttachment(targetSurface, 0, AccessFlags.Write);
            builder.SetRenderAttachment(targetDepth, 1, AccessFlags.Write);

            builder.SetRenderFunc(static (FullScreenData passData, RasterGraphContext context) =>
            {
                DrawFullScreen(context.cmd, passData);
            });
        }

        private void AddCompositePass(RenderGraph renderGraph, UniversalResourceData resourceData,
            TextureHandle surface, TextureHandle depth)
        {
            using var builder = renderGraph.AddRasterRenderPass<FullScreenData>("Cloud Composite", out FullScreenData data);

            data.material = _material;
            data.block = _block;
            data.materialPass = CompositePass;
            data.surface = surface;
            data.depth = depth;
            data.blurStep = Vector2.zero;

            builder.UseTexture(surface, AccessFlags.Read);
            builder.UseTexture(depth, AccessFlags.Read);
            builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
            builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);

            builder.SetRenderFunc(static (FullScreenData passData, RasterGraphContext context) =>
            {
                DrawFullScreen(context.cmd, passData);
            });
        }

        private static void DrawFullScreen(RasterCommandBuffer cmd, FullScreenData data)
        {
            RTHandle surface = data.surface;
            RTHandle depth = data.depth;

            data.block.Clear();
            data.block.SetTexture(BlitTextureId, surface);
            data.block.SetTexture(CloudDepthId, depth);
            data.block.SetVector(BlitScaleBiasId, IdentityScaleBias);
            data.block.SetVector(BlurStepId, data.blurStep);

            cmd.DrawProcedural(Matrix4x4.identity, data.material, data.materialPass, MeshTopology.Triangles, 3, 1, data.block);
        }

        private static GraphicsFormat FirstSupported(params GraphicsFormat[] formats)
        {
            foreach (GraphicsFormat format in formats)
            {
                if (SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render)) return format;
            }

            return formats[^1];
        }

        // The shader reads these colors in linear space.
        private static Vector4 ToShaderColor(Color color)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        }

        private class SurfaceData
        {
            public RendererListHandle rendererList;
        }

        private class FullScreenData
        {
            public Material material;
            public MaterialPropertyBlock block;
            public int materialPass;
            public TextureHandle surface;
            public TextureHandle depth;
            public Vector2 blurStep;
        }
    }
}

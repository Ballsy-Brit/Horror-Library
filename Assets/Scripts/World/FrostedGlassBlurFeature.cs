using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MyGame.World
{
    /// <summary>
    /// Generates a chain of progressively blurred copies of the scene ("frost levels"), from
    /// nearly-sharp (level 0) to heavily blurred (the last level), and exposes them as global
    /// shader textures (_FrostedBlurLevel0, _FrostedBlurLevel1, ...) that any transparent shader -
    /// like the Glass shader - can sample.
    ///
    /// WHY THIS INSTEAD OF PER-PIXEL SAMPLING IN THE GLASS SHADER ITSELF:
    /// The old approach looped 12-32 samples PER GLASS PIXEL, for EVERY glass surface on screen,
    /// EVERY frame - expensive, and a handful of point samples never looks as smooth as a real
    /// blur. This feature does the blurring ONCE per frame, shared by every glass material that
    /// samples it, using a cheap iterative Kawase blur (4 taps per pass) that both downsamples and
    /// smooths simultaneously at each level. The glass shader then does a single cheap texture
    /// sample (well, two, to lerp between adjacent levels) instead of a whole loop.
    ///
    /// RUNS: AfterRenderingSkybox by default - i.e. after all opaque geometry + sky has been
    /// drawn, but BEFORE transparents (including your glass) draw. This is important: it means
    /// glass surfaces see a blurred version of what's truly behind them, and never accidentally
    /// blur/sample themselves or other transparent objects.
    ///
    /// SETUP:
    /// 1. Add this Feature to your URP Renderer Data asset (Add Renderer Feature > Frosted Glass
    ///    Blur Feature).
    /// 2. Assign the FrostedGlassKawaseBlur shader to the "Blur Shader" field.
    /// 3. Tune Blur Levels / Base Downsample / Passes Per Level to taste (defaults are sane).
    /// 4. In your Glass shader graph, sample _FrostedBlurLevel0.._FrostedBlurLevel(N-1) via the
    ///    companion FrostedGlassSample.hlsl Custom Function node - see that file's comments.
    /// </summary>
    public class FrostedGlassBlurFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            [Tooltip("Must run after opaque geometry (and ideally skybox) is drawn, and before transparents, so glass can sample a blurred version of what's already behind it.")]
            public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingSkybox;

            [Tooltip("How many frost levels to generate, from sharpest (0) to blurriest (last). 4 comfortably covers window-clear through heavy-frost lamp-shade. If you change this, also update the '3.0' scale constant in FrostedGlassSample.hlsl to (blurLevels - 1).")]
            [Range(2, 6)] public int blurLevels = 4;

            [Tooltip("Extra same-resolution smoothing passes applied within each level, on top of the downsample pass. 1 is fine for a subtle look; 2-3 smooths out visible Kawase cross-hatch artifacts at high blur amounts.")]
            [Range(1, 4)] public int passesPerLevel = 1;

            [Tooltip("Resolution divisor for level 0 relative to the screen (2 = half res). Higher = cheaper but blockier at low frost amounts. Each subsequent level is downsampled further automatically.")]
            [Range(1, 4)] public int baseDownsample = 2;

            [Tooltip("Assign the FrostedGlassKawaseBlur shader here.")]
            public Shader blurShader;
        }

        public Settings settings = new Settings();
        private FrostedGlassBlurPass blurPass;

        public override void Create()
        {
            blurPass = new FrostedGlassBlurPass(settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (settings.blurShader == null)
            {
                Debug.LogWarning("[FrostedGlassBlurFeature] No Blur Shader assigned - skipping. Assign FrostedGlassKawaseBlur in the Renderer Feature inspector.");
                return;
            }

            if (renderingData.cameraData.cameraType == CameraType.Preview)
                return;

            blurPass.Setup(renderer.cameraColorTargetHandle);
            renderer.EnqueuePass(blurPass);
        }

        protected override void Dispose(bool disposing)
        {
            blurPass?.Dispose();
        }
    }

    class FrostedGlassBlurPass : ScriptableRenderPass
    {
        private readonly FrostedGlassBlurFeature.Settings settings;
        private Material blurMaterial;
        private RTHandle[] levelHandles;
        private RTHandle[] scratchHandles;
        private RTHandle sourceHandle;

        private static readonly int KawaseOffsetId = Shader.PropertyToID("_KawaseOffset");
        private static readonly string[] LevelTexturePropertyNames =
        {
            "_FrostedBlurLevel0", "_FrostedBlurLevel1", "_FrostedBlurLevel2",
            "_FrostedBlurLevel3", "_FrostedBlurLevel4", "_FrostedBlurLevel5"
        };

        public FrostedGlassBlurPass(FrostedGlassBlurFeature.Settings settings)
        {
            this.settings = settings;
            renderPassEvent = settings.renderPassEvent;

            if (settings.blurShader != null)
                blurMaterial = CoreUtils.CreateEngineMaterial(settings.blurShader);
        }

        public void Setup(RTHandle cameraColorTarget)
        {
            sourceHandle = cameraColorTarget;
        }

        public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
        {
            if (levelHandles == null || levelHandles.Length != settings.blurLevels)
            {
                ReleaseHandles();
                levelHandles = new RTHandle[settings.blurLevels];
                scratchHandles = new RTHandle[settings.blurLevels];
            }

            var baseDesc = cameraTextureDescriptor;
            baseDesc.depthBufferBits = 0;
            baseDesc.msaaSamples = 1;

            int divisor = settings.baseDownsample;
            for (int i = 0; i < settings.blurLevels; i++)
            {
                var levelDesc = baseDesc;
                levelDesc.width = Mathf.Max(4, baseDesc.width / divisor);
                levelDesc.height = Mathf.Max(4, baseDesc.height / divisor);

                RenderingUtils.ReAllocateIfNeeded(ref levelHandles[i], levelDesc, FilterMode.Bilinear,
                    TextureWrapMode.Clamp, name: $"_FrostedBlurLevelRT{i}");

                if (settings.passesPerLevel > 1)
                {
                    RenderingUtils.ReAllocateIfNeeded(ref scratchHandles[i], levelDesc, FilterMode.Bilinear,
                        TextureWrapMode.Clamp, name: $"_FrostedBlurScratchRT{i}");
                }

                divisor *= 2; // each subsequent level is progressively lower-res as well as more-blurred
            }
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (blurMaterial == null || sourceHandle == null) return;

            CommandBuffer cmd = CommandBufferPool.Get("Frosted Glass Blur");

            RTHandle prevLevelSource = sourceHandle;

            for (int level = 0; level < settings.blurLevels; level++)
            {
                RTHandle dest = levelHandles[level];
                float offset = 1.0f + level * 1.25f;

                // Downsample + first blur pass: previous level's result (or the camera color on
                // level 0) blitted down into this level's (smaller) target.
                cmd.SetGlobalFloat(KawaseOffsetId, offset);
                Blitter.BlitCameraTexture(cmd, prevLevelSource, dest, blurMaterial, 0);
                // Debug: verify the blit is setting up correctly
                // The _BlitScaleBias is set automatically by Blitter.BlitCameraTexture to map
                // from [0,1] screen coords to the valid region in the source texture.

                // Optional extra same-resolution smoothing passes, ping-ponging through a scratch
                // buffer at this level's resolution. Skipped entirely when passesPerLevel == 1.
                for (int pass = 1; pass < settings.passesPerLevel; pass++)
                {
                    cmd.SetGlobalFloat(KawaseOffsetId, offset + pass * 0.5f);
                    Blitter.BlitCameraTexture(cmd, dest, scratchHandles[level], blurMaterial, 0);
                    Blitter.BlitCameraTexture(cmd, scratchHandles[level], dest, blurMaterial, 0);
                }

                cmd.SetGlobalTexture(LevelTexturePropertyNames[level], dest);
                prevLevelSource = dest;
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose()
        {
            ReleaseHandles();
            CoreUtils.Destroy(blurMaterial);
        }

        private void ReleaseHandles()
        {
            if (levelHandles != null)
                foreach (var h in levelHandles) h?.Release();

            if (scratchHandles != null)
                foreach (var h in scratchHandles) h?.Release();
        }
    }
}

using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using GlPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;
using Tdcad.App.Rendering;
using Tdcad.Core.Document;
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.App.FilmStudio;

/// <summary>
/// Cinema-grade OpenGL 3.3 Core renderer for TDCAD Film Studio.
/// Features:
///   - Pre-uploaded static VBO sub-assemblies for fast multi-actor animation
///   - PBR lighting + dynamic local weapon/engine point lights + per-instance emissive glow overrides
///   - 3D camera-tracked deep-space starfield &amp; nebula skybox
///   - Additive HDR volumetric VFX (velocity-stretched particles, tapered beams, dual-layer gauss arcs, 3D shockwave rings)
///   - Multi-pass Rgba16f HDR Bloom + ACES filmic tonemapping
/// </summary>
public sealed class GlFilmRenderer : IDisposable
{
    private sealed class GpuBatch
    {
        public required MaterialDef Material;
        public float Alpha;
        public int Vao;
        public int Vbo;
        public int VertexCount;
    }

    private sealed class GpuMeshAsset
    {
        public List<GpuBatch> Opaque { get; } = [];
        public List<GpuBatch> Transparent { get; } = [];
    }

    private bool _initialized;
    private int _skyProgram;
    private int _meshProgram;
    private int _decalProgram;
    private int _vfxQuadProgram;
    private int _brightProgram;
    private int _blurProgram;
    private int _compositeProgram;

    private int _fullscreenVao;
    private int _vfxVao, _vfxVbo;
    private int _decalVao, _decalVbo;

    // Offscreen HDR + Bloom ping-pong + Export output FBOs
    private int _fboWidth, _fboHeight;
    private int _hdrFbo, _hdrColorTex, _hdrDepthRbo;
    private int _bloomFboA, _bloomTexA;
    private int _bloomFboB, _bloomTexB;
    private int _exportFbo, _exportColorTex;

    private readonly TextureManager _textures = new();
    private readonly Dictionary<string, GpuMeshAsset> _gpuAssets = new(StringComparer.OrdinalIgnoreCase);
    private string? _assetBaseDir;

    // Scratch buffer reused every frame to avoid GC churn during 450+ frame movie renders
    private readonly List<float> _vfxVerts = new(65536);

    public void EnsureInitialized()
    {
        if (_initialized) return;

        _skyProgram       = CompileProgram(FullscreenVertSrc, SkyFragSrc);
        _meshProgram      = CompileProgram(MeshVertSrc, MeshFragSrc);
        _decalProgram     = CompileProgram(DecalVertSrc, DecalFragSrc);
        _vfxQuadProgram   = CompileProgram(VfxVertSrc, VfxFragSrc);
        _brightProgram    = CompileProgram(FullscreenVertSrc, BrightFragSrc);
        _blurProgram      = CompileProgram(FullscreenVertSrc, BlurFragSrc);
        _compositeProgram = CompileProgram(FullscreenVertSrc, CompositeFragSrc);

        _fullscreenVao = GL.GenVertexArray();

        _decalVao = GL.GenVertexArray();
        _decalVbo = GL.GenBuffer();
        GL.BindVertexArray(_decalVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _decalVbo);
        int dStride = 8 * sizeof(float); // pos(3), norm(3), uv(2)
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, dStride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, dStride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, dStride, 6 * sizeof(float));

        _vfxVao = GL.GenVertexArray();
        _vfxVbo = GL.GenBuffer();
        GL.BindVertexArray(_vfxVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vfxVbo);
        // Layout per VFX vertex: pos(3), uv(2), rgba(4), mode_core(2) = 11 floats
        int stride = 11 * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, 5 * sizeof(float));
        GL.EnableVertexAttribArray(3);
        GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, stride, 9 * sizeof(float));
        GL.BindVertexArray(0);

        _initialized = true;
    }

    public void UploadAssetLibrary(FilmAssetLibrary library)
    {
        EnsureInitialized();
        ClearUploadedAssets();
        _assetBaseDir = library.BaseDirectory;

        foreach (var (assetId, builtScene) in library.Assets)
        {
            var asset = new GpuMeshAsset();
            var batchMap = new Dictionary<(string Mat, int AlphaKey), (MaterialDef MatDef, float Alpha, List<float> Verts)>();

            foreach (var tri in builtScene.Triangles)
            {
                int alphaKey = (int)System.Math.Round(tri.EffectiveAlpha * 100);
                var key = (tri.MaterialName, alphaKey);
                if (!batchMap.TryGetValue(key, out var entry))
                {
                    var mat = builtScene.Materials.TryGetValue(tri.MaterialName, out var m) ? m : new MaterialDef { Name = tri.MaterialName };
                    entry = (mat, alphaKey / 100f, new List<float>(256));
                }

                AddMeshVert(entry.Verts, tri.P0, tri.Normal0, tri.Uv0);
                AddMeshVert(entry.Verts, tri.P1, tri.Normal1, tri.Uv1);
                AddMeshVert(entry.Verts, tri.P2, tri.Normal2, tri.Uv2);
                batchMap[key] = entry;
            }

            foreach (var entry in batchMap.Values)
            {
                if (entry.Verts.Count == 0) continue;
                float[] data = entry.Verts.ToArray();
                int vao = GL.GenVertexArray();
                int vbo = GL.GenBuffer();
                GL.BindVertexArray(vao);
                GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
                GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float), data, BufferUsageHint.StaticDraw);
                int stride = 8 * sizeof(float);
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
                GL.EnableVertexAttribArray(1);
                GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
                GL.EnableVertexAttribArray(2);
                GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
                GL.BindVertexArray(0);

                var batch = new GpuBatch
                {
                    Material = entry.MatDef,
                    Alpha = entry.Alpha,
                    Vao = vao,
                    Vbo = vbo,
                    VertexCount = data.Length / 8
                };
                if (batch.Alpha < 0.99f)
                    asset.Transparent.Add(batch);
                else
                    asset.Opaque.Add(batch);
            }

            _gpuAssets[assetId] = asset;
        }
    }

    /// <summary>
    /// Renders a FilmFrameState with full HDR bloom into the currently bound framebuffer (live viewport preview).
    /// </summary>
    public void RenderFrameToCurrentFramebuffer(FilmFrameState frame, int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        EnsureInitialized();
        EnsureOffscreenBuffers(width, height);

        GL.GetInteger(GetPName.FramebufferBinding, out int targetFbo);
        RenderHdrAndBloom(frame, width, height, targetFbo);
    }

    /// <summary>
    /// Renders a FilmFrameState offscreen and returns top-down BGRA32 pixels ready for MP4 encoding or PNG snapshots.
    /// </summary>
    public void RenderFrameToBgraBytes(FilmFrameState frame, int width, int height, byte[] destinationTopDownBgra, bool bottomUpForMediaFoundation = false)
    {
        EnsureInitialized();
        EnsureOffscreenBuffers(width, height);

        GL.GetInteger(GetPName.FramebufferBinding, out int prevFbo);
        try
        {
            RenderHdrAndBloom(frame, width, height, _exportFbo);

            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _exportFbo);
            GL.Finish();

            if (bottomUpForMediaFoundation)
            {
                // OpenGL ReadPixels is natively bottom-up BGRA — matches Media Foundation RGB32 directly with zero copy!
                GL.ReadPixels(0, 0, width, height, GlPixelFormat.Bgra, PixelType.UnsignedByte, destinationTopDownBgra);
            }
            else
            {
                byte[] raw = new byte[width * height * 4];
                GL.ReadPixels(0, 0, width, height, GlPixelFormat.Bgra, PixelType.UnsignedByte, raw);
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                    System.Buffer.BlockCopy(raw, (height - 1 - y) * stride, destinationTopDownBgra, y * stride, stride);
            }
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, prevFbo);
        }
    }

    public static void SaveBgraAsPng(string path, byte[] topDownBgra, int width, int height)
    {
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, topDownBgra, width * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private void RenderHdrAndBloom(FilmFrameState frame, int width, int height, int finalTargetFbo)
    {
        var cam = frame.Camera;
        double aspect = width / (double)height;
        Vec3 fwd = (cam.Target - cam.Eye).Normalized();
        Vec3 right = Vec3.Cross(fwd, cam.Up).Normalized();
        if (right.LengthSquared < 1e-8) right = Vec3.UnitX;
        Vec3 up = Vec3.Cross(right, fwd).Normalized();

        Mat4 view = Mat4.LookAt(cam.Eye, cam.Target, up);
        Mat4 proj = Mat4.Perspective(cam.FovDeg, aspect, 0.35, 6500.0);
        Mat4 vp = proj * view;
        float[] vpArr = vp.ToColumnMajorFloatArray();

        // =========================================================================
        // PASS 1: HDR SCENE + ADDITIVE VOLUMETRIC VFX INTO _hdrFbo (Rgba16f)
        // =========================================================================
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _hdrFbo);
        GL.Viewport(0, 0, width, height);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthMask(true);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.ClearColor(0.01f, 0.015f, 0.03f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        // 1A. 3D Deep-space starfield OR Procedural Atmospheric Sky + Volumetric Clouds!
        DrawSkybox(frame, fwd, right, up, cam.FovDeg, aspect);

        // 1B. PBR ship & missile meshes with dynamic point lights & emissive/albedo overrides
        DrawMeshes(frame, vpArr, cam.Eye);

        // 1C. 3D Battle-Damage "Sticker" Decals (alpha-blended + glowing molten slag rims!)
        DrawDecals(frame, vpArr);

        // 1D. Alpha-blended volumetric smoke & atmosphere vapor clouds (back-to-front sorted!)
        DrawAlphaBlendedSmoke(frame, vpArr, cam.Eye, right, up);

        // 1E. Additive volumetric VFX pass (beams, fire/plasma particles, shock rings, dual-layer gauss arcs!)
        DrawVolumetricVfx(frame, vpArr, cam.Eye, right, up);

        // =========================================================================
        // PASS 2: HALF-RES BRIGHT EXTRACT + SEPARABLE GAUSSIAN BLOOM PING-PONG
        // =========================================================================
        int bw = System.Math.Max(1, width / 2);
        int bh = System.Math.Max(1, height / 2);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Blend);
        GL.Viewport(0, 0, bw, bh);

        // Bright-pass extract: _hdrColorTex -> _bloomFboA
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _bloomFboA);
        GL.UseProgram(_brightProgram);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _hdrColorTex);
        GL.Uniform1(GL.GetUniformLocation(_brightProgram, "uHdrTex"), 0);
        GL.BindVertexArray(_fullscreenVao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);

        // 3 separable Gaussian blur passes (Horizontal -> Vertical) for lush wide cinema bloom!
        GL.UseProgram(_blurProgram);
        GL.Uniform1(GL.GetUniformLocation(_blurProgram, "uSrcTex"), 0);
        int uDirLoc = GL.GetUniformLocation(_blurProgram, "uDir");
        for (int pass = 0; pass < 3; pass++)
        {
            float spread = 1.0f + pass * 0.85f;
            // Horizontal: A -> B
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _bloomFboB);
            GL.BindTexture(TextureTarget.Texture2D, _bloomTexA);
            GL.Uniform2(uDirLoc, spread / bw, 0f);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 3);

            // Vertical: B -> A
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _bloomFboA);
            GL.BindTexture(TextureTarget.Texture2D, _bloomTexB);
            GL.Uniform2(uDirLoc, 0f, spread / bh);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        }

        // =========================================================================
        // PASS 3: ACES FILMIC TONEMAPPING + BLOOM COMPOSITE -> finalTargetFbo
        // =========================================================================
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, finalTargetFbo);
        GL.Viewport(0, 0, width, height);
        GL.UseProgram(_compositeProgram);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _hdrColorTex);
        GL.Uniform1(GL.GetUniformLocation(_compositeProgram, "uHdrTex"), 0);
        GL.ActiveTexture(TextureUnit.Texture1);
        GL.BindTexture(TextureTarget.Texture2D, _bloomTexA);
        GL.Uniform1(GL.GetUniformLocation(_compositeProgram, "uBloomTex"), 1);
        GL.Uniform1(GL.GetUniformLocation(_compositeProgram, "uExposure"), cam.ExposureBoost);
        GL.Uniform1(GL.GetUniformLocation(_compositeProgram, "uFlash"), cam.FlashIntensity);
        GL.BindVertexArray(_fullscreenVao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);

        GL.BindVertexArray(0);
        GL.UseProgram(0);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
    }

    private void DrawSkybox(FilmFrameState frame, Vec3 fwd, Vec3 right, Vec3 up, double fovDeg, double aspect)
    {
        GL.Disable(EnableCap.DepthTest);
        GL.DepthMask(false);
        GL.UseProgram(_skyProgram);
        GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uCamFwd"), (float)fwd.X, (float)fwd.Y, (float)fwd.Z);
        GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uCamRight"), (float)right.X, (float)right.Y, (float)right.Z);
        GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uCamUp"), (float)up.X, (float)up.Y, (float)up.Z);
        float tanHalf = (float)System.Math.Tan(fovDeg * System.Math.PI / 360.0);
        GL.Uniform2(GL.GetUniformLocation(_skyProgram, "uTanHalf"), tanHalf * (float)aspect, tanHalf);

        if (frame.Atmosphere is { Mode: FilmEnvironmentMode.AtmosphereGround } atmo)
        {
            GL.Uniform1(GL.GetUniformLocation(_skyProgram, "uAtmoBlend"), 1.0f - System.Math.Clamp(atmo.SpaceBlend01, 0f, 1f));
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSunDir"), (float)atmo.SunDir.X, (float)atmo.SunDir.Y, (float)atmo.SunDir.Z);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSunCol"), atmo.SunR, atmo.SunG, atmo.SunB);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSkyZenith"), atmo.ZenithR, atmo.ZenithG, atmo.ZenithB);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSkyHorizon"), atmo.HorizonR, atmo.HorizonG, atmo.HorizonB);
            GL.Uniform2(GL.GetUniformLocation(_skyProgram, "uCloudTime"), atmo.CloudCoverage, atmo.TimeSeconds);
        }
        else
        {
            GL.Uniform1(GL.GetUniformLocation(_skyProgram, "uAtmoBlend"), 0.0f);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSunDir"), 0.65f, 0.60f, 0.45f);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSunCol"), 1f, 0.95f, 0.85f);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSkyZenith"), 0.1f, 0.3f, 0.7f);
            GL.Uniform3(GL.GetUniformLocation(_skyProgram, "uSkyHorizon"), 0.8f, 0.7f, 0.6f);
            GL.Uniform2(GL.GetUniformLocation(_skyProgram, "uCloudTime"), 0.0f, (float)frame.TimeSeconds);
        }

        GL.BindVertexArray(_fullscreenVao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.DepthMask(true);
        GL.Enable(EnableCap.DepthTest);
    }

    private void DrawMeshes(FilmFrameState frame, float[] vpArr, Vec3 eye)
    {
        GL.UseProgram(_meshProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_meshProgram, "uVP"), 1, false, vpArr);
        GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uEye"), (float)eye.X, (float)eye.Y, (float)eye.Z);

        if (frame.Atmosphere is { Mode: FilmEnvironmentMode.AtmosphereGround } atmo)
        {
            float atmoW = 1.0f - System.Math.Clamp(atmo.SpaceBlend01, 0f, 1f);
            GL.Uniform1(GL.GetUniformLocation(_meshProgram, "uAtmoBlend"), atmoW);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uSunDir"), (float)atmo.SunDir.X, (float)atmo.SunDir.Y, (float)atmo.SunDir.Z);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uSunCol"), atmo.SunR, atmo.SunG, atmo.SunB);
            GL.Uniform4(GL.GetUniformLocation(_meshProgram, "uFogColDens"), atmo.FogR, atmo.FogG, atmo.FogB, atmo.FogDensity * atmoW);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uAtmoExtra"), atmo.AmbientScale, atmo.FogHeightFalloff, atmo.VolumetricScatter * atmoW);
        }
        else
        {
            GL.Uniform1(GL.GetUniformLocation(_meshProgram, "uAtmoBlend"), 0.0f);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uSunDir"), 0.65f, 0.60f, 0.45f);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uSunCol"), 1.0f, 0.94f, 0.86f);
            GL.Uniform4(GL.GetUniformLocation(_meshProgram, "uFogColDens"), 0f, 0f, 0f, 0f);
            GL.Uniform3(GL.GetUniformLocation(_meshProgram, "uAtmoExtra"), 1.0f, 0.0018f, 0.0f);
        }

        // Upload up to 4 dynamic point lights (engine glow, firing Hellguns, Spinal MAC charge/blast!)
        int lightCount = System.Math.Min(4, frame.DynamicLights.Count);
        GL.Uniform1(GL.GetUniformLocation(_meshProgram, "uLightCount"), lightCount);
        for (int i = 0; i < lightCount; i++)
        {
            var l = frame.DynamicLights[i];
            GL.Uniform4(GL.GetUniformLocation(_meshProgram, $"uLightPosRange[{i}]"), (float)l.Position.X, (float)l.Position.Y, (float)l.Position.Z, l.Range);
            GL.Uniform4(GL.GetUniformLocation(_meshProgram, $"uLightColInt[{i}]"), l.R, l.G, l.B, l.Intensity);
        }

        int uModelLoc = GL.GetUniformLocation(_meshProgram, "uModel");
        int uTexLoc   = GL.GetUniformLocation(_meshProgram, "uTex");
        int uHasTex   = GL.GetUniformLocation(_meshProgram, "uHasTex");
        int uTile     = GL.GetUniformLocation(_meshProgram, "uTile");
        int uColor    = GL.GetUniformLocation(_meshProgram, "uColor");
        int uPbr      = GL.GetUniformLocation(_meshProgram, "uPbr");
        int uEmOver   = GL.GetUniformLocation(_meshProgram, "uEmissiveOverride");
        int uEmTint   = GL.GetUniformLocation(_meshProgram, "uEmissiveTint");
        int uGlobSc   = GL.GetUniformLocation(_meshProgram, "uGlobalScales");

        GL.Uniform1(uTexLoc, 0);

        // Opaque first
        GL.DepthMask(true);
        foreach (var call in frame.Meshes)
        {
            if (!_gpuAssets.TryGetValue(call.AssetId, out var asset)) continue;
            float[] mArr = call.ModelMatrix.ToColumnMajorFloatArray();
            GL.UniformMatrix4(uModelLoc, 1, false, mArr);
            GL.Uniform2(uGlobSc, call.GlobalEmissiveScale, call.GlobalAlbedoScale);
            foreach (var batch in asset.Opaque)
                DrawGpuBatch(batch, call.MaterialOverrides, uHasTex, uTile, uColor, uPbr, uEmOver, uEmTint);
        }

        // Transparent second
        GL.DepthMask(false);
        foreach (var call in frame.Meshes)
        {
            if (!_gpuAssets.TryGetValue(call.AssetId, out var asset) || asset.Transparent.Count == 0) continue;
            float[] mArr = call.ModelMatrix.ToColumnMajorFloatArray();
            GL.UniformMatrix4(uModelLoc, 1, false, mArr);
            GL.Uniform2(uGlobSc, call.GlobalEmissiveScale, call.GlobalAlbedoScale);
            foreach (var batch in asset.Transparent)
                DrawGpuBatch(batch, call.MaterialOverrides, uHasTex, uTile, uColor, uPbr, uEmOver, uEmTint);
        }
        GL.DepthMask(true);
    }

    private void DrawGpuBatch(
        GpuBatch batch,
        IReadOnlyDictionary<string, MaterialGlowOverride>? overrides,
        int uHasTex, int uTile, int uColor, int uPbr, int uEmOver, int uEmTint)
    {
        int tex = _textures.GetOrLoadTexture(batch.Material.TexturePath, _assetBaseDir);
        bool hasTex = !string.IsNullOrWhiteSpace(batch.Material.TexturePath) && tex != _textures.WhiteTexture;

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.Uniform1(uHasTex, hasTex ? 1 : 0);
        GL.Uniform2(uTile, (float)batch.Material.Tile.X, (float)batch.Material.Tile.Y);
        GL.Uniform4(uColor, batch.Material.Color.R, batch.Material.Color.G, batch.Material.Color.B, batch.Alpha);
        GL.Uniform3(uPbr, batch.Material.Roughness, batch.Material.Metallic, batch.Material.Emissive);

        if (overrides is not null && overrides.TryGetValue(batch.Material.Name, out var ov))
        {
            GL.Uniform3(uEmOver, ov.EmissiveMultiplier, ov.AdditiveEmissive, ov.AlbedoScale);
            GL.Uniform4(uEmTint, ov.TintR, ov.TintG, ov.TintB, ov.TintBlend);
        }
        else
        {
            GL.Uniform3(uEmOver, 1f, 0f, 1f);
            GL.Uniform4(uEmTint, 1f, 1f, 1f, 0f);
        }

        GL.BindVertexArray(batch.Vao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, batch.VertexCount);
    }

    private void DrawDecals(FilmFrameState frame, float[] vpArr)
    {
        if (frame.Decals.Count == 0) return;

        GL.Enable(EnableCap.PolygonOffsetFill);
        GL.PolygonOffset(-2.0f, -2.0f);
        GL.DepthMask(false);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        GL.UseProgram(_decalProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_decalProgram, "uVP"), 1, false, vpArr);
        GL.Uniform1(GL.GetUniformLocation(_decalProgram, "uTex"), 0);
        int uOpHeat = GL.GetUniformLocation(_decalProgram, "uOpacityHeat");

        GL.BindVertexArray(_decalVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _decalVbo);

        float[] quad = new float[6 * 8];
        foreach (var d in frame.Decals)
        {
            int tex = _textures.GetOrLoadTexture(d.TexturePath, _assetBaseDir);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, tex);
            GL.Uniform2(uOpHeat, d.Opacity, d.HeatGlow01);

            Vec3 hw = d.Right * (d.Width * 0.5);
            Vec3 hh = d.Up * (d.Height * 0.5);
            Vec3 p0 = d.Center - hw - hh;
            Vec3 p1 = d.Center + hw - hh;
            Vec3 p2 = d.Center + hw + hh;
            Vec3 p3 = d.Center - hw + hh;

            WriteDecalVert(quad, 0, p0, d.Normal, 0f, 0f);
            WriteDecalVert(quad, 1, p1, d.Normal, 1f, 0f);
            WriteDecalVert(quad, 2, p2, d.Normal, 1f, 1f);
            WriteDecalVert(quad, 3, p0, d.Normal, 0f, 0f);
            WriteDecalVert(quad, 4, p2, d.Normal, 1f, 1f);
            WriteDecalVert(quad, 5, p3, d.Normal, 0f, 1f);

            GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float), quad, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
        }

        GL.DepthMask(true);
        GL.Disable(EnableCap.PolygonOffsetFill);
    }

    private static void WriteDecalVert(float[] buf, int idx, Vec3 p, Vec3 n, float u, float v)
    {
        int o = idx * 8;
        buf[o] = (float)p.X; buf[o + 1] = (float)p.Y; buf[o + 2] = (float)p.Z;
        buf[o + 3] = (float)n.X; buf[o + 4] = (float)n.Y; buf[o + 5] = (float)n.Z;
        buf[o + 6] = u; buf[o + 7] = v;
    }

    private void DrawAlphaBlendedSmoke(FilmFrameState frame, float[] vpArr, Vec3 camEye, Vec3 camRight, Vec3 camUp)
    {
        // Collect & sort back-to-front all alpha-blended billowing dark smoke & misty atmosphere particles!
        var smoke = new List<(double DistSq, VfxParticle P)>();
        foreach (var p in frame.Particles)
        {
            if (p.IsAlphaBlended)
                smoke.Add(((p.Position - camEye).LengthSquared, p));
        }
        if (smoke.Count == 0) return;
        smoke.Sort((a, b) => b.DistSq.CompareTo(a.DistSq));

        _vfxVerts.Clear();
        foreach (var (_, p) in smoke)
            EmitParticleBillboard(p, camEye, camRight, camUp, mode: p.IsHeatShimmer ? 3f : 2f);

        GL.DepthMask(false);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.UseProgram(_vfxQuadProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_vfxQuadProgram, "uVP"), 1, false, vpArr);
        GL.Uniform1(GL.GetUniformLocation(_vfxQuadProgram, "uTime"), (float)frame.TimeSeconds);
        GL.BindVertexArray(_vfxVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vfxVbo);
        float[] arr = _vfxVerts.ToArray();
        GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * sizeof(float), arr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, arr.Length / 11);
        GL.DepthMask(true);
    }

    private void DrawVolumetricVfx(FilmFrameState frame, float[] vpArr, Vec3 camEye, Vec3 camRight, Vec3 camUp)
    {
        _vfxVerts.Clear();

        // 1. Volumetric Beams (tapered camera-facing glowing ribbons) — Mode 1
        foreach (var b in frame.Beams)
        {
            Vec3 seg = b.End - b.Start;
            double len = seg.Length;
            if (len < 1e-4) continue;
            Vec3 dir = seg / len;
            Vec3 mid = (b.Start + b.End) * 0.5;
            Vec3 viewDir = (camEye - mid).Normalized();
            Vec3 side = Vec3.Cross(dir, viewDir);
            if (side.LengthSquared < 1e-6) side = camRight;
            else side = side.Normalized();

            Vec3 p0 = b.Start - side * b.RadiusStart;
            Vec3 p1 = b.Start + side * b.RadiusStart;
            Vec3 p2 = b.End   + side * b.RadiusEnd;
            Vec3 p3 = b.End   - side * b.RadiusEnd;
            EmitVfxQuad(p0, p1, p2, p3, b.R, b.G, b.B, b.Alpha, mode: 1f, coreWhite: b.CoreWhite);
        }

        // 2. Dual-Layer Crackling Electrical / Gauss Lightning Arcs — Mode 1 (Outer Glow + Bright White Core!)
        foreach (var arc in frame.LightningArcs)
        {
            if (arc.Points.Count < 2) continue;
            float outerHalfW = arc.Width * 0.24f;
            float innerHalfW = arc.Width * 0.085f;

            for (int i = 0; i < arc.Points.Count - 1; i++)
            {
                Vec3 a = arc.Points[i];
                Vec3 b = arc.Points[i + 1];
                Vec3 seg = b - a;
                if (seg.LengthSquared < 1e-6) continue;
                Vec3 dir = seg.Normalized();
                Vec3 mid = (a + b) * 0.5;
                Vec3 side = Vec3.Cross(dir, (camEye - mid).Normalized());
                if (side.LengthSquared < 1e-6) side = camRight;
                else side = side.Normalized();

                // Outer electric-blue corona ribbon
                EmitVfxQuad(a - side * outerHalfW, a + side * outerHalfW, b + side * outerHalfW, b - side * outerHalfW,
                    arc.R, arc.G, arc.B, arc.Alpha * 0.72f, mode: 1f, coreWhite: 0.45f);
                // Razor-hot white-cyan inner plasma filament
                EmitVfxQuad(a - side * innerHalfW, a + side * innerHalfW, b + side * innerHalfW, b - side * innerHalfW,
                    0.85f, 0.97f, 1.0f, arc.Alpha, mode: 1f, coreWhite: 1.0f);
            }
        }

        // 3. Expanding 3D Glowing Shockwave Rings — Mode 2 (soft radial cross-section)
        const int ringSegs = 28;
        foreach (var ring in frame.ShockRings)
        {
            Vec3 axis = ring.Axis.LengthSquared > 1e-6 ? ring.Axis.Normalized() : Vec3.UnitZ;
            Vec3 refV = System.Math.Abs(axis.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
            Vec3 uAxis = Vec3.Cross(axis, refV).Normalized();
            Vec3 vAxis = Vec3.Cross(axis, uAxis).Normalized();

            double rIn = System.Math.Max(0.1, ring.Radius - ring.Thickness);
            double rOut = ring.Radius + ring.Thickness;

            for (int i = 0; i < ringSegs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / ringSegs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / ringSegs;
                Vec3 d0 = uAxis * System.Math.Cos(a0) + vAxis * System.Math.Sin(a0);
                Vec3 d1 = uAxis * System.Math.Cos(a1) + vAxis * System.Math.Sin(a1);

                Vec3 p0 = ring.Center + d0 * rIn;
                Vec3 p1 = ring.Center + d0 * rOut;
                Vec3 p2 = ring.Center + d1 * rOut;
                Vec3 p3 = ring.Center + d1 * rIn;
                EmitVfxQuad(p0, p1, p2, p3, ring.R, ring.G, ring.B, ring.Alpha * 0.90f, mode: 1f, coreWhite: 0.52f);
            }
        }

        // 4. Soft Additive Glowing Particles (skip alpha-blended smoke which rendered in DrawAlphaBlendedSmoke!) — Mode 0
        foreach (var p in frame.Particles)
        {
            if (p.IsAlphaBlended) continue;
            EmitParticleBillboard(p, camEye, camRight, camUp, mode: 0f);
        }

        if (_vfxVerts.Count == 0) return;

        GL.DepthMask(false);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.One); // Additive HDR plasma glow!
        GL.UseProgram(_vfxQuadProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_vfxQuadProgram, "uVP"), 1, false, vpArr);
        GL.BindVertexArray(_vfxVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vfxVbo);

        float[] arr = _vfxVerts.ToArray();
        GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * sizeof(float), arr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, arr.Length / 11);

        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.DepthMask(true);
    }

    private void EmitParticleBillboard(VfxParticle p, Vec3 camEye, Vec3 camRight, Vec3 camUp, float mode)
    {
        float half = p.Size * 0.5f;
        Vec3 axisRight = camRight * half;
        Vec3 axisUp = camUp * half;

        if (p.StretchFactor > 0.01f && p.Velocity.LengthSquared > 4.0)
        {
            Vec3 toCam = (camEye - p.Position).Normalized();
            Vec3 vProj = p.Velocity - toCam * Vec3.Dot(p.Velocity, toCam);
            double vLen = vProj.Length;
            if (vLen > 1.0)
            {
                Vec3 streakDir = vProj / vLen;
                Vec3 perpDir = Vec3.Cross(toCam, streakDir).Normalized();
                double stretchLen = half + System.Math.Min(p.Size * 3.8, vLen * p.StretchFactor * 0.045);
                axisUp = streakDir * stretchLen;
                axisRight = perpDir * half;
            }
        }

        Vec3 p0 = p.Position - axisRight - axisUp;
        Vec3 p1 = p.Position + axisRight - axisUp;
        Vec3 p2 = p.Position + axisRight + axisUp;
        Vec3 p3 = p.Position - axisRight + axisUp;
        EmitVfxQuad(p0, p1, p2, p3, p.R, p.G, p.B, p.Alpha, mode: mode, coreWhite: p.CoreWhite);
    }

    private void EmitVfxQuad(Vec3 p0, Vec3 p1, Vec3 p2, Vec3 p3, float r, float g, float b, float a, float mode, float coreWhite)
    {
        EmitVfxVert(p0, 0f, 0f, r, g, b, a, mode, coreWhite);
        EmitVfxVert(p1, 1f, 0f, r, g, b, a, mode, coreWhite);
        EmitVfxVert(p2, 1f, 1f, r, g, b, a, mode, coreWhite);

        EmitVfxVert(p0, 0f, 0f, r, g, b, a, mode, coreWhite);
        EmitVfxVert(p2, 1f, 1f, r, g, b, a, mode, coreWhite);
        EmitVfxVert(p3, 0f, 1f, r, g, b, a, mode, coreWhite);
    }

    private void EmitVfxVert(Vec3 p, float u, float v, float r, float g, float b, float a, float mode, float coreWhite)
    {
        _vfxVerts.Add((float)p.X);
        _vfxVerts.Add((float)p.Y);
        _vfxVerts.Add((float)p.Z);
        _vfxVerts.Add(u);
        _vfxVerts.Add(v);
        _vfxVerts.Add(r);
        _vfxVerts.Add(g);
        _vfxVerts.Add(b);
        _vfxVerts.Add(a);
        _vfxVerts.Add(mode);
        _vfxVerts.Add(coreWhite);
    }

    private void EnsureOffscreenBuffers(int width, int height)
    {
        if (_fboWidth == width && _fboHeight == height && _hdrFbo != 0) return;
        DeleteOffscreenBuffers();

        _fboWidth = width;
        _fboHeight = height;

        // 1. Main HDR scene FBO (Rgba16f + Depth24Stencil8)
        _hdrFbo = GL.GenFramebuffer();
        _hdrColorTex = CreateTexture2D(width, height, PixelInternalFormat.Rgba16f, PixelType.HalfFloat);
        _hdrDepthRbo = GL.GenRenderbuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _hdrFbo);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _hdrColorTex, 0);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _hdrDepthRbo);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Depth24Stencil8, width, height);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment, RenderbufferTarget.Renderbuffer, _hdrDepthRbo);

        // 2. Half-res Bloom ping-pong FBOs (Rgba16f)
        int bw = System.Math.Max(1, width / 2);
        int bh = System.Math.Max(1, height / 2);
        _bloomFboA = GL.GenFramebuffer();
        _bloomTexA = CreateTexture2D(bw, bh, PixelInternalFormat.Rgba16f, PixelType.HalfFloat);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _bloomFboA);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _bloomTexA, 0);

        _bloomFboB = GL.GenFramebuffer();
        _bloomTexB = CreateTexture2D(bw, bh, PixelInternalFormat.Rgba16f, PixelType.HalfFloat);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _bloomFboB);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _bloomTexB, 0);

        // 3. LDR Export FBO (Rgba8)
        _exportFbo = GL.GenFramebuffer();
        _exportColorTex = CreateTexture2D(width, height, PixelInternalFormat.Rgba8, PixelType.UnsignedByte);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _exportFbo);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _exportColorTex, 0);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private static int CreateTexture2D(int w, int h, PixelInternalFormat internalFmt, PixelType type)
    {
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, internalFmt, w, h, 0, GlPixelFormat.Rgba, type, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return tex;
    }

    private void DeleteOffscreenBuffers()
    {
        if (_hdrFbo != 0) { GL.DeleteFramebuffer(_hdrFbo); _hdrFbo = 0; }
        if (_hdrColorTex != 0) { GL.DeleteTexture(_hdrColorTex); _hdrColorTex = 0; }
        if (_hdrDepthRbo != 0) { GL.DeleteRenderbuffer(_hdrDepthRbo); _hdrDepthRbo = 0; }
        if (_bloomFboA != 0) { GL.DeleteFramebuffer(_bloomFboA); _bloomFboA = 0; }
        if (_bloomTexA != 0) { GL.DeleteTexture(_bloomTexA); _bloomTexA = 0; }
        if (_bloomFboB != 0) { GL.DeleteFramebuffer(_bloomFboB); _bloomFboB = 0; }
        if (_bloomTexB != 0) { GL.DeleteTexture(_bloomTexB); _bloomTexB = 0; }
        if (_exportFbo != 0) { GL.DeleteFramebuffer(_exportFbo); _exportFbo = 0; }
        if (_exportColorTex != 0) { GL.DeleteTexture(_exportColorTex); _exportColorTex = 0; }
    }

    private void ClearUploadedAssets()
    {
        foreach (var asset in _gpuAssets.Values)
        {
            foreach (var b in asset.Opaque) { GL.DeleteBuffer(b.Vbo); GL.DeleteVertexArray(b.Vao); }
            foreach (var b in asset.Transparent) { GL.DeleteBuffer(b.Vbo); GL.DeleteVertexArray(b.Vao); }
        }
        _gpuAssets.Clear();
    }

    private static void AddMeshVert(List<float> list, Vec3 p, Vec3 n, Vec2 uv)
    {
        list.Add((float)p.X); list.Add((float)p.Y); list.Add((float)p.Z);
        list.Add((float)n.X); list.Add((float)n.Y); list.Add((float)n.Z);
        list.Add((float)uv.X); list.Add((float)uv.Y);
    }

    private static int CompileProgram(string vertSrc, string fragSrc)
    {
        int vs = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vs, vertSrc);
        GL.CompileShader(vs);
        GL.GetShader(vs, ShaderParameter.CompileStatus, out int vOk);
        if (vOk == 0) throw new InvalidOperationException("Film vertex shader error: " + GL.GetShaderInfoLog(vs));

        int fs = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fs, fragSrc);
        GL.CompileShader(fs);
        GL.GetShader(fs, ShaderParameter.CompileStatus, out int fOk);
        if (fOk == 0) throw new InvalidOperationException("Film fragment shader error: " + GL.GetShaderInfoLog(fs));

        int prog = GL.CreateProgram();
        GL.AttachShader(prog, vs);
        GL.AttachShader(prog, fs);
        GL.LinkProgram(prog);
        GL.GetProgram(prog, GetProgramParameterName.LinkStatus, out int pOk);
        if (pOk == 0) throw new InvalidOperationException("Film shader link error: " + GL.GetProgramInfoLog(prog));

        GL.DeleteShader(vs);
        GL.DeleteShader(fs);
        return prog;
    }

    public void Dispose()
    {
        ClearUploadedAssets();
        DeleteOffscreenBuffers();
        _textures.Dispose();
        if (!_initialized) return;
        GL.DeleteBuffer(_vfxVbo);
        GL.DeleteVertexArray(_vfxVao);
        GL.DeleteBuffer(_decalVbo);
        GL.DeleteVertexArray(_decalVao);
        GL.DeleteVertexArray(_fullscreenVao);
        GL.DeleteProgram(_skyProgram);
        GL.DeleteProgram(_meshProgram);
        GL.DeleteProgram(_decalProgram);
        GL.DeleteProgram(_vfxQuadProgram);
        GL.DeleteProgram(_brightProgram);
        GL.DeleteProgram(_blurProgram);
        GL.DeleteProgram(_compositeProgram);
        _initialized = false;
    }

    // =========================================================================
    // GLSL 330 CORE SHADERS (3D Starfield, HDR PBR Mesh, Additive VFX, Bloom)
    // =========================================================================

    private const string FullscreenVertSrc = """
        #version 330 core
        out vec2 vUv;
        void main() {
            vec2 pos = vec2((gl_VertexID == 1) ? 3.0 : -1.0, (gl_VertexID == 2) ? 3.0 : -1.0);
            vUv = pos * 0.5 + 0.5;
            gl_Position = vec4(pos, 0.9999, 1.0);
        }
        """;

    private const string SkyFragSrc = """
        #version 330 core
        in vec2 vUv;
        out vec4 FragColor;

        uniform vec3 uCamFwd;
        uniform vec3 uCamRight;
        uniform vec3 uCamUp;
        uniform vec2 uTanHalf;
        uniform float uAtmoBlend;
        uniform vec3 uSunDir;
        uniform vec3 uSunCol;
        uniform vec3 uSkyZenith;
        uniform vec3 uSkyHorizon;
        uniform vec2 uCloudTime; // x = coverage, y = timeSeconds

        float hash31(vec3 p) {
            p = fract(p * vec3(443.8975, 397.2973, 491.1871));
            p += dot(p, p.yxz + 19.19);
            return fract((p.x + p.y) * p.z);
        }

        float noise3(vec3 p) {
            vec3 i = floor(p);
            vec3 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = hash31(i + vec3(0,0,0));
            float n100 = hash31(i + vec3(1,0,0));
            float n010 = hash31(i + vec3(0,1,0));
            float n110 = hash31(i + vec3(1,1,0));
            float n001 = hash31(i + vec3(0,0,1));
            float n101 = hash31(i + vec3(1,0,1));
            float n011 = hash31(i + vec3(0,1,1));
            float n111 = hash31(i + vec3(1,1,1));
            float nx00 = mix(n000, n100, f.x);
            float nx10 = mix(n010, n110, f.x);
            float nx01 = mix(n001, n101, f.x);
            float nx11 = mix(n011, n111, f.x);
            return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
        }

        float fbm(vec3 p) {
            float v = 0.0;
            float a = 0.5;
            for (int i = 0; i < 4; i++) {
                v += a * noise3(p);
                p *= 2.04;
                a *= 0.5;
            }
            return v;
        }

        vec3 starLayer(vec3 dir, float scale, float threshold, float intensity) {
            vec3 cell = floor(dir * scale);
            vec3 f = fract(dir * scale) - 0.5;
            float h = hash31(cell);
            if (h < threshold) return vec3(0.0);
            vec3 jitter = vec3(hash31(cell + 11.3), hash31(cell + 27.1), hash31(cell + 43.7)) - 0.5;
            float d = length(f - jitter * 0.55);
            float core = smoothstep(0.24, 0.0, d);
            float bright = smoothstep(threshold, 1.0, h);
            vec3 starTint = mix(vec3(0.75, 0.88, 1.0), vec3(1.0, 0.90, 0.78), fract(h * 97.3));
            return starTint * core * core * (0.4 + 1.8 * bright) * intensity;
        }

        void main() {
            vec2 ndc = vUv * 2.0 - 1.0;
            vec3 dir = normalize(uCamFwd + uCamRight * (ndc.x * uTanHalf.x) + uCamUp * (ndc.y * uTanHalf.y));

            // Deep space cosmic background + subtle swirling indigo/teal galactic nebula!
            float neb1 = fbm(dir * 2.6 + vec3(1.2, -0.4, 2.1));
            float neb2 = fbm(dir * 5.2 + vec3(-2.0, 1.5, 0.7));
            float band = exp(-abs(dir.y * 2.4 + (neb1 - 0.5) * 1.4) * 2.2);

            vec3 col = vec3(0.008, 0.012, 0.026);
            col += vec3(0.025, 0.048, 0.110) * smoothstep(0.35, 0.85, neb1) * (0.45 + 0.85 * band);
            col += vec3(0.055, 0.028, 0.095) * smoothstep(0.50, 0.90, neb2) * band * 0.55;
            col += vec3(0.020, 0.075, 0.105) * smoothstep(0.55, 0.92, neb1 * neb2 * 1.8) * 0.60;

            // Subtle distant warm-white sun rim glow in upper-right sky
            vec3 sunDir = normalize(vec3(0.65, 0.60, 0.45));
            float sunDot = max(dot(dir, sunDir), 0.0);
            col += vec3(0.95, 0.90, 0.82) * pow(sunDot, 160.0) * 1.45;
            col += vec3(0.18, 0.28, 0.48) * pow(sunDot, 12.0) * 0.25;

            // Two-tier crisp 3D starfield
            col += starLayer(dir, 145.0, 0.992, 1.55);
            col += starLayer(dir, 280.0, 0.995, 1.15);

            if (uAtmoBlend > 0.005) {
                // Procedural Atmospheric Sky Dome (Rayleigh gradient, Mie solar glow, drifting volumetric cloud canopy!)
                float h = clamp(dir.y, -0.25, 1.0);
                float horizonPow = pow(1.0 - max(h, 0.0), 2.35);
                vec3 atmoCol = mix(uSkyZenith, uSkyHorizon, horizonPow);

                // Warm ground haze below horizon
                if (dir.y < 0.0) {
                    atmoCol = mix(uSkyHorizon * 0.92, uSkyHorizon * 0.45, clamp(-dir.y * 4.0, 0.0, 1.0));
                }

                // Sun disc & golden Mie atmospheric scattering halo
                vec3 sDir = normalize(uSunDir);
                float sDot = max(dot(dir, sDir), 0.0);
                atmoCol += uSunCol * pow(sDot, 8.0) * 0.42;
                atmoCol += uSunCol * pow(sDot, 64.0) * 0.85;
                atmoCol += vec3(1.0, 0.98, 0.92) * smoothstep(0.9982, 0.9994, sDot) * 4.5;

                // Animated multi-layered drifting sky clouds projected onto upper sky hemisphere!
                if (dir.y > 0.025 && uCloudTime.x > 0.02) {
                    vec2 cUv = dir.xz / (dir.y + 0.14);
                    vec3 cp = vec3(cUv * 0.55 + vec2(uCloudTime.y * 0.018, uCloudTime.y * 0.008), 1.4);
                    float c1 = fbm(cp);
                    float c2 = fbm(cp * 2.4 + vec3(4.2, -1.7, 0.5));
                    float density = smoothstep(0.66 - uCloudTime.x * 0.34, 0.86, c1 * 0.72 + c2 * 0.36);
                    float horizonFade = smoothstep(0.025, 0.24, dir.y);
                    // Sunlit golden cloud rims + soft slate underside shading
                    vec3 cloudLit = mix(vec3(0.74, 0.78, 0.84), uSunCol * 1.18 + vec3(0.28), smoothstep(0.25, 0.85, sDot * 0.7 + c2 * 0.5));
                    atmoCol = mix(atmoCol, cloudLit, density * horizonFade * 0.84);
                }

                col = mix(col, atmoCol, uAtmoBlend);
            }

            FragColor = vec4(col, 1.0);
        }
        """;

    private const string MeshVertSrc = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aNorm;
        layout(location = 2) in vec2 aUv;

        uniform mat4 uVP;
        uniform mat4 uModel;

        out vec3 vWorldPos;
        out vec3 vNormal;
        out vec2 vUv;

        void main() {
            vec4 worldPos = uModel * vec4(aPos, 1.0);
            vWorldPos = worldPos.xyz;
            vNormal = normalize(mat3(uModel) * aNorm);
            vUv = aUv;
            gl_Position = uVP * worldPos;
        }
        """;

    private const string MeshFragSrc = """
        #version 330 core
        in vec3 vWorldPos;
        in vec3 vNormal;
        in vec2 vUv;
        out vec4 FragColor;

        uniform vec3 uEye;
        uniform vec4 uColor;
        uniform vec3 uPbr;
        uniform sampler2D uTex;
        uniform int uHasTex;
        uniform vec2 uTile;
        uniform vec3 uEmissiveOverride; // x = multiplier, y = additive emissive, z = per-mat albedo scale
        uniform vec4 uEmissiveTint;     // rgb = tint color, a = blend factor
        uniform vec2 uGlobalScales;     // x = global emissive scale, y = global albedo scale

        uniform int uLightCount;
        uniform vec4 uLightPosRange[4];
        uniform vec4 uLightColInt[4];
        uniform float uAtmoBlend;
        uniform vec3 uSunDir;
        uniform vec3 uSunCol;
        uniform vec4 uFogColDens; // rgb = fog color, a = exponential fog density
        uniform vec3 uAtmoExtra;  // x = ambient scale, y = fog height falloff, z = volumetric light-in-fog scatter

        const float PI = 3.14159265359;

        float DistributionGGX(vec3 N, vec3 H, float rough) {
            float a = rough * rough;
            float a2 = a * a;
            float NdotH = max(dot(N, H), 0.0);
            float denom = (NdotH * NdotH * (a2 - 1.0) + 1.0);
            return a2 / max(PI * denom * denom, 0.0001);
        }

        float GeometrySmith(float NdotV, float NdotL, float rough) {
            float r = rough + 1.0;
            float k = (r * r) / 8.0;
            float ggx1 = NdotV / (NdotV * (1.0 - k) + k);
            float ggx2 = NdotL / (NdotL * (1.0 - k) + k);
            return ggx1 * ggx2;
        }

        vec3 EvalPbrLight(vec3 N, vec3 V, vec3 L, vec3 lightCol, vec3 albedo, float rough, float metal, vec3 F0) {
            vec3 H = normalize(V + L);
            float NdotL = max(dot(N, L), 0.0);
            float NdotV = max(dot(N, V), 0.001);
            float D = DistributionGGX(N, H, rough);
            float G = GeometrySmith(NdotV, NdotL, rough);
            vec3 F = F0 + (1.0 - F0) * pow(clamp(1.0 - max(dot(H, V), 0.0), 0.0, 1.0), 5.0);
            vec3 spec = (D * G * F) / max(4.0 * NdotV * NdotL, 0.001);
            vec3 kD = (vec3(1.0) - F) * (1.0 - metal);
            return (kD * albedo / PI + spec) * lightCol * NdotL;
        }

        void main() {
            vec3 N = normalize(vNormal);
            if (!gl_FrontFacing) N = -N;
            vec3 V = normalize(uEye - vWorldPos);

            vec4 texSample = (uHasTex == 1) ? texture(uTex, vUv * uTile) : vec4(1.0);
            vec3 baseColor = ((uHasTex == 1) ? texSample.rgb : uColor.rgb) * (uEmissiveOverride.z * uGlobalScales.y);
            float alpha = uColor.a * ((uHasTex == 1) ? texSample.a : 1.0);
            if (alpha < 0.02) discard;
            float rough = clamp(uPbr.x, 0.06, 0.98);
            float metal = clamp(uPbr.y, 0.0, 1.0);
            float emissive = (uPbr.z * uEmissiveOverride.x * uGlobalScales.x) + uEmissiveOverride.y;

            vec3 albedo = pow(baseColor, vec3(2.2));
            vec3 F0 = mix(vec3(0.04), albedo, metal);

            // Dramatic space lighting OR warm golden-hour / low-light foggy atmospheric sunlight + sky hemisphere!
            float ambSc = mix(1.0, clamp(uAtmoExtra.x, 0.08, 1.5), uAtmoBlend);
            vec3 Lo = vec3(0.0);
            vec3 keyDir = normalize(mix(vec3(0.65, 0.60, 0.45), normalize(uSunDir), uAtmoBlend));
            vec3 keyCol = mix(vec3(3.3, 3.1, 2.85), uSunCol * 3.85, uAtmoBlend);
            vec3 fillCol = mix(vec3(0.60, 1.00, 1.75), vec3(0.72, 0.92, 1.25) * ambSc, uAtmoBlend);
            vec3 bounceCol = mix(vec3(0.85, 1.35, 2.15), vec3(0.65, 0.52, 0.40) * ambSc, uAtmoBlend);
            Lo += EvalPbrLight(N, V, keyDir, keyCol, albedo, rough, metal, F0);
            Lo += EvalPbrLight(N, V, normalize(vec3(-0.75, 0.25, -0.55)), fillCol, albedo, rough, metal, F0);
            Lo += EvalPbrLight(N, V, normalize(vec3(-0.20, -0.45, -0.85)), bounceCol, albedo, rough, metal, F0);

            // Dynamic local point lights from engines, headlights, taillights, explosions & missiles!
            for (int i = 0; i < uLightCount; i++) {
                vec3 toL = uLightPosRange[i].xyz - vWorldPos;
                float dist = length(toL);
                float range = max(uLightPosRange[i].w, 0.1);
                if (dist < range) {
                    vec3 L = toL / max(dist, 0.001);
                    float atten = 1.0 - (dist / range);
                    atten = atten * atten;
                    Lo += EvalPbrLight(N, V, L, uLightColInt[i].rgb * uLightColInt[i].w * atten, albedo, rough, metal, F0);
                }
            }

            vec3 R = reflect(-V, N);
            float skyT = clamp(R.y * 0.5 + 0.5, 0.0, 1.0);
            vec3 spaceEnv = mix(vec3(0.03, 0.05, 0.10), vec3(0.24, 0.36, 0.58), skyT);
            vec3 atmoEnv  = mix(vec3(0.22, 0.18, 0.14), vec3(0.45, 0.68, 0.96), skyT) * ambSc;
            vec3 envCol   = mix(spaceEnv, atmoEnv, uAtmoBlend);
            float fresnel = pow(1.0 - max(dot(N, V), 0.0), 4.0);
            vec3 spaceAmb = mix(vec3(0.055, 0.075, 0.12), vec3(0.16, 0.21, 0.28), N.y * 0.5 + 0.5);
            vec3 atmoAmb  = mix(vec3(0.22, 0.18, 0.14), vec3(0.32, 0.44, 0.62), N.y * 0.5 + 0.5) * ambSc;
            vec3 ambient = albedo * (1.0 - metal * 0.65) * mix(spaceAmb, atmoAmb, uAtmoBlend);
            vec3 iblSpec = envCol * mix(F0, vec3(1.0), fresnel) * (1.0 - rough * 0.70) * (0.45 + 0.78 * metal);

            // Dynamic tinted emissive glow!
            vec3 emCol = mix(albedo, uEmissiveTint.rgb, uEmissiveTint.a);
            float texGlowMask = 1.0;
            if (uHasTex == 1 && uEmissiveOverride.y > 0.05 && uPbr.z < 0.25) {
                float blueDominance = clamp((baseColor.b + baseColor.g * 0.7 - baseColor.r * 1.4), 0.0, 1.0);
                texGlowMask = smoothstep(0.12, 0.55, blueDominance);
            }
            vec3 hdr = ambient + Lo + iblSpec + emCol * emissive * texGlowMask * 1.35;

            // Height-aware volumetric atmospheric fog + dynamic point-light in-scattering (headlights/taillights/blasts!)
            if (uFogColDens.a > 0.00001) {
                vec3 rayVec = vWorldPos - uEye;
                float dist = length(rayVec);
                vec3 rayDir = rayVec / max(dist, 0.001);
                float hFalloff = max(uAtmoExtra.y, 0.0005);
                float avgY = max(0.5 * (uEye.y + vWorldPos.y), 0.0);
                float heightAtten = exp(-avgY * hFalloff);
                float fogFactor = 1.0 - exp(-dist * uFogColDens.a * (0.45 + 0.85 * heightAtten));
                vec3 fogLinear = pow(uFogColDens.rgb, vec3(2.0)) * 0.92;
                hdr = mix(hdr, fogLinear, clamp(fogFactor * 0.88, 0.0, 0.88));

                // Analytical volumetric fog glow along the view ray through each dynamic point light!
                if (uAtmoExtra.z > 0.01 && uLightCount > 0) {
                    vec3 volGlow = vec3(0.0);
                    for (int i = 0; i < uLightCount; i++) {
                        vec3 lPos = uLightPosRange[i].xyz;
                        float lRange = max(uLightPosRange[i].w, 1.0);
                        float tClosest = clamp(dot(lPos - uEye, rayDir), 0.0, dist);
                        vec3 pClosest = uEye + rayDir * tClosest;
                        float dPerp = length(lPos - pClosest);
                        if (dPerp < lRange) {
                            float falloff = 1.0 - (dPerp / lRange);
                            float pathInSphere = clamp(dist / lRange, 0.10, 1.0);
                            vec3 contrib = uLightColInt[i].rgb * min(uLightColInt[i].w, 36.0) * (falloff * falloff * falloff) * pathInSphere * 0.0055;
                            volGlow += min(contrib, vec3(0.28));
                        }
                    }
                    hdr += volGlow * uAtmoExtra.z;
                }
            }

            FragColor = vec4(hdr, alpha);
        }
        """;

    private const string DecalVertSrc = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aNorm;
        layout(location = 2) in vec2 aUv;

        uniform mat4 uVP;
        out vec3 vNormal;
        out vec2 vUv;

        void main() {
            vNormal = aNorm;
            vUv = aUv;
            gl_Position = uVP * vec4(aPos, 1.0);
        }
        """;

    private const string DecalFragSrc = """
        #version 330 core
        in vec3 vNormal;
        in vec2 vUv;
        out vec4 FragColor;

        uniform sampler2D uTex;
        uniform vec2 uOpacityHeat; // x = opacity, y = molten ember heat glow (0..1)

        void main() {
            vec4 s = texture(uTex, vUv);
            float a = s.a * uOpacityHeat.x;
            if (a < 0.02) discard;

            // Detect hot orange/yellow molten ember pixels in the battle-damage sticker texture!
            float hotMask = smoothstep(0.35, 0.78, s.r - s.b * 1.4);
            vec3 N = normalize(vNormal);
            float ndl = max(dot(N, normalize(vec3(0.65, 0.60, 0.45))), 0.12);

            vec3 soot = pow(s.rgb, vec3(2.2)) * (0.28 + 0.85 * ndl);
            vec3 molten = vec3(1.0, 0.44, 0.06) * (0.8 + 4.8 * uOpacityHeat.y);
            vec3 rgb = mix(soot, molten, hotMask * clamp(uOpacityHeat.y * 1.25, 0.0, 1.0));
            FragColor = vec4(rgb, a);
        }
        """;

    private const string VfxVertSrc = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec2 aUv;
        layout(location = 2) in vec4 aCol;
        layout(location = 3) in vec2 aModeCore;

        uniform mat4 uVP;
        out vec2 vUv;
        out vec4 vCol;
        out vec2 vModeCore;

        void main() {
            vUv = aUv;
            vCol = aCol;
            vModeCore = aModeCore;
            gl_Position = uVP * vec4(aPos, 1.0);
        }
        """;

    private const string VfxFragSrc = """
        #version 330 core
        in vec2 vUv;
        in vec4 vCol;
        in vec2 vModeCore;
        out vec4 FragColor;
        uniform float uTime;

        void main() {
            float mode = vModeCore.x;
            float coreWhite = vModeCore.y;

            if (mode > 2.5) {
                // Mode 3: Translucent convective atmospheric jet-exhaust heat shimmer ripples!
                vec2 p = vUv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 > 1.0) discard;
                float ripple = 0.55 + 0.45 * sin(p.x * 18.0 + uTime * 34.0 + sin(p.y * 14.0 - uTime * 22.0) * 2.4);
                float edge = pow(1.0 - r2, 1.4) * smoothstep(0.0, 0.35, r2 + 0.15);
                vec3 tint = mix(vCol.rgb, vec3(0.92, 0.96, 1.0), ripple * 0.45);
                FragColor = vec4(tint, vCol.a * edge * (0.45 + 0.55 * ripple));
            } else if (mode > 1.5) {
                // Mode 2: Alpha-blended soft billowing dark smoke & vacuum atmosphere vapor cloud!
                vec2 p = vUv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 > 1.0) discard;
                float cloud = pow(1.0 - r2, 1.65);
                FragColor = vec4(vCol.rgb, vCol.a * cloud);
            } else if (mode < 0.5) {
                // Mode 0: Soft glowing volumetric particle orb / stretched plasma spark!
                vec2 p = vUv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 > 1.0) discard;
                float halo = exp(-r2 * 4.2) * (1.0 - r2);
                float core = exp(-r2 * 16.0);
                vec3 rgb = mix(vCol.rgb, vec3(1.0, 0.98, 0.95), core * coreWhite);
                // HDR energy boost so particles bloom gorgeously!
                rgb *= (1.45 + core * 2.4 * coreWhite);
                FragColor = vec4(rgb, vCol.a * halo);
            } else {
                // Mode 1: Volumetric laser/railgun beam, shockwave ring, or crackling gauss arc ribbon!
                float across = abs(vUv.x * 2.0 - 1.0);
                float edgeSoft = exp(-across * across * 3.8) * (1.0 - across);
                float core = exp(-across * across * 18.0);
                // Subtle tip taper along vUv.y so beams feel aerodynamic & glowing
                float endSoft = smoothstep(0.0, 0.05, vUv.y) * smoothstep(1.0, 0.94, vUv.y);
                float mask = edgeSoft * mix(0.65, 1.0, endSoft);
                vec3 rgb = mix(vCol.rgb, vec3(1.0, 0.99, 1.0), core * coreWhite);
                rgb *= (1.65 + core * 3.2 * coreWhite);
                FragColor = vec4(rgb, vCol.a * mask);
            }
        }
        """;

    private const string BrightFragSrc = """
        #version 330 core
        in vec2 vUv;
        out vec4 FragColor;
        uniform sampler2D uHdrTex;

        void main() {
            vec3 c = texture(uHdrTex, vUv).rgb;
            float lum = dot(c, vec3(0.2126, 0.7152, 0.0722));
            float soft = smoothstep(0.75, 1.45, lum);
            FragColor = vec4(c * soft, 1.0);
        }
        """;

    private const string BlurFragSrc = """
        #version 330 core
        in vec2 vUv;
        out vec4 FragColor;
        uniform sampler2D uSrcTex;
        uniform vec2 uDir;

        void main() {
            const float w[5] = float[](0.227027, 0.1945946, 0.1216216, 0.054054, 0.016216);
            vec3 sum = texture(uSrcTex, vUv).rgb * w[0];
            for (int i = 1; i < 5; i++) {
                vec2 off = uDir * float(i);
                sum += texture(uSrcTex, vUv + off).rgb * w[i];
                sum += texture(uSrcTex, vUv - off).rgb * w[i];
            }
            FragColor = vec4(sum, 1.0);
        }
        """;

    private const string CompositeFragSrc = """
        #version 330 core
        in vec2 vUv;
        out vec4 FragColor;

        uniform sampler2D uHdrTex;
        uniform sampler2D uBloomTex;
        uniform float uExposure;
        uniform float uFlash;

        void main() {
            vec3 hdr = texture(uHdrTex, vUv).rgb;
            vec3 bloom = texture(uBloomTex, vUv).rgb;
            vec3 col = (hdr + bloom * 0.72) * uExposure;
            // Subtle heroic blue-white camera flash on Spinal MAC blast
            col += vec3(0.55, 0.85, 1.0) * uFlash;

            // ACES Filmic tonemapping
            col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
            col = pow(clamp(col, 0.0, 1.0), vec3(1.0 / 2.2));

            // Subtle cinema vignette
            float d = length((vUv - 0.5) * vec2(1.18, 1.0));
            col *= mix(1.0, 0.80, smoothstep(0.45, 0.98, d));

            FragColor = vec4(col, 1.0);
        }
        """;
}

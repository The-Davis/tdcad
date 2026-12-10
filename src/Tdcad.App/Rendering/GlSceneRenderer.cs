using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using GlPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;
using Tdcad.Core.Scene;

namespace Tdcad.App.Rendering;

public sealed class ClipPlaneSettings
{
    public bool Enabled { get; set; }
    public int Axis { get; set; } = 0; // 0=X, 1=Y, 2=Z
    public double Position { get; set; } = 0.0;
    public bool Invert { get; set; }
}

/// <summary>
/// Context-independent CPU render batches shared across all viewports and detached windows.
/// Built once whenever the document geometry or selection changes.
/// </summary>
public sealed class SceneRenderData
{
    public sealed class TriBatch
    {
        public required MaterialDef Material;
        public float Alpha;
        public bool Selected;
        public bool IsTransparent => Alpha < 0.99f;
        public float[] Vertices = []; // pos(3), normal(3), uv(2) = 8 floats/vert
        public Vec3 Centroid;
    }

    public string? BaseDir { get; }
    public BBox Bounds { get; }
    public List<TriBatch> OpaqueBatches { get; } = [];
    public List<TriBatch> TransparentBatches { get; } = [];
    public float[] EdgeLineVerts { get; }
    public float[] SelectedLineVerts { get; }
    public float[] PointLineVerts { get; }

    public SceneRenderData(BuiltScene scene, string? baseDir, IReadOnlySet<int> selectedLines)
    {
        BaseDir = baseDir;
        Bounds = scene.TotalBounds;

        var batchMap = new Dictionary<(string Mat, int AlphaKey, bool Sel), (TriBatch Batch, List<float> Verts, Vec3 Sum, int Count)>();

        foreach (var tri in scene.Triangles)
        {
            bool sel = selectedLines.Contains(tri.SourceLineNumber);
            int alphaKey = (int)System.Math.Round(tri.EffectiveAlpha * 100);
            var key = (tri.MaterialName, alphaKey, sel);

            if (!batchMap.TryGetValue(key, out var entry))
            {
                var mat = scene.Materials.TryGetValue(tri.MaterialName, out var m) ? m : new MaterialDef();
                entry = (new TriBatch { Material = mat, Alpha = alphaKey / 100f, Selected = sel }, [], Vec3.Zero, 0);
            }

            AddTriVert(entry.Verts, tri.P0, tri.Normal0, tri.Uv0);
            AddTriVert(entry.Verts, tri.P1, tri.Normal1, tri.Uv1);
            AddTriVert(entry.Verts, tri.P2, tri.Normal2, tri.Uv2);
            entry.Sum += (tri.P0 + tri.P1 + tri.P2) / 3.0;
            entry.Count++;
            batchMap[key] = entry;
        }

        foreach (var entry in batchMap.Values)
        {
            entry.Batch.Vertices = entry.Verts.ToArray();
            entry.Batch.Centroid = entry.Count > 0 ? entry.Sum / entry.Count : Vec3.Zero;
            if (entry.Batch.IsTransparent)
                TransparentBatches.Add(entry.Batch);
            else
                OpaqueBatches.Add(entry.Batch);
        }

        var edgeList = new List<float>(scene.Lines.Count * 14);
        var selList = new List<float>();
        foreach (var ln in scene.Lines)
        {
            bool sel = selectedLines.Contains(ln.SourceLineNumber);
            if (sel)
            {
                AddLineVert(selList, ln.P0, 1.0f, 0.68f, 0.12f, 1.0f);
                AddLineVert(selList, ln.P1, 1.0f, 0.68f, 0.12f, 1.0f);
            }
            else if (ln.IsExplicitLine)
            {
                var mat = scene.Materials.TryGetValue(ln.MaterialName, out var m) ? m : new MaterialDef();
                AddLineVert(edgeList, ln.P0, mat.Color.R, mat.Color.G, mat.Color.B, 1.0f);
                AddLineVert(edgeList, ln.P1, mat.Color.R, mat.Color.G, mat.Color.B, 1.0f);
            }
            else
            {
                AddLineVert(edgeList, ln.P0, 0.08f, 0.10f, 0.14f, 0.78f);
                AddLineVert(edgeList, ln.P1, 0.08f, 0.10f, 0.14f, 0.78f);
            }
        }
        EdgeLineVerts = edgeList.ToArray();
        SelectedLineVerts = selList.ToArray();

        var ptList = new List<float>(scene.Points.Count * 42);
        foreach (var pt in scene.Points)
        {
            bool sel = selectedLines.Contains(pt.SourceLineNumber);
            float r = sel ? 1.0f : 0.25f, g = sel ? 0.72f : 0.92f, b = sel ? 0.15f : 1.0f;
            double s = sel ? 0.35 : 0.22;
            AddLineVert(ptList, pt.Position - Vec3.UnitX * s, r, g, b, 1f);
            AddLineVert(ptList, pt.Position + Vec3.UnitX * s, r, g, b, 1f);
            AddLineVert(ptList, pt.Position - Vec3.UnitY * s, r, g, b, 1f);
            AddLineVert(ptList, pt.Position + Vec3.UnitY * s, r, g, b, 1f);
            AddLineVert(ptList, pt.Position - Vec3.UnitZ * s, r, g, b, 1f);
            AddLineVert(ptList, pt.Position + Vec3.UnitZ * s, r, g, b, 1f);
        }
        PointLineVerts = ptList.ToArray();
    }

    private static void AddTriVert(List<float> list, Vec3 p, Vec3 n, Vec2 uv)
    {
        list.Add((float)p.X); list.Add((float)p.Y); list.Add((float)p.Z);
        list.Add((float)n.X); list.Add((float)n.Y); list.Add((float)n.Z);
        list.Add((float)uv.X); list.Add((float)uv.Y);
    }

    private static void AddLineVert(List<float> list, Vec3 p, float r, float g, float b, float a)
    {
        list.Add((float)p.X); list.Add((float)p.Y); list.Add((float)p.Z);
        list.Add(r); list.Add(g); list.Add(b); list.Add(a);
    }
}

/// <summary>
/// Per-viewport OpenGL 3.3 Core renderer. Each GLWpfControl owns its own GlSceneRenderer instance
/// so shaders, VAOs, VBOs, and textures are always created and bound in that control's own OpenGL context.
/// </summary>
public sealed class GlSceneRenderer : IDisposable
{
    private bool _initialized;
    private int _surfaceProgram;
    private int _lineProgram;
    private int _bgProgram;

    private int _triVao, _triVbo;
    private int _lineVao, _lineVbo;
    private int _bgVao;

    private readonly TextureManager _textures = new();

    public void EnsureInitialized()
    {
        if (_initialized) return;

        _surfaceProgram = CompileProgram(SurfaceVertSrc, SurfaceFragSrc);
        _lineProgram = CompileProgram(LineVertSrc, LineFragSrc);
        _bgProgram = CompileProgram(BgVertSrc, BgFragSrc);

        _triVao = GL.GenVertexArray();
        _triVbo = GL.GenBuffer();
        GL.BindVertexArray(_triVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _triVbo);
        int stride = 8 * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));

        _lineVao = GL.GenVertexArray();
        _lineVbo = GL.GenBuffer();
        GL.BindVertexArray(_lineVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);
        int lStride = 7 * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, lStride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, lStride, 3 * sizeof(float));

        _bgVao = GL.GenVertexArray();
        GL.BindVertexArray(0);

        _initialized = true;
    }

    public void RenderViewport(
        SceneRenderData? data,
        ViewportCamera camera,
        int pixelWidth,
        int pixelHeight,
        ClipPlaneSettings? clipPlane,
        FacePickHit? activeWorkplane,
        bool showGrid = true,
        bool transparentBackground = false,
        DesignModeProfile? modeProfile = null,
        ReferenceOverlayData? referenceOverlay = null,
        bool showSelection = true)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0) return;
        EnsureInitialized();

        GL.Viewport(0, 0, pixelWidth, pixelHeight);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        double aspect = pixelWidth / (double)pixelHeight;

        if (transparentBackground)
        {
            GL.ClearColor(0f, 0f, 0f, 0f);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }
        else
        {
            GL.Clear(ClearBufferMask.DepthBufferBit);
            DrawBackground(camera, data, aspect);
        }

        Mat4 view = camera.GetViewMatrix();
        Mat4 proj = camera.GetProjectionMatrix(aspect);
        Mat4 vp = proj * view;
        float[] vpArr = vp.ToColumnMajorFloatArray();
        camera.GetCameraVectors(out var eye, out _, out _, out _);

        if (showGrid && (camera.DisplayMode != DisplayMode.CoolRender || camera.CoolStyle == CoolRenderStyle.Blueprint))
            DrawReferenceGrid(vpArr, camera, modeProfile);

        if (activeWorkplane is not null && camera.DisplayMode != DisplayMode.CoolRender)
            DrawWorkplaneGizmo(vpArr, activeWorkplane);

        if (data is not null)
        {
            if (camera.DisplayMode != DisplayMode.Wireframe)
                DrawTriangleBatches(data, vpArr, eye, camera, clipPlane, showSelection);

            DrawLinesAndMarkers(data, vpArr, camera, showSelection);
        }

        if (referenceOverlay is not null && camera.DisplayMode != DisplayMode.CoolRender)
            DrawReferenceOverlay(vpArr, eye, referenceOverlay);

        GL.BindVertexArray(0);
        GL.UseProgram(0);
    }

    public void CaptureSnapshotPng(
        string outputPath,
        SceneRenderData? data,
        ViewportCamera camera,
        int width,
        int height,
        ClipPlaneSettings? clipPlane,
        bool transparentBackground)
    {
        EnsureInitialized();

        GL.GetInteger(GetPName.FramebufferBinding, out int prevFbo);
        int fbo = GL.GenFramebuffer();
        int colorTex = GL.GenTexture();
        int depthRbo = GL.GenRenderbuffer();

        try
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);

            GL.BindTexture(TextureTarget.Texture2D, colorTex);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0, GlPixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, colorTex, 0);

            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depthRbo);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Depth24Stencil8, width, height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment, RenderbufferTarget.Renderbuffer, depthRbo);

            RenderViewport(data, camera, width, height, clipPlane, null, showGrid: false, transparentBackground: transparentBackground, showSelection: false);
            GL.Finish();

            byte[] rgba = new byte[width * height * 4];
            GL.ReadPixels(0, 0, width, height, GlPixelFormat.Bgra, PixelType.UnsignedByte, rgba);

            int stride = width * 4;
            byte[] flipped = new byte[rgba.Length];
            for (int y = 0; y < height; y++)
                System.Buffer.BlockCopy(rgba, (height - 1 - y) * stride, flipped, y * stride, stride);

            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, flipped, stride);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(outputPath);
            encoder.Save(fs);
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, prevFbo);
            GL.DeleteRenderbuffer(depthRbo);
            GL.DeleteTexture(colorTex);
            GL.DeleteFramebuffer(fbo);
        }
    }

    private void DrawBackground(ViewportCamera camera, SceneRenderData? data, double aspect)
    {
        GL.Disable(EnableCap.DepthTest);
        GL.DepthMask(false);
        GL.UseProgram(_bgProgram);

        int mode = 0;
        if (camera.DisplayMode == DisplayMode.CoolRender)
        {
            mode = camera.CoolStyle switch
            {
                CoolRenderStyle.SpaceStudio => 1,
                CoolRenderStyle.HangarBay => 2,
                CoolRenderStyle.Blueprint => 3,
                CoolRenderStyle.ClayModel => 4,
                CoolRenderStyle.GroundOutdoor => 5,
                _ => 1
            };
        }
        GL.Uniform1(GL.GetUniformLocation(_bgProgram, "uBgMode"), mode);

        if (mode == 5)
        {
            camera.GetCameraVectors(out var eye, out var fwd, out var right, out var up);
            double tanHalfY = System.Math.Tan(camera.FovDeg * System.Math.PI / 360.0);
            double tanHalfX = tanHalfY * System.Math.Max(0.1, aspect);
            GL.Uniform3(GL.GetUniformLocation(_bgProgram, "uCamEye"), (float)eye.X, (float)eye.Y, (float)eye.Z);
            GL.Uniform3(GL.GetUniformLocation(_bgProgram, "uCamFwd"), (float)fwd.X, (float)fwd.Y, (float)fwd.Z);
            GL.Uniform3(GL.GetUniformLocation(_bgProgram, "uCamRight"), (float)right.X, (float)right.Y, (float)right.Z);
            GL.Uniform3(GL.GetUniformLocation(_bgProgram, "uCamUp"), (float)up.X, (float)up.Y, (float)up.Z);
            GL.Uniform2(GL.GetUniformLocation(_bgProgram, "uTanHalf"), (float)tanHalfX, (float)tanHalfY);

            Vec3 gCenter = (data is not null && data.Bounds.IsValid)
                ? new Vec3(data.Bounds.Center.X, data.Bounds.Min.Y, data.Bounds.Center.Z)
                : Vec3.Zero;
            double fpX = (data is not null && data.Bounds.IsValid) ? System.Math.Max(1.0, data.Bounds.Size.X * 0.52) : 3.0;
            double fpZ = (data is not null && data.Bounds.IsValid) ? System.Math.Max(1.0, data.Bounds.Size.Z * 0.52) : 4.0;
            GL.Uniform3(GL.GetUniformLocation(_bgProgram, "uGroundCenter"), (float)gCenter.X, (float)gCenter.Y, (float)gCenter.Z);
            GL.Uniform2(GL.GetUniformLocation(_bgProgram, "uFootprint"), (float)fpX, (float)fpZ);
        }

        GL.BindVertexArray(_bgVao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.DepthMask(true);
        GL.Enable(EnableCap.DepthTest);
    }

    private void DrawTriangleBatches(SceneRenderData data, float[] vpArr, Vec3 eye, ViewportCamera camera, ClipPlaneSettings? clip, bool showSelection)
    {
        GL.UseProgram(_surfaceProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_surfaceProgram, "uVP"), 1, false, vpArr);
        GL.Uniform3(GL.GetUniformLocation(_surfaceProgram, "uEye"), (float)eye.X, (float)eye.Y, (float)eye.Z);

        int renderMode = camera.DisplayMode switch
        {
            DisplayMode.CoolRender => camera.CoolStyle switch
            {
                CoolRenderStyle.SpaceStudio => 2,
                CoolRenderStyle.HangarBay => 3,
                CoolRenderStyle.Blueprint => 4,
                CoolRenderStyle.ClayModel => 5,
                CoolRenderStyle.GroundOutdoor => 6,
                _ => 2
            },
            DisplayMode.CutawayXRay => 1,
            _ => 0
        };
        GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uRenderMode"), renderMode);

        bool clipOn = clip is not null && clip.Enabled;
        GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uClipEnabled"), clipOn ? 1 : 0);
        if (clipOn && clip is not null)
        {
            float sign = clip.Invert ? -1f : 1f;
            float nx = clip.Axis == 0 ? sign : 0f;
            float ny = clip.Axis == 1 ? sign : 0f;
            float nz = clip.Axis == 2 ? sign : 0f;
            GL.Uniform4(GL.GetUniformLocation(_surfaceProgram, "uClipPlane"), nx, ny, nz, (float)(-sign * clip.Position));
        }

        bool offset = camera.DisplayMode is DisplayMode.ShadedEdges or DisplayMode.CoolRender;
        if (offset)
        {
            GL.Enable(EnableCap.PolygonOffsetFill);
            GL.PolygonOffset(1.0f, 1.0f);
        }

        GL.BindVertexArray(_triVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _triVbo);

        bool forceXRay = camera.DisplayMode == DisplayMode.CutawayXRay;
        GL.DepthMask(!forceXRay);
        foreach (var b in data.OpaqueBatches)
            DrawSingleBatch(b, data.BaseDir, forceXRay ? 0.28f : b.Alpha, showSelection);

        if (data.TransparentBatches.Count > 0)
        {
            GL.DepthMask(false);
            var sorted = data.TransparentBatches.OrderByDescending(b => (b.Centroid - eye).LengthSquared);
            foreach (var b in sorted)
                DrawSingleBatch(b, data.BaseDir, forceXRay ? System.Math.Min(0.22f, b.Alpha) : b.Alpha, showSelection);
            GL.DepthMask(true);
        }
        else if (forceXRay)
        {
            GL.DepthMask(true);
        }

        if (offset) GL.Disable(EnableCap.PolygonOffsetFill);
    }

    private void DrawSingleBatch(SceneRenderData.TriBatch batch, string? baseDir, float effectiveAlpha, bool showSelection)
    {
        if (batch.Vertices.Length == 0) return;

        int tex = _textures.GetOrLoadTexture(batch.Material.TexturePath, baseDir);
        bool hasTex = !string.IsNullOrWhiteSpace(batch.Material.TexturePath) && tex != _textures.WhiteTexture;

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uTex"), 0);
        GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uHasTex"), hasTex ? 1 : 0);
        GL.Uniform2(GL.GetUniformLocation(_surfaceProgram, "uTile"), (float)batch.Material.Tile.X, (float)batch.Material.Tile.Y);
        GL.Uniform4(GL.GetUniformLocation(_surfaceProgram, "uColor"),
            batch.Material.Color.R, batch.Material.Color.G, batch.Material.Color.B, effectiveAlpha);
        GL.Uniform3(GL.GetUniformLocation(_surfaceProgram, "uPbr"),
            batch.Material.Roughness, batch.Material.Metallic, batch.Material.Emissive);
        GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uSelected"), (showSelection && batch.Selected) ? 1 : 0);

        GL.BufferData(BufferTarget.ArrayBuffer, batch.Vertices.Length * sizeof(float), batch.Vertices, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, batch.Vertices.Length / 8);
    }

    private void DrawLinesAndMarkers(SceneRenderData data, float[] vpArr, ViewportCamera camera, bool showSelection)
    {
        GL.UseProgram(_lineProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_lineProgram, "uVP"), 1, false, vpArr);
        GL.BindVertexArray(_lineVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);

        bool showEdges = camera.DisplayMode is DisplayMode.ShadedEdges or DisplayMode.Wireframe or DisplayMode.CutawayXRay
            || (camera.DisplayMode == DisplayMode.CoolRender && camera.CoolStyle == CoolRenderStyle.Blueprint);

        if (showEdges && data.EdgeLineVerts.Length > 0)
        {
            float[] toDraw = data.EdgeLineVerts;
            if (camera.DisplayMode == DisplayMode.Wireframe ||
                (camera.DisplayMode == DisplayMode.CoolRender && camera.CoolStyle == CoolRenderStyle.Blueprint))
            {
                toDraw = (float[])data.EdgeLineVerts.Clone();
                bool bp = camera.DisplayMode == DisplayMode.CoolRender;
                for (int i = 0; i < toDraw.Length; i += 7)
                {
                    toDraw[i + 3] = bp ? 0.72f : 0.65f;
                    toDraw[i + 4] = bp ? 0.90f : 0.78f;
                    toDraw[i + 5] = bp ? 1.00f : 0.92f;
                    toDraw[i + 6] = bp ? 0.90f : 0.85f;
                }
            }

            GL.LineWidth(1.0f);
            GL.BufferData(BufferTarget.ArrayBuffer, toDraw.Length * sizeof(float), toDraw, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines, 0, toDraw.Length / 7);
        }

        if (showSelection && data.SelectedLineVerts.Length > 0)
        {
            GL.Disable(EnableCap.DepthTest);
            GL.LineWidth(2.2f);
            GL.BufferData(BufferTarget.ArrayBuffer, data.SelectedLineVerts.Length * sizeof(float), data.SelectedLineVerts, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines, 0, data.SelectedLineVerts.Length / 7);
            GL.Enable(EnableCap.DepthTest);
        }

        if (data.PointLineVerts.Length > 0 && camera.DisplayMode != DisplayMode.CoolRender)
        {
            GL.LineWidth(2.0f);
            GL.BufferData(BufferTarget.ArrayBuffer, data.PointLineVerts.Length * sizeof(float), data.PointLineVerts, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines, 0, data.PointLineVerts.Length / 7);
        }
        GL.LineWidth(1.0f);
    }

    private void DrawReferenceGrid(float[] vpArr, ViewportCamera camera, DesignModeProfile? modeProfile)
    {
        var verts = new List<float>();
        int half = modeProfile?.GridHalfCount ?? 20;
        double step = modeProfile?.GridSpacing ?? 1.0;
        int majorEvery = modeProfile?.GridMajorEvery ?? 5;

        int plane = camera.Preset switch
        {
            ViewPreset.Front or ViewPreset.Back => 1, // XY
            ViewPreset.Left or ViewPreset.Right => 2, // YZ
            _ => 0                                    // XZ
        };

        for (int i = -half; i <= half; i++)
        {
            if (i == 0) continue;
            bool major = i % majorEvery == 0;
            float c = major ? 0.30f : 0.21f;
            float a = major ? 0.50f : 0.28f;
            double d = i * step;
            double ext = half * step;

            if (plane == 0)
            {
                AddLineVert(verts, new Vec3(-ext, 0, d), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(ext, 0, d), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(d, 0, -ext), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(d, 0, ext), c, c, c + 0.04f, a);
            }
            else if (plane == 1)
            {
                AddLineVert(verts, new Vec3(-ext, d, 0), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(ext, d, 0), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(d, -ext, 0), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(d, ext, 0), c, c, c + 0.04f, a);
            }
            else
            {
                AddLineVert(verts, new Vec3(0, -ext, d), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(0, ext, d), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(0, d, -ext), c, c, c + 0.04f, a);
                AddLineVert(verts, new Vec3(0, d, ext), c, c, c + 0.04f, a);
            }
        }

        double ax = half * step;
        AddLineVert(verts, new Vec3(-ax, 0, 0), 0.70f, 0.22f, 0.22f, 0.75f);
        AddLineVert(verts, new Vec3(ax, 0, 0), 0.95f, 0.30f, 0.30f, 0.90f);

        AddLineVert(verts, new Vec3(0, -ax, 0), 0.20f, 0.65f, 0.28f, 0.75f);
        AddLineVert(verts, new Vec3(0, ax, 0), 0.30f, 0.92f, 0.42f, 0.90f);

        AddLineVert(verts, new Vec3(0, 0, -ax), 0.22f, 0.42f, 0.85f, 0.75f);
        AddLineVert(verts, new Vec3(0, 0, ax), 0.32f, 0.60f, 1.00f, 0.90f);

        GL.UseProgram(_lineProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_lineProgram, "uVP"), 1, false, vpArr);
        GL.BindVertexArray(_lineVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);
        float[] arr = verts.ToArray();
        GL.LineWidth(1.0f);
        GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * sizeof(float), arr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Lines, 0, arr.Length / 7);
    }

    private void DrawReferenceOverlay(float[] vpArr, Vec3 eye, ReferenceOverlayData overlay)
    {
        // 1. Translucent ghost boxes (e.g., 1.8m human mannequin / seated pilot / mech torso)
        if (overlay.GhostBoxes.Count > 0)
        {
            GL.UseProgram(_surfaceProgram);
            GL.UniformMatrix4(GL.GetUniformLocation(_surfaceProgram, "uVP"), 1, false, vpArr);
            GL.Uniform3(GL.GetUniformLocation(_surfaceProgram, "uEye"), (float)eye.X, (float)eye.Y, (float)eye.Z);
            GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uRenderMode"), 0);
            GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uClipEnabled"), 0);
            GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uHasTex"), 0);
            GL.Uniform2(GL.GetUniformLocation(_surfaceProgram, "uTile"), 1f, 1f);
            GL.Uniform3(GL.GetUniformLocation(_surfaceProgram, "uPbr"), 0.4f, 0.1f, 0.35f);
            GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uSelected"), 0);

            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, _textures.WhiteTexture);
            GL.Uniform1(GL.GetUniformLocation(_surfaceProgram, "uTex"), 0);

            GL.DepthMask(false);
            GL.BindVertexArray(_triVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _triVbo);

            foreach (var box in overlay.GhostBoxes)
            {
                GL.Uniform4(GL.GetUniformLocation(_surfaceProgram, "uColor"), box.R, box.G, box.B, box.A);
                float[] verts = BuildOverlayBoxTriangles(box);
                GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), verts, BufferUsageHint.StreamDraw);
                GL.DrawArrays(PrimitiveType.Triangles, 0, verts.Length / 8);
            }
            GL.DepthMask(true);
        }

        // 2. Crisp holographic guide lines (skeleton, envelopes, sweep lines, deck rails)
        if (overlay.Lines.Count > 0)
        {
            var lineVerts = new List<float>(overlay.Lines.Count * 14);
            foreach (var ln in overlay.Lines)
            {
                AddLineVert(lineVerts, ln.P0, ln.R, ln.G, ln.B, ln.A);
                AddLineVert(lineVerts, ln.P1, ln.R, ln.G, ln.B, ln.A);
            }
            GL.UseProgram(_lineProgram);
            GL.UniformMatrix4(GL.GetUniformLocation(_lineProgram, "uVP"), 1, false, vpArr);
            GL.BindVertexArray(_lineVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);
            float[] arr = lineVerts.ToArray();
            GL.LineWidth(1.5f);
            GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * sizeof(float), arr, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines, 0, arr.Length / 7);
            GL.LineWidth(1.0f);
        }
    }

    private static float[] BuildOverlayBoxTriangles(OverlayBox box)
    {
        Mat4 m = Mat4.FromTRS(box.Center, box.RotationDeg, Vec3.One);
        double hx = box.Size.X * 0.5, hy = box.Size.Y * 0.5, hz = box.Size.Z * 0.5;
        Vec3[] v =
        [
            m.TransformPoint(new Vec3(-hx, -hy,  hz)),
            m.TransformPoint(new Vec3( hx, -hy,  hz)),
            m.TransformPoint(new Vec3( hx,  hy,  hz)),
            m.TransformPoint(new Vec3(-hx,  hy,  hz)),
            m.TransformPoint(new Vec3(-hx, -hy, -hz)),
            m.TransformPoint(new Vec3( hx, -hy, -hz)),
            m.TransformPoint(new Vec3( hx,  hy, -hz)),
            m.TransformPoint(new Vec3(-hx,  hy, -hz)),
        ];
        int[,] faces = { {0,1,2,3}, {5,4,7,6}, {1,5,6,2}, {4,0,3,7}, {3,2,6,7}, {4,5,1,0} };
        var list = new List<float>(36 * 8);
        for (int f = 0; f < 6; f++)
        {
            Vec3 a = v[faces[f, 0]], b = v[faces[f, 1]], c = v[faces[f, 2]], d = v[faces[f, 3]];
            Vec3 n = Vec3.Cross(b - a, c - a).Normalized();
            EmitV(a, n); EmitV(b, n); EmitV(c, n);
            EmitV(a, n); EmitV(c, n); EmitV(d, n);
        }
        return list.ToArray();

        void EmitV(Vec3 p, Vec3 n)
        {
            list.Add((float)p.X); list.Add((float)p.Y); list.Add((float)p.Z);
            list.Add((float)n.X); list.Add((float)n.Y); list.Add((float)n.Z);
            list.Add(0f); list.Add(0f);
        }
    }

    private void DrawWorkplaneGizmo(float[] vpArr, FacePickHit hit)
    {
        var verts = new List<float>();
        Vec3 o = hit.HitPoint + hit.FaceNormal * 0.02;
        Vec3 t = hit.FaceTangent;
        Vec3 b = hit.FaceBitangent;
        Vec3 n = hit.FaceNormal;

        double size = 1.2;
        for (int i = -2; i <= 2; i++)
        {
            double f = i * (size / 2.0);
            AddLineVert(verts, o + t * (-size) + b * f, 0.15f, 0.88f, 1.0f, 0.75f);
            AddLineVert(verts, o + t * size + b * f, 0.15f, 0.88f, 1.0f, 0.75f);
            AddLineVert(verts, o + b * (-size) + t * f, 0.15f, 0.88f, 1.0f, 0.75f);
            AddLineVert(verts, o + b * size + t * f, 0.15f, 0.88f, 1.0f, 0.75f);
        }
        AddLineVert(verts, o, 0.25f, 1.0f, 0.55f, 1.0f);
        AddLineVert(verts, o + n * 1.1, 0.25f, 1.0f, 0.55f, 1.0f);

        GL.UseProgram(_lineProgram);
        GL.UniformMatrix4(GL.GetUniformLocation(_lineProgram, "uVP"), 1, false, vpArr);
        GL.BindVertexArray(_lineVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _lineVbo);
        float[] arr = verts.ToArray();
        GL.LineWidth(1.8f);
        GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * sizeof(float), arr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Lines, 0, arr.Length / 7);
        GL.LineWidth(1.0f);
    }

    private static void AddLineVert(List<float> list, Vec3 p, float r, float g, float b, float a)
    {
        list.Add((float)p.X); list.Add((float)p.Y); list.Add((float)p.Z);
        list.Add(r); list.Add(g); list.Add(b); list.Add(a);
    }

    private static int CompileProgram(string vertSrc, string fragSrc)
    {
        int vs = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vs, vertSrc);
        GL.CompileShader(vs);
        GL.GetShader(vs, ShaderParameter.CompileStatus, out int vOk);
        if (vOk == 0) throw new InvalidOperationException("Vertex shader error: " + GL.GetShaderInfoLog(vs));

        int fs = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fs, fragSrc);
        GL.CompileShader(fs);
        GL.GetShader(fs, ShaderParameter.CompileStatus, out int fOk);
        if (fOk == 0) throw new InvalidOperationException("Fragment shader error: " + GL.GetShaderInfoLog(fs));

        int prog = GL.CreateProgram();
        GL.AttachShader(prog, vs);
        GL.AttachShader(prog, fs);
        GL.LinkProgram(prog);
        GL.GetProgram(prog, GetProgramParameterName.LinkStatus, out int pOk);
        if (pOk == 0) throw new InvalidOperationException("Shader link error: " + GL.GetProgramInfoLog(prog));

        GL.DeleteShader(vs);
        GL.DeleteShader(fs);
        return prog;
    }

    public void Dispose()
    {
        _textures.Dispose();
        if (!_initialized) return;
        GL.DeleteBuffer(_triVbo);
        GL.DeleteVertexArray(_triVao);
        GL.DeleteBuffer(_lineVbo);
        GL.DeleteVertexArray(_lineVao);
        GL.DeleteVertexArray(_bgVao);
        GL.DeleteProgram(_surfaceProgram);
        GL.DeleteProgram(_lineProgram);
        GL.DeleteProgram(_bgProgram);
        _initialized = false;
    }

    private const string BgVertSrc = """
        #version 330 core
        out vec2 vUv;
        void main() {
            vec2 pos = vec2((gl_VertexID == 1) ? 3.0 : -1.0, (gl_VertexID == 2) ? 3.0 : -1.0);
            vUv = pos * 0.5 + 0.5;
            gl_Position = vec4(pos, 0.9999, 1.0);
        }
        """;

    private const string BgFragSrc = """
        #version 330 core
        in vec2 vUv;
        out vec4 FragColor;
        uniform int uBgMode;
        uniform vec3 uCamEye;
        uniform vec3 uCamFwd;
        uniform vec3 uCamRight;
        uniform vec3 uCamUp;
        uniform vec2 uTanHalf;
        uniform vec3 uGroundCenter;
        uniform vec2 uFootprint;

        float hash21(vec2 p) {
            p = fract(p * vec2(234.34, 435.345));
            p += dot(p, p + 34.23);
            return fract(p.x * p.y);
        }

        float noise2(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + vec2(1.0, 0.0));
            float c = hash21(i + vec2(0.0, 1.0));
            float d = hash21(i + vec2(1.0, 1.0));
            return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
        }

        float fbm2(vec2 p) {
            float v = 0.0;
            float a = 0.5;
            for (int i = 0; i < 4; i++) {
                v += a * noise2(p);
                p *= 2.06;
                a *= 0.5;
            }
            return v;
        }

        void main() {
            if (uBgMode == 0) {
                vec3 bot = vec3(0.085, 0.095, 0.115);
                vec3 top = vec3(0.125, 0.145, 0.175);
                FragColor = vec4(mix(bot, top, vUv.y), 1.0);
            } else if (uBgMode == 1) {
                vec3 bot = vec3(0.015, 0.022, 0.042);
                vec3 top = vec3(0.040, 0.060, 0.115);
                float vig = 1.0 - length(vUv - 0.5) * 0.65;
                vec3 col = mix(bot, top, vUv.y) * (0.75 + 0.45 * vig);
                vec2 cell = floor(vUv * 240.0);
                float h = hash21(cell);
                if (h > 0.9965) {
                    float bright = smoothstep(0.9965, 1.0, h);
                    col += vec3(0.85, 0.92, 1.0) * bright * 0.9;
                }
                FragColor = vec4(col, 1.0);
            } else if (uBgMode == 2) {
                float d = length((vUv - vec2(0.5, 0.55)) * vec2(1.2, 1.0));
                vec3 center = vec3(0.24, 0.27, 0.31);
                vec3 edge = vec3(0.06, 0.07, 0.09);
                FragColor = vec4(mix(center, edge, smoothstep(0.0, 0.95, d)), 1.0);
            } else if (uBgMode == 3) {
                vec3 col = mix(vec3(0.03, 0.12, 0.26), vec3(0.05, 0.20, 0.40), vUv.y);
                FragColor = vec4(col, 1.0);
            } else if (uBgMode == 5) {
                // Outdoor Proving Ground: Sunlit Blue Sky + Clouds + Distant Hills + Textured Ground Plane & Contact Shadow!
                vec2 ndc = vUv * 2.0 - 1.0;
                vec3 dir = normalize(uCamFwd + uCamRight * (ndc.x * uTanHalf.x) + uCamUp * (ndc.y * uTanHalf.y));
                vec3 sunDir = normalize(vec3(0.55, 0.52, 0.65));

                // Horizon & Sky Dome
                vec3 zenith = vec3(0.18, 0.42, 0.78);
                vec3 horizon = vec3(0.76, 0.83, 0.88);
                float hSky = pow(1.0 - clamp(dir.y, 0.0, 1.0), 2.4);
                vec3 sky = mix(zenith, horizon, hSky);
                float sDot = max(dot(dir, sunDir), 0.0);
                sky += vec3(1.0, 0.92, 0.72) * pow(sDot, 12.0) * 0.25;
                sky += vec3(1.0, 0.96, 0.86) * pow(sDot, 180.0) * 0.75;

                // Soft sunlit sky clouds
                if (dir.y > 0.02) {
                    vec2 cUv = dir.xz / (dir.y + 0.18);
                    float c = fbm2(cUv * 0.55 + vec2(1.7, -0.8));
                    float mask = smoothstep(0.46, 0.76, c) * smoothstep(0.02, 0.20, dir.y);
                    vec3 cloudCol = mix(vec3(0.78, 0.82, 0.88), vec3(1.0, 0.98, 0.94), 0.55 + 0.45 * sDot);
                    sky = mix(sky, cloudCol, mask * 0.75);
                }

                // Distant misty alpine ridge silhouette along the horizon
                float az = atan(dir.x, dir.z);
                float ridge = 0.014 + 0.032 * fbm2(vec2(az * 3.2 + 4.1, 1.3));
                if (dir.y >= 0.0 && dir.y < ridge) {
                    float mShade = 0.55 + 0.45 * smoothstep(0.0, ridge, dir.y);
                    vec3 ridgeCol = mix(vec3(0.46, 0.52, 0.58), horizon * 0.92, 0.48) * mShade;
                    sky = mix(ridgeCol, sky, smoothstep(ridge - 0.004, ridge, dir.y));
                }

                // Exact ray-plane intersection with the sunlit ground plane at y = uGroundCenter.y!
                if (dir.y < -0.0008 && uCamEye.y > uGroundCenter.y + 0.01) {
                    float tHit = (uGroundCenter.y - uCamEye.y) / dir.y;
                    vec3 hit = uCamEye + dir * tHit;
                    vec2 rel = hit.xz - uGroundCenter.xz;

                    // Multi-scale compacted earth & gravel terrain grain
                    float nMacro = fbm2(hit.xz * 0.09);
                    float nMid   = fbm2(hit.xz * 0.65);
                    float nFine  = noise2(hit.xz * 4.2);
                    vec3 earthCol = mix(vec3(0.44, 0.41, 0.34), vec3(0.56, 0.51, 0.41), nMacro);
                    earthCol = mix(earthCol, vec3(0.36, 0.40, 0.29), smoothstep(0.54, 0.80, nMacro) * 0.48); // dry grass patches
                    earthCol *= 0.88 + 0.16 * nMid + 0.08 * nFine;

                    // Weathered concrete military motor-pool / proving-ground pad right under the vehicle!
                    float padRx = max(uFootprint.x * 1.95, 5.5);
                    float padRz = max(uFootprint.y * 1.75, 7.0);
                    vec2 padNorm = abs(rel) / vec2(padRx, padRz);
                    float padEdge = max(padNorm.x, padNorm.y);
                    float onPad = 1.0 - smoothstep(0.95, 1.04, padEdge);

                    // Subtle expansion joint grid on concrete pad
                    vec2 tileF = abs(fract(rel * 0.35 + 0.5) - 0.5);
                    float seam = 1.0 - smoothstep(0.0, 0.025, min(tileF.x, tileF.y));
                    vec3 concreteCol = vec3(0.42, 0.43, 0.42) * (0.90 + 0.14 * nMid + 0.07 * nFine);
                    concreteCol *= (1.0 - seam * 0.16);
                    // Subtle yellow hazard perimeter stripe near pad border
                    float stripe = smoothstep(0.89, 0.905, padEdge) * (1.0 - smoothstep(0.935, 0.95, padEdge));
                    concreteCol = mix(concreteCol, vec3(0.68, 0.56, 0.22), stripe * 0.72);

                    vec3 groundCol = mix(earthCol, concreteCol, onPad);

                    // Soft ambient-occlusion & directional sunlight contact shadow under the vehicle!
                    vec2 aoEll = rel / (uFootprint * 1.15);
                    float aoDist = length(aoEll);
                    float aoShadow = 1.0 - 0.52 * smoothstep(1.18, 0.18, aoDist);
                    vec2 sunOff = rel + sunDir.xz * 1.45;
                    float castDist = length(sunOff / (uFootprint * 1.25));
                    float castShadow = 1.0 - 0.36 * smoothstep(1.15, 0.32, castDist);
                    groundCol *= min(aoShadow, castShadow);

                    // Smooth atmospheric perspective haze into horizon!
                    float fog = 1.0 - exp(-tHit * 0.011);
                    vec3 finalGround = mix(groundCol, horizon * 0.96, clamp(fog, 0.0, 1.0));
                    FragColor = vec4(finalGround, 1.0);
                } else {
                    FragColor = vec4(sky, 1.0);
                }
            } else {
                vec3 col = mix(vec3(0.16, 0.17, 0.19), vec3(0.28, 0.30, 0.33), vUv.y);
                FragColor = vec4(col, 1.0);
            }
        }
        """;

    private const string SurfaceVertSrc = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aNorm;
        layout(location = 2) in vec2 aUv;

        uniform mat4 uVP;
        out vec3 vWorldPos;
        out vec3 vNormal;
        out vec2 vUv;

        void main() {
            vWorldPos = aPos;
            vNormal = aNorm;
            vUv = aUv;
            gl_Position = uVP * vec4(aPos, 1.0);
        }
        """;

    private const string SurfaceFragSrc = """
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
        uniform int uSelected;
        uniform int uRenderMode;
        uniform int uClipEnabled;
        uniform vec4 uClipPlane;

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
            if (uClipEnabled == 1) {
                if (dot(vec4(vWorldPos, 1.0), uClipPlane) < 0.0) discard;
            }

            vec3 N = normalize(vNormal);
            if (!gl_FrontFacing) N = -N;
            vec3 V = normalize(uEye - vWorldPos);

            vec4 texSample = (uHasTex == 1) ? texture(uTex, vUv * uTile) : vec4(1.0);
            vec3 baseColor = (uHasTex == 1) ? texSample.rgb : uColor.rgb;
            float alpha = uColor.a * ((uHasTex == 1) ? texSample.a : 1.0);
            if (alpha < 0.02) discard;
            float rough = clamp(uPbr.x, 0.06, 0.98);
            float metal = clamp(uPbr.y, 0.0, 1.0);
            float emissive = uPbr.z;

            vec3 finalRgb;

            if (uRenderMode == 4) {
                float ndv = abs(dot(N, V));
                float rim = pow(1.0 - ndv, 2.2);
                finalRgb = mix(vec3(0.05, 0.18, 0.36), vec3(0.24, 0.68, 0.96), rim * 0.8 + 0.15);
                if (emissive > 0.1) finalRgb += vec3(0.35, 0.90, 1.0) * 0.55;
            } else if (uRenderMode == 5) {
                vec3 clay = vec3(0.76, 0.77, 0.79);
                vec3 L1 = normalize(vec3(0.55, 0.80, 0.45));
                vec3 L2 = normalize(vec3(-0.7, 0.35, -0.5));
                float d1 = max(dot(N, L1), 0.0);
                float d2 = max(dot(N, L2), 0.0);
                float hemi = 0.5 + 0.5 * N.y;
                float rim = pow(1.0 - max(dot(N, V), 0.0), 3.0);
                finalRgb = clay * (0.28 + 0.22 * hemi + 0.72 * d1 + 0.25 * d2) + vec3(0.14) * rim;
            } else if (uRenderMode == 2 || uRenderMode == 3 || uRenderMode == 6) {
                vec3 albedo = pow(baseColor, vec3(2.2));
                vec3 F0 = mix(vec3(0.04), albedo, metal);

                vec3 Lkey  = (uRenderMode == 6) ? normalize(vec3(0.55, 0.68, 0.58))
                           : (uRenderMode == 2) ? normalize(vec3(0.65, 0.75, 0.45)) : normalize(vec3(0.35, 0.90, 0.55));
                vec3 Ckey  = (uRenderMode == 6) ? vec3(3.25, 3.05, 2.65)
                           : (uRenderMode == 2) ? vec3(3.1, 2.95, 2.70) : vec3(2.5, 2.55, 2.65);

                vec3 Lfill = (uRenderMode == 6) ? normalize(vec3(-0.65, 0.45, -0.55)) : normalize(vec3(-0.75, 0.25, -0.55));
                vec3 Cfill = (uRenderMode == 6) ? vec3(0.85, 1.15, 1.55)
                           : (uRenderMode == 2) ? vec3(0.65, 1.05, 1.75) : vec3(1.10, 1.25, 1.45);

                vec3 Lrim  = (uRenderMode == 6) ? normalize(vec3(0.0, -0.85, -0.35)) : normalize(vec3(-0.20, -0.45, -0.85));
                vec3 Crim  = (uRenderMode == 6) ? vec3(0.85, 0.76, 0.60)
                           : (uRenderMode == 2) ? vec3(0.90, 1.35, 2.10) : vec3(1.30, 0.95, 0.65);

                vec3 Lo = vec3(0.0);
                Lo += EvalPbrLight(N, V, Lkey,  Ckey,  albedo, rough, metal, F0);
                Lo += EvalPbrLight(N, V, Lfill, Cfill, albedo, rough, metal, F0);
                Lo += EvalPbrLight(N, V, Lrim,  Crim,  albedo, rough, metal, F0);

                vec3 R = reflect(-V, N);
                float skyT = clamp(R.y * 0.5 + 0.5, 0.0, 1.0);
                vec3 envCol = (uRenderMode == 6)
                    ? mix(vec3(0.32, 0.29, 0.24), vec3(0.42, 0.62, 0.88), skyT)
                    : (uRenderMode == 2)
                        ? mix(vec3(0.03, 0.05, 0.09), vec3(0.24, 0.36, 0.56), skyT)
                        : mix(vec3(0.10, 0.11, 0.13), vec3(0.45, 0.50, 0.56), skyT);
                float fresnel = pow(1.0 - max(dot(N, V), 0.0), 4.0);
                vec3 ambBot = (uRenderMode == 6) ? vec3(0.18, 0.16, 0.13) : vec3(0.06, 0.08, 0.12);
                vec3 ambTop = (uRenderMode == 6) ? vec3(0.26, 0.36, 0.52) : vec3(0.18, 0.22, 0.28);
                vec3 ambient = albedo * (1.0 - metal * 0.65) * mix(ambBot, ambTop, N.y * 0.5 + 0.5);
                vec3 iblSpec = envCol * mix(F0, vec3(1.0), fresnel) * (1.0 - rough * 0.72) * (0.45 + 0.75 * metal);

                vec3 hdr = ambient + Lo + iblSpec + albedo * emissive * 1.45;
                hdr = (hdr * (2.51 * hdr + 0.03)) / (hdr * (2.43 * hdr + 0.59) + 0.14);
                finalRgb = pow(clamp(hdr, 0.0, 1.0), vec3(1.0 / 2.2));
            } else {
                vec3 L1 = normalize(vec3(0.50, 0.82, 0.62));
                vec3 L2 = normalize(vec3(-0.65, -0.35, -0.55));
                float d1 = max(dot(N, L1), 0.0);
                float d2 = max(dot(N, L2), 0.0);
                float head = max(dot(N, V), 0.0);
                vec3 H = normalize(V + L1);
                float spec = pow(max(dot(N, H), 0.0), mix(64.0, 8.0, rough)) * (0.25 + 0.45 * (1.0 - rough));
                finalRgb = baseColor * (0.26 + 0.48 * d1 + 0.18 * d2 + 0.20 * head) + vec3(spec) * 0.35;
                if (emissive > 0.05) finalRgb += baseColor * min(emissive * 0.35, 0.9);
            }

            if (uSelected == 1) {
                finalRgb = mix(finalRgb, vec3(1.0, 0.65, 0.15), (uRenderMode < 2) ? 0.30 : 0.22);
            }

            FragColor = vec4(finalRgb, alpha);
        }
        """;

    private const string LineVertSrc = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec4 aCol;
        uniform mat4 uVP;
        out vec4 vCol;
        void main() {
            vCol = aCol;
            gl_Position = uVP * vec4(aPos, 1.0);
        }
        """;

    private const string LineFragSrc = """
        #version 330 core
        in vec4 vCol;
        out vec4 FragColor;
        void main() {
            FragColor = vCol;
        }
        """;
}

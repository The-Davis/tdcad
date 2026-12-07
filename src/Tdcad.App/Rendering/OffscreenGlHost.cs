using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using GlPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;

namespace Tdcad.App.Rendering;

/// <summary>
/// Shared hidden OpenGL 3.3 Core context (via GLFW NativeWindow) used as a fallback
/// when WGL_NV_DX_interop is unavailable (for example under Wine, RDP, or VMs).
/// </summary>
internal static class OffscreenGlContext
{
    private static NativeWindow? _window;
    private static bool _exitHooked;

    public static void EnsureCurrent()
    {
        if (_window is null)
        {
            var settings = new NativeWindowSettings
            {
                ClientSize = new Vector2i(1, 1),
                Title = "TDCAD Offscreen GL",
                StartVisible = false,
                StartFocused = false,
                WindowBorder = WindowBorder.Hidden,
                API = ContextAPI.OpenGL,
                APIVersion = new Version(3, 3),
                Profile = ContextProfile.Core,
                Flags = ContextFlags.Default,
                AutoLoadBindings = true
            };
            _window = new NativeWindow(settings);

            if (!_exitHooked && Application.Current is not null)
            {
                _exitHooked = true;
                Application.Current.Exit += (_, _) => Shutdown();
            }
        }

        _window.MakeCurrent();
    }

    public static void Shutdown()
    {
        if (_window is null) return;
        try
        {
            _window.Dispose();
        }
        catch { }
        _window = null;
    }
}

/// <summary>
/// Per-viewport offscreen FBO + WriteableBitmap readback target for rendering
/// GlSceneRenderer without requiring WGL_NV_DX_interop.
/// </summary>
internal sealed class OffscreenGlTarget : IDisposable
{
    private int _fbo;
    private int _colorTex;
    private int _depthRbo;
    private int _width;
    private int _height;
    private byte[]? _readbackBuffer;
    private WriteableBitmap? _bitmap;
    private bool _disposed;

    public WriteableBitmap? Render(int pixelWidth, int pixelHeight, Action<int, int> drawAction)
    {
        if (_disposed || pixelWidth <= 0 || pixelHeight <= 0)
            return _bitmap;

        OffscreenGlContext.EnsureCurrent();
        EnsureTargets(pixelWidth, pixelHeight);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        try
        {
            drawAction(_width, _height);
            GL.Finish();
            GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
            GL.ReadPixels(0, 0, _width, _height, GlPixelFormat.Bgra, PixelType.UnsignedByte, _readbackBuffer!);
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        CopyFlippedToBitmap();
        return _bitmap;
    }

    private void EnsureTargets(int width, int height)
    {
        if (_fbo != 0 && _width == width && _height == height && _bitmap is not null)
            return;

        ReleaseGlResources();

        _width = width;
        _height = height;

        _fbo = GL.GenFramebuffer();
        _colorTex = GL.GenTexture();
        _depthRbo = GL.GenRenderbuffer();

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);

        GL.BindTexture(TextureTarget.Texture2D, _colorTex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0, GlPixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _colorTex, 0);

        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthRbo);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Depth24Stencil8, width, height);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment, RenderbufferTarget.Renderbuffer, _depthRbo);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        _readbackBuffer = new byte[width * height * 4];
        _bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
    }

    private void CopyFlippedToBitmap()
    {
        if (_bitmap is null || _readbackBuffer is null) return;

        int stride = _width * 4;
        _bitmap.Lock();
        try
        {
            IntPtr dstBase = _bitmap.BackBuffer;
            int dstStride = _bitmap.BackBufferStride;
            for (int y = 0; y < _height; y++)
            {
                int srcOffset = (_height - 1 - y) * stride;
                Marshal.Copy(_readbackBuffer, srcOffset, IntPtr.Add(dstBase, y * dstStride), stride);
            }
            _bitmap.AddDirtyRect(new Int32Rect(0, 0, _width, _height));
        }
        finally
        {
            _bitmap.Unlock();
        }
    }

    private void ReleaseGlResources()
    {
        if (_depthRbo != 0) { GL.DeleteRenderbuffer(_depthRbo); _depthRbo = 0; }
        if (_colorTex != 0) { GL.DeleteTexture(_colorTex); _colorTex = 0; }
        if (_fbo != 0) { GL.DeleteFramebuffer(_fbo); _fbo = 0; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            OffscreenGlContext.EnsureCurrent();
            ReleaseGlResources();
        }
        catch { }
    }
}

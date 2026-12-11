using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTK.Graphics.OpenGL4;
using GlPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat;

namespace Tdcad.App.Rendering;

public sealed class TextureManager : IDisposable
{
    private sealed record CachedTex(int GlHandle, DateTime LastWriteUtc);
    private readonly Dictionary<string, CachedTex> _cache = new(StringComparer.OrdinalIgnoreCase);
    private int _whiteTexture;

    public int WhiteTexture
    {
        get
        {
            if (_whiteTexture == 0)
            {
                _whiteTexture = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2D, _whiteTexture);
                byte[] white = [255, 255, 255, 255];
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 1, 1, 0, GlPixelFormat.Rgba, PixelType.UnsignedByte, white);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
            }
            return _whiteTexture;
        }
    }

    public int GetOrLoadTexture(string? texturePath, string? baseDir)
    {
        if (string.IsNullOrWhiteSpace(texturePath))
            return WhiteTexture;

        string fullPath;
        try
        {
            fullPath = Path.IsPathRooted(texturePath) || string.IsNullOrWhiteSpace(baseDir)
                ? texturePath
                : Path.GetFullPath(Path.Combine(baseDir, texturePath));
        }
        catch
        {
            return WhiteTexture;
        }

        if (!File.Exists(fullPath))
            return WhiteTexture;

        DateTime mtime = File.GetLastWriteTimeUtc(fullPath);
        if (_cache.TryGetValue(fullPath, out var cached) && cached.LastWriteUtc == mtime)
            return cached.GlHandle;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();

            var converted = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            int w = converted.PixelWidth;
            int h = converted.PixelHeight;
            int stride = w * 4;
            byte[] pixels = new byte[h * stride];
            converted.CopyPixels(pixels, stride, 0);

            // Flip vertically for OpenGL bottom-left UV origin
            byte[] flipped = new byte[pixels.Length];
            for (int y = 0; y < h; y++)
                System.Buffer.BlockCopy(pixels, (h - 1 - y) * stride, flipped, y * stride, stride);

            if (cached is not null && cached.GlHandle != 0)
                GL.DeleteTexture(cached.GlHandle);

            int tex = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, tex);
            GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, w, h, 0, GlPixelFormat.Bgra, PixelType.UnsignedByte, flipped);
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
            int wrapMode = HasTransparentBorder(flipped, w, h)
                ? (int)TextureWrapMode.ClampToEdge
                : (int)TextureWrapMode.Repeat;
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, wrapMode);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, wrapMode);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

            _cache[fullPath] = new CachedTex(tex, mtime);
            return tex;
        }
        catch
        {
            return WhiteTexture;
        }
    }

    private static bool HasTransparentBorder(byte[] bgraPixels, int w, int h)
    {
        if (w <= 0 || h <= 0) return false;
        for (int x = 0; x < w; x++)
        {
            if (bgraPixels[(x * 4) + 3] >= 8) return false;
            if (bgraPixels[(((h - 1) * w + x) * 4) + 3] >= 8) return false;
        }
        for (int y = 0; y < h; y++)
        {
            if (bgraPixels[((y * w) * 4) + 3] >= 8) return false;
            if (bgraPixels[((y * w + (w - 1)) * 4) + 3] >= 8) return false;
        }
        return true;
    }

    public void ClearCache()
    {
        foreach (var kv in _cache.Values)
            if (kv.GlHandle != 0) GL.DeleteTexture(kv.GlHandle);
        _cache.Clear();
    }

    public void Dispose()
    {
        ClearCache();
        if (_whiteTexture != 0)
        {
            GL.DeleteTexture(_whiteTexture);
            _whiteTexture = 0;
        }
    }
}

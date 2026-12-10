using System.Buffers.Binary;

namespace Tdcad.Core.Interop.SourceEngine;

public enum VtfImageFormat
{
    None = -1,
    Rgba8888 = 0,
    Abgr8888 = 1,
    Rgb888 = 2,
    Bgr888 = 3,
    Rgb565 = 4,
    I8 = 5,
    Ia88 = 6,
    P8 = 7,
    A8 = 8,
    Rgb888Bluescreen = 9,
    Bgr888Bluescreen = 10,
    Argb8888 = 11,
    Bgra8888 = 12,
    Dxt1 = 13,
    Dxt3 = 14,
    Dxt5 = 15,
    Bgrx8888 = 16,
    Bgr565 = 17,
    Bgrx5551 = 18,
    Bgra4444 = 19,
    Dxt1OneBitAlpha = 20,
    Bgra5551 = 21,
    Uv88 = 22,
    UvWq8888 = 23,
    Rgba16161616F = 24,
    Rgba16161616 = 25,
    UvLx8888 = 26
}

public sealed record DecodedTexture(int Width, int Height, byte[] Rgba8888, VtfImageFormat SourceFormat);

/// <summary>
/// Pure-C# decoder for Valve Texture Format (<c>.vtf</c>) v7.0–v7.5 images.
/// Extracts the highest-resolution mipmap (mip 0, frame 0, face 0) to RGBA8888.
/// </summary>
public static class VtfDecoder
{
    private const uint TextureFlagEnvMap = 0x4000u;

    public static DecodedTexture Decode(ReadOnlySpan<byte> vtfBytes, bool forceOpaqueAlpha = false)
    {
        if (vtfBytes.Length < 64 || vtfBytes[0] != 'V' || vtfBytes[1] != 'T' || vtfBytes[2] != 'F' || vtfBytes[3] != 0)
            throw new InvalidDataException("Invalid VTF signature.");

        uint verMajor = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(4, 4));
        uint verMinor = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(8, 4));
        uint headerSize = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(12, 4));

        ushort width = BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.Slice(16, 2));
        ushort height = BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.Slice(18, 2));
        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(20, 4));
        ushort frames = System.Math.Max((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.Slice(24, 2)));

        var hiFormat = (VtfImageFormat)BinaryPrimitives.ReadInt32LittleEndian(vtfBytes.Slice(52, 4));
        byte mipCount = System.Math.Max((byte)1, vtfBytes[56]);
        var lowFormat = (VtfImageFormat)BinaryPrimitives.ReadInt32LittleEndian(vtfBytes.Slice(57, 4));
        byte lowW = vtfBytes[61];
        byte lowH = vtfBytes[62];

        int depth = 1;
        if (verMajor > 7 || (verMajor == 7 && verMinor >= 2 && vtfBytes.Length >= 65))
            depth = System.Math.Max((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.Slice(63, 2)));

        int faces = (flags & TextureFlagEnvMap) != 0
            ? ((verMajor == 7 && verMinor < 5) ? 7 : 6)
            : 1;

        long imageDataOffset = -1;
        if (verMajor == 7 && verMinor >= 3 && vtfBytes.Length >= 80)
        {
            uint numResources = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(68, 4));
            for (uint r = 0; r < numResources && 80 + (r + 1) * 8 <= vtfBytes.Length; r++)
            {
                int rOff = 80 + (int)r * 8;
                if (vtfBytes[rOff] == 0x30 && vtfBytes[rOff + 1] == 0x00 && vtfBytes[rOff + 2] == 0x00)
                {
                    imageDataOffset = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.Slice(rOff + 4, 4));
                    break;
                }
            }
        }

        if (imageDataOffset < 0)
        {
            int lowResBytes = (lowFormat != VtfImageFormat.None && lowW > 0 && lowH > 0)
                ? ComputeMipByteSize(lowW, lowH, 1, lowFormat)
                : 0;
            imageDataOffset = headerSize + lowResBytes;
        }

        // VTF stores mipmaps smallest-to-largest: sum all smaller mips (mipCount-1 .. 1) to reach mip 0.
        long smallerMipsBytes = 0;
        for (int m = mipCount - 1; m >= 1; m--)
        {
            int mw = System.Math.Max(1, width >> m);
            int mh = System.Math.Max(1, height >> m);
            int md = System.Math.Max(1, depth >> m);
            smallerMipsBytes += (long)ComputeMipByteSize(mw, mh, md, hiFormat) * frames * faces;
        }

        int mip0Offset = (int)(imageDataOffset + smallerMipsBytes);
        int mip0Size = ComputeMipByteSize(width, height, 1, hiFormat);
        if (mip0Offset < 0 || mip0Offset + mip0Size > vtfBytes.Length)
        {
            // Fallback for 6-face vs 7-face v7.4 cubemaps or truncated headers: locate mip 0 relative to end of data
            int tailOffset = vtfBytes.Length - mip0Size * frames * faces * depth;
            if (tailOffset >= (int)imageDataOffset && tailOffset + mip0Size <= vtfBytes.Length)
                mip0Offset = tailOffset;
            else
                throw new InvalidDataException($"VTF mip0 range [{mip0Offset}..{mip0Offset + mip0Size}] out of bounds (length {vtfBytes.Length}, fmt {hiFormat}).");
        }

        ReadOnlySpan<byte> mip0 = vtfBytes.Slice(mip0Offset, mip0Size);
        byte[] rgba = DecodeMipToRgba(mip0, width, height, hiFormat);

        if (forceOpaqueAlpha)
        {
            for (int i = 3; i < rgba.Length; i += 4)
                rgba[i] = 255;
        }

        return new DecodedTexture(width, height, rgba, hiFormat);
    }

    public static int ComputeMipByteSize(int w, int h, int depth, VtfImageFormat fmt)
    {
        int bw = (w + 3) / 4;
        int bh = (h + 3) / 4;
        int sliceBytes = fmt switch
        {
            VtfImageFormat.Dxt1 or VtfImageFormat.Dxt1OneBitAlpha => bw * bh * 8,
            VtfImageFormat.Dxt3 or VtfImageFormat.Dxt5 => bw * bh * 16,
            VtfImageFormat.Rgba8888 or VtfImageFormat.Abgr8888 or VtfImageFormat.Argb8888 or
            VtfImageFormat.Bgra8888 or VtfImageFormat.Bgrx8888 or VtfImageFormat.UvWq8888 or
            VtfImageFormat.UvLx8888 => w * h * 4,
            VtfImageFormat.Rgb888 or VtfImageFormat.Bgr888 or
            VtfImageFormat.Rgb888Bluescreen or VtfImageFormat.Bgr888Bluescreen => w * h * 3,
            VtfImageFormat.Rgb565 or VtfImageFormat.Bgr565 or VtfImageFormat.Ia88 or
            VtfImageFormat.Bgrx5551 or VtfImageFormat.Bgra4444 or VtfImageFormat.Bgra5551 or
            VtfImageFormat.Uv88 => w * h * 2,
            VtfImageFormat.I8 or VtfImageFormat.P8 or VtfImageFormat.A8 => w * h,
            VtfImageFormat.Rgba16161616F or VtfImageFormat.Rgba16161616 => w * h * 8,
            _ => throw new NotSupportedException($"Unsupported VTF image format: {fmt}")
        };
        return sliceBytes * depth;
    }

    private static byte[] DecodeMipToRgba(ReadOnlySpan<byte> src, int w, int h, VtfImageFormat fmt)
    {
        byte[] dst = new byte[w * h * 4];
        switch (fmt)
        {
            case VtfImageFormat.Dxt1:
                DecodeDxt1(src, dst, w, h, oneBitAlpha: false);
                return dst;
            case VtfImageFormat.Dxt1OneBitAlpha:
                DecodeDxt1(src, dst, w, h, oneBitAlpha: true);
                return dst;
            case VtfImageFormat.Dxt3:
                DecodeDxt3(src, dst, w, h);
                return dst;
            case VtfImageFormat.Dxt5:
                DecodeDxt5(src, dst, w, h);
                return dst;
            case VtfImageFormat.Rgba8888:
                src[..(w * h * 4)].CopyTo(dst);
                return dst;
            case VtfImageFormat.Abgr8888:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 4;
                    dst[s] = src[s + 3]; dst[s + 1] = src[s + 2]; dst[s + 2] = src[s + 1]; dst[s + 3] = src[s];
                }
                return dst;
            case VtfImageFormat.Argb8888:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 4;
                    dst[s] = src[s + 1]; dst[s + 1] = src[s + 2]; dst[s + 2] = src[s + 3]; dst[s + 3] = src[s];
                }
                return dst;
            case VtfImageFormat.Bgra8888:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 4;
                    dst[s] = src[s + 2]; dst[s + 1] = src[s + 1]; dst[s + 2] = src[s]; dst[s + 3] = src[s + 3];
                }
                return dst;
            case VtfImageFormat.Bgrx8888:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 4;
                    dst[s] = src[s + 2]; dst[s + 1] = src[s + 1]; dst[s + 2] = src[s]; dst[s + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Rgb888:
            case VtfImageFormat.Rgb888Bluescreen:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 3, d = i * 4;
                    dst[d] = src[s]; dst[d + 1] = src[s + 1]; dst[d + 2] = src[s + 2]; dst[d + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Bgr888:
            case VtfImageFormat.Bgr888Bluescreen:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 3, d = i * 4;
                    dst[d] = src[s + 2]; dst[d + 1] = src[s + 1]; dst[d + 2] = src[s]; dst[d + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Rgb565:
            case VtfImageFormat.Bgr565:
                for (int i = 0; i < w * h; i++)
                {
                    ushort p = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(i * 2, 2));
                    byte r = (byte)(((p >> 11) & 0x1F) * 255 / 31);
                    byte g = (byte)(((p >> 5) & 0x3F) * 255 / 63);
                    byte b = (byte)((p & 0x1F) * 255 / 31);
                    int d = i * 4;
                    if (fmt == VtfImageFormat.Bgr565) { dst[d] = b; dst[d + 1] = g; dst[d + 2] = r; }
                    else { dst[d] = r; dst[d + 1] = g; dst[d + 2] = b; }
                    dst[d + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Bgra4444:
                for (int i = 0; i < w * h; i++)
                {
                    ushort p = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(i * 2, 2));
                    int d = i * 4;
                    dst[d]     = (byte)(((p >> 8) & 0xF) * 17);
                    dst[d + 1] = (byte)(((p >> 4) & 0xF) * 17);
                    dst[d + 2] = (byte)((p & 0xF) * 17);
                    dst[d + 3] = (byte)(((p >> 12) & 0xF) * 17);
                }
                return dst;
            case VtfImageFormat.Bgra5551:
                for (int i = 0; i < w * h; i++)
                {
                    ushort p = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(i * 2, 2));
                    int d = i * 4;
                    dst[d]     = (byte)(((p >> 10) & 0x1F) * 255 / 31);
                    dst[d + 1] = (byte)(((p >> 5) & 0x1F) * 255 / 31);
                    dst[d + 2] = (byte)((p & 0x1F) * 255 / 31);
                    dst[d + 3] = (byte)((p & 0x8000) != 0 ? 255 : 0);
                }
                return dst;
            case VtfImageFormat.I8:
                for (int i = 0; i < w * h; i++)
                {
                    byte v = src[i];
                    int d = i * 4;
                    dst[d] = v; dst[d + 1] = v; dst[d + 2] = v; dst[d + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Ia88:
                for (int i = 0; i < w * h; i++)
                {
                    byte v = src[i * 2];
                    byte a = src[i * 2 + 1];
                    int d = i * 4;
                    dst[d] = v; dst[d + 1] = v; dst[d + 2] = v; dst[d + 3] = a;
                }
                return dst;
            case VtfImageFormat.A8:
                for (int i = 0; i < w * h; i++)
                {
                    int d = i * 4;
                    dst[d] = 255; dst[d + 1] = 255; dst[d + 2] = 255; dst[d + 3] = src[i];
                }
                return dst;
            case VtfImageFormat.Uv88:
                for (int i = 0; i < w * h; i++)
                {
                    int d = i * 4;
                    dst[d] = (byte)((sbyte)src[i * 2] + 128);
                    dst[d + 1] = (byte)((sbyte)src[i * 2 + 1] + 128);
                    dst[d + 2] = 255;
                    dst[d + 3] = 255;
                }
                return dst;
            case VtfImageFormat.Rgba16161616F:
                for (int i = 0; i < w * h; i++)
                {
                    int s = i * 8, d = i * 4;
                    dst[d]     = HalfToByte(BinaryPrimitives.ReadHalfLittleEndian(src.Slice(s, 2)));
                    dst[d + 1] = HalfToByte(BinaryPrimitives.ReadHalfLittleEndian(src.Slice(s + 2, 2)));
                    dst[d + 2] = HalfToByte(BinaryPrimitives.ReadHalfLittleEndian(src.Slice(s + 4, 2)));
                    dst[d + 3] = HalfToByte(BinaryPrimitives.ReadHalfLittleEndian(src.Slice(s + 6, 2)));
                }
                return dst;
            default:
                throw new NotSupportedException($"Decoding VTF format {fmt} is not implemented.");
        }
    }

    private static byte HalfToByte(Half h)
    {
        float f = (float)h;
        if (float.IsNaN(f) || f <= 0f) return 0;
        if (f >= 1f) return 255;
        // Linear HDR -> approx sRGB byte
        float srgb = MathF.Pow(f, 1f / 2.2f);
        return (byte)System.Math.Clamp((int)MathF.Round(srgb * 255f), 0, 255);
    }

    private static void DecodeDxt1(ReadOnlySpan<byte> src, byte[] dst, int w, int h, bool oneBitAlpha)
    {
        int bw = (w + 3) / 4;
        int bh = (h + 3) / 4;
        Span<byte> r = stackalloc byte[4];
        Span<byte> g = stackalloc byte[4];
        Span<byte> b = stackalloc byte[4];
        Span<byte> a = stackalloc byte[4];

        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                int blockOff = (by * bw + bx) * 8;
                ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff, 2));
                ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff + 2, 2));
                uint codes = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(blockOff + 4, 4));

                Unpack565(c0, out r[0], out g[0], out b[0]);
                Unpack565(c1, out r[1], out g[1], out b[1]);
                a[0] = 255; a[1] = 255; a[2] = 255;

                if (c0 > c1 || !oneBitAlpha && c0 == c1)
                {
                    if (c0 > c1)
                    {
                        r[2] = (byte)((2 * r[0] + r[1] + 1) / 3);
                        g[2] = (byte)((2 * g[0] + g[1] + 1) / 3);
                        b[2] = (byte)((2 * b[0] + b[1] + 1) / 3);
                        r[3] = (byte)((r[0] + 2 * r[1] + 1) / 3);
                        g[3] = (byte)((g[0] + 2 * g[1] + 1) / 3);
                        b[3] = (byte)((b[0] + 2 * b[1] + 1) / 3);
                        a[3] = 255;
                    }
                    else
                    {
                        r[2] = (byte)((r[0] + r[1]) / 2);
                        g[2] = (byte)((g[0] + g[1]) / 2);
                        b[2] = (byte)((b[0] + b[1]) / 2);
                        r[3] = 0; g[3] = 0; b[3] = 0; a[3] = (byte)(oneBitAlpha ? 0 : 255);
                    }
                }
                else
                {
                    r[2] = (byte)((r[0] + r[1]) / 2);
                    g[2] = (byte)((g[0] + g[1]) / 2);
                    b[2] = (byte)((b[0] + b[1]) / 2);
                    r[3] = 0; g[3] = 0; b[3] = 0; a[3] = 0;
                }

                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    if (y >= h) continue;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        int idx = (int)((codes >> (2 * (py * 4 + px))) & 0x3);
                        if (x >= w) continue;
                        int d = (y * w + x) * 4;
                        dst[d] = r[idx]; dst[d + 1] = g[idx]; dst[d + 2] = b[idx]; dst[d + 3] = a[idx];
                    }
                }
            }
        }
    }

    private static void DecodeDxt3(ReadOnlySpan<byte> src, byte[] dst, int w, int h)
    {
        int bw = (w + 3) / 4;
        int bh = (h + 3) / 4;
        Span<byte> r = stackalloc byte[4];
        Span<byte> g = stackalloc byte[4];
        Span<byte> b = stackalloc byte[4];

        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                int blockOff = (by * bw + bx) * 16;
                ulong alphaBits = BinaryPrimitives.ReadUInt64LittleEndian(src.Slice(blockOff, 8));
                ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff + 8, 2));
                ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff + 10, 2));
                uint codes = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(blockOff + 12, 4));
                DecodeColorEndpointsOpaque(c0, c1, r, g, b);

                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    if (y >= h) continue;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        if (x >= w) continue;
                        int pix = py * 4 + px;
                        int idx = (int)((codes >> (2 * pix)) & 0x3);
                        byte alpha = (byte)(((alphaBits >> (4 * pix)) & 0xFUL) * 17);
                        int d = (y * w + x) * 4;
                        dst[d] = r[idx]; dst[d + 1] = g[idx]; dst[d + 2] = b[idx]; dst[d + 3] = alpha;
                    }
                }
            }
        }
    }

    private static void DecodeDxt5(ReadOnlySpan<byte> src, byte[] dst, int w, int h)
    {
        int bw = (w + 3) / 4;
        int bh = (h + 3) / 4;
        Span<byte> r = stackalloc byte[4];
        Span<byte> g = stackalloc byte[4];
        Span<byte> b = stackalloc byte[4];
        Span<byte> aLut = stackalloc byte[8];

        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                int blockOff = (by * bw + bx) * 16;
                byte a0 = src[blockOff];
                byte a1 = src[blockOff + 1];
                ulong aIdxBits = 0;
                for (int k = 0; k < 6; k++)
                    aIdxBits |= (ulong)src[blockOff + 2 + k] << (8 * k);

                aLut[0] = a0;
                aLut[1] = a1;
                if (a0 > a1)
                {
                    for (int i = 1; i <= 6; i++)
                        aLut[1 + i] = (byte)(((7 - i) * a0 + i * a1 + 3) / 7);
                }
                else
                {
                    for (int i = 1; i <= 4; i++)
                        aLut[1 + i] = (byte)(((5 - i) * a0 + i * a1 + 2) / 5);
                    aLut[6] = 0;
                    aLut[7] = 255;
                }

                ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff + 8, 2));
                ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(blockOff + 10, 2));
                uint codes = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(blockOff + 12, 4));
                DecodeColorEndpointsOpaque(c0, c1, r, g, b);

                for (int py = 0; py < 4; py++)
                {
                    int y = by * 4 + py;
                    if (y >= h) continue;
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px;
                        if (x >= w) continue;
                        int pix = py * 4 + px;
                        int cIdx = (int)((codes >> (2 * pix)) & 0x3);
                        int aIdx = (int)((aIdxBits >> (3 * pix)) & 0x7UL);
                        int d = (y * w + x) * 4;
                        dst[d] = r[cIdx]; dst[d + 1] = g[cIdx]; dst[d + 2] = b[cIdx]; dst[d + 3] = aLut[aIdx];
                    }
                }
            }
        }
    }

    private static void DecodeColorEndpointsOpaque(ushort c0, ushort c1, Span<byte> r, Span<byte> g, Span<byte> b)
    {
        Unpack565(c0, out r[0], out g[0], out b[0]);
        Unpack565(c1, out r[1], out g[1], out b[1]);
        r[2] = (byte)((2 * r[0] + r[1] + 1) / 3);
        g[2] = (byte)((2 * g[0] + g[1] + 1) / 3);
        b[2] = (byte)((2 * b[0] + b[1] + 1) / 3);
        r[3] = (byte)((r[0] + 2 * r[1] + 1) / 3);
        g[3] = (byte)((g[0] + 2 * g[1] + 1) / 3);
        b[3] = (byte)((b[0] + 2 * b[1] + 1) / 3);
    }

    private static void Unpack565(ushort c, out byte r, out byte g, out byte b)
    {
        r = (byte)((((c >> 11) & 0x1F) * 527 + 23) >> 6);
        g = (byte)((((c >> 5) & 0x3F) * 259 + 33) >> 6);
        b = (byte)(((c & 0x1F) * 527 + 23) >> 6);
    }
}

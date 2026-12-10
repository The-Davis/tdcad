using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Tdcad.Core.Interop.SourceEngine;

/// <summary>
/// Zero-dependency RGBA8888 PNG writer using ZLib + CRC32 chunks.
/// </summary>
public static class PngWriter
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void WriteRgbaPng(string path, int width, int height, byte[] rgba)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "PNG dimensions must be positive.");
        if (rgba.Length < width * height * 4)
            throw new ArgumentException("RGBA buffer is smaller than width * height * 4.", nameof(rgba));

        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        byte[] pngBytes;
        using (var ms = new MemoryStream())
        {
            ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

            byte[] ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 6; // RGBA
            WriteChunk(ms, "IHDR", ihdr);

            int rowBytes = width * 4;
            byte[] rawScanlines = new byte[height * (1 + rowBytes)];
            for (int y = 0; y < height; y++)
            {
                int dst = y * (1 + rowBytes);
                rawScanlines[dst] = 0; // filter None
                Buffer.BlockCopy(rgba, y * rowBytes, rawScanlines, dst + 1, rowBytes);
            }

            byte[] compressed;
            using (var cms = new MemoryStream())
            {
                using (var zlib = new ZLibStream(cms, CompressionLevel.Optimal, leaveOpen: true))
                    zlib.Write(rawScanlines, 0, rawScanlines.Length);
                compressed = cms.ToArray();
            }
            WriteChunk(ms, "IDAT", compressed);
            WriteChunk(ms, "IEND", []);
            pngBytes = ms.ToArray();
        }

        string tmp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        File.WriteAllBytes(tmp, pngBytes);
        File.Move(tmp, path, overwrite: true);
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        byte[] lenBuf = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        s.Write(lenBuf);

        byte[] typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        if (data.Length > 0) s.Write(data);

        uint crc = ComputeCrc32(typeBytes, data);
        byte[] crcBuf = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        s.Write(crcBuf);
    }

    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    private static uint ComputeCrc32(byte[] a, byte[] b)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte x in a) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
        foreach (byte x in b) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }
}

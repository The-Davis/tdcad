using System.Buffers.Binary;
using System.Text;

namespace Tdcad.Core.Interop.SourceEngine;

public interface ISourceArchive : IDisposable
{
    string SourcePath { get; }
    string DisplayName { get; }
    IReadOnlyList<string> Files { get; }
    bool Contains(string virtualPath);
    byte[]? ReadAllBytes(string virtualPath);
}

internal static class SourcePathUtil
{
    public static string Normalize(string path)
    {
        string p = path.Replace('\\', '/').Trim();
        while (p.StartsWith("./", StringComparison.Ordinal) || p.StartsWith('/'))
            p = p.StartsWith("./", StringComparison.Ordinal) ? p[2..] : p[1..];
        while (p.Contains("//", StringComparison.Ordinal))
            p = p.Replace("//", "/", StringComparison.Ordinal);
        return p.ToLowerInvariant();
    }

    public static string ReadNullTerminatedUtf8(BinaryReader br)
    {
        var bytes = new List<byte>(64);
        while (true)
        {
            int b = br.BaseStream.ReadByte();
            if (b <= 0) break;
            bytes.Add((byte)b);
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}

/// <summary>
/// Zero-dependency reader for Valve Pak (<c>*_dir.vpk</c>) v1 and v2 archives.
/// </summary>
public sealed class ValvePakArchive : ISourceArchive
{
    private sealed record VpkEntry(uint Crc, ushort PreloadBytes, ushort ArchiveIndex, uint Offset, uint Length, byte[] PreloadData);

    private readonly string _dirPath;
    private readonly string _basePath;
    private readonly long _dirDataStart;
    private readonly Dictionary<string, VpkEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _files = [];

    public string SourcePath => _dirPath;
    public string DisplayName { get; }
    public IReadOnlyList<string> Files => _files;

    public ValvePakArchive(string dirVpkPath)
    {
        _dirPath = Path.GetFullPath(dirVpkPath);
        DisplayName = Path.GetFileName(_dirPath);
        _basePath = _dirPath.EndsWith("_dir.vpk", StringComparison.OrdinalIgnoreCase)
            ? _dirPath[..^"_dir.vpk".Length]
            : Path.ChangeExtension(_dirPath, null)!;

        using var fs = new FileStream(_dirPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);

        uint sig = br.ReadUInt32();
        if (sig != 0x55AA1234u)
            throw new InvalidDataException($"Invalid VPK signature 0x{sig:X8} in {_dirPath}.");
        uint ver = br.ReadUInt32();
        uint treeSize = br.ReadUInt32();
        int headerSize = ver == 2 ? 28 : 12;
        if (ver == 2)
            fs.Seek(16, SeekOrigin.Current);
        else if (ver != 1)
            throw new NotSupportedException($"Unsupported VPK version {ver} in {_dirPath}.");

        _dirDataStart = headerSize + treeSize;

        while (true)
        {
            string ext = SourcePathUtil.ReadNullTerminatedUtf8(br);
            if (ext.Length == 0) break;
            while (true)
            {
                string dir = SourcePathUtil.ReadNullTerminatedUtf8(br);
                if (dir.Length == 0) break;
                while (true)
                {
                    string name = SourcePathUtil.ReadNullTerminatedUtf8(br);
                    if (name.Length == 0) break;

                    uint crc = br.ReadUInt32();
                    ushort preloadBytes = br.ReadUInt16();
                    ushort archiveIdx = br.ReadUInt16();
                    uint entryOffset = br.ReadUInt32();
                    uint entryLen = br.ReadUInt32();
                    ushort terminator = br.ReadUInt16();
                    if (terminator != 0xFFFF)
                        throw new InvalidDataException($"Corrupt VPK terminator in {_dirPath}.");

                    byte[] preload = preloadBytes > 0 ? br.ReadBytes(preloadBytes) : [];
                    string full = dir == " " ? $"{name}.{ext}" : $"{dir}/{name}.{ext}";
                    string norm = SourcePathUtil.Normalize(full);
                    _entries[norm] = new VpkEntry(crc, preloadBytes, archiveIdx, entryOffset, entryLen, preload);
                    _files.Add(norm);
                }
            }
        }
    }

    public bool Contains(string virtualPath) => _entries.ContainsKey(SourcePathUtil.Normalize(virtualPath));

    public byte[]? ReadAllBytes(string virtualPath)
    {
        if (!_entries.TryGetValue(SourcePathUtil.Normalize(virtualPath), out var e))
            return null;

        byte[] result = new byte[e.PreloadData.Length + (int)e.Length];
        if (e.PreloadData.Length > 0)
            Buffer.BlockCopy(e.PreloadData, 0, result, 0, e.PreloadData.Length);

        if (e.Length > 0)
        {
            string chunkPath = e.ArchiveIndex == 0x7FFF ? _dirPath : $"{_basePath}_{e.ArchiveIndex:D3}.vpk";
            long seekOffset = e.ArchiveIndex == 0x7FFF ? _dirDataStart + e.Offset : e.Offset;
            using var fs = new FileStream(chunkPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            fs.Seek(seekOffset, SeekOrigin.Begin);
            int readTotal = 0;
            while (readTotal < e.Length)
            {
                int n = fs.Read(result, e.PreloadData.Length + readTotal, (int)e.Length - readTotal);
                if (n <= 0) break;
                readTotal += n;
            }
        }
        return result;
    }

    public void Dispose() { }
}

/// <summary>
/// Reader for Garry's Mod Addon (<c>.gma</c>) archives as well as LZMA-compressed
/// Workshop <c>_legacy.bin</c> packages.
/// </summary>
public sealed class GmaArchive : ISourceArchive
{
    private sealed record GmaEntry(long DataRelativeOffset, long Size, uint Crc);

    private readonly string _path;
    private readonly byte[]? _decompressedBuffer;
    private readonly long _dataStartOffset;
    private readonly Dictionary<string, GmaEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _files = [];

    public string SourcePath => _path;
    public string DisplayName { get; }
    public string Title { get; }
    public string Author { get; }
    public string Description { get; }
    public bool IsLegacyCompressed { get; }
    public IReadOnlyList<string> Files => _files;

    public GmaArchive(string path, bool indexOnlyForLegacy = false)
    {
        _path = Path.GetFullPath(path);

        byte[] magic = new byte[4];
        using (var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            fs.ReadExactly(magic, 0, (int)System.Math.Min(4L, fs.Length));
        }

        if (magic[0] == (byte)'G' && magic[1] == (byte)'M' && magic[2] == (byte)'A' && magic[3] == (byte)'D')
        {
            using var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            (Title, Description, Author, _dataStartOffset) = ParseGmaIndex(fs, indexOnly: false);
            DisplayName = string.IsNullOrWhiteSpace(Title) ? Path.GetFileName(_path) : Title;
        }
        else
        {
            IsLegacyCompressed = true;
            byte[] rawCompressed = File.ReadAllBytes(_path);
            byte[] gmaBytes;
            if (indexOnlyForLegacy)
            {
                gmaBytes = LzmaDecoder.DecompressPrefix(rawCompressed, 1024 * 1024);
            }
            else
            {
                gmaBytes = LzmaDecoder.Decompress(rawCompressed);
                _decompressedBuffer = gmaBytes;
            }

            using var ms = new MemoryStream(gmaBytes, writable: false);
            try
            {
                (Title, Description, Author, _dataStartOffset) = ParseGmaIndex(ms, indexOnly: indexOnlyForLegacy);
            }
            catch (EndOfStreamException) when (indexOnlyForLegacy)
            {
                gmaBytes = LzmaDecoder.Decompress(rawCompressed);
                _decompressedBuffer = gmaBytes;
                using var msFull = new MemoryStream(gmaBytes, writable: false);
                (Title, Description, Author, _dataStartOffset) = ParseGmaIndex(msFull, indexOnly: false);
            }
            DisplayName = string.IsNullOrWhiteSpace(Title) ? Path.GetFileName(_path) : Title;
        }
    }

    private (string Title, string Desc, string Author, long DataStart) ParseGmaIndex(Stream s, bool indexOnly)
    {
        using var br = new BinaryReader(s, Encoding.UTF8, leaveOpen: true);
        Span<byte> hdr = stackalloc byte[4];
        if (br.Read(hdr) < 4 || hdr[0] != 'G' || hdr[1] != 'M' || hdr[2] != 'A' || hdr[3] != 'D')
            throw new InvalidDataException($"Archive {_path} is not a valid GMAD file.");

        byte fmtVer = br.ReadByte();
        br.ReadUInt64(); // SteamID
        br.ReadUInt64(); // Timestamp

        if (fmtVer > 1)
        {
            while (SourcePathUtil.ReadNullTerminatedUtf8(br).Length > 0) { }
        }

        string title = SourcePathUtil.ReadNullTerminatedUtf8(br);
        string desc = SourcePathUtil.ReadNullTerminatedUtf8(br);
        string author = SourcePathUtil.ReadNullTerminatedUtf8(br);
        br.ReadInt32(); // addon version

        long curRelOffset = 0;
        while (true)
        {
            uint idx = br.ReadUInt32();
            if (idx == 0) break;
            string fname = SourcePathUtil.ReadNullTerminatedUtf8(br);
            long fsize = br.ReadInt64();
            uint fcrc = br.ReadUInt32();

            string norm = SourcePathUtil.Normalize(fname);
            _entries[norm] = new GmaEntry(curRelOffset, fsize, fcrc);
            _files.Add(norm);
            curRelOffset += fsize;
        }

        long dataStart = s.Position;
        return (title, desc, author, dataStart);
    }

    public bool Contains(string virtualPath) => _entries.ContainsKey(SourcePathUtil.Normalize(virtualPath));

    public byte[]? ReadAllBytes(string virtualPath)
    {
        if (!_entries.TryGetValue(SourcePathUtil.Normalize(virtualPath), out var e))
            return null;

        long absOffset = _dataStartOffset + e.DataRelativeOffset;
        byte[] buf = new byte[e.Size];

        if (_decompressedBuffer is not null)
        {
            Buffer.BlockCopy(_decompressedBuffer, (int)absOffset, buf, 0, (int)e.Size);
            return buf;
        }

        using var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Seek(absOffset, SeekOrigin.Begin);
        int read = 0;
        while (read < e.Size)
        {
            int n = fs.Read(buf, read, (int)e.Size - read);
            if (n <= 0) break;
            read += n;
        }
        return buf;
    }

    public void Dispose() { }
}

/// <summary>
/// Wraps a loose unpacked folder on disk as an <see cref="ISourceArchive"/>.
/// </summary>
public sealed class LooseDirectoryArchive : ISourceArchive
{
    private readonly string _root;
    private readonly Dictionary<string, string> _filesByVirtual = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _files = [];

    public string SourcePath => _root;
    public string DisplayName { get; }
    public IReadOnlyList<string> Files => _files;

    public LooseDirectoryArchive(string rootDirectory)
    {
        _root = Path.GetFullPath(rootDirectory);
        DisplayName = Path.GetFileName(_root);
        if (!Directory.Exists(_root)) return;

        foreach (string full in Directory.EnumerateFiles(_root, "*.*", SearchOption.AllDirectories))
        {
            string norm = SourcePathUtil.Normalize(Path.GetRelativePath(_root, full));
            _filesByVirtual[norm] = full;
            _files.Add(norm);
        }
    }

    public bool Contains(string virtualPath) => _filesByVirtual.ContainsKey(SourcePathUtil.Normalize(virtualPath));

    public byte[]? ReadAllBytes(string virtualPath)
    {
        if (!_filesByVirtual.TryGetValue(SourcePathUtil.Normalize(virtualPath), out string? full))
            return null;
        return File.ReadAllBytes(full);
    }

    public void Dispose() { }
}

/// <summary>
/// Layered Source Engine virtual filesystem searching mounted archives (addons, loose folders, base VPKs)
/// from highest priority to lowest priority.
/// </summary>
public sealed class SourceFileSystem : IDisposable
{
    private readonly List<ISourceArchive> _mounts = [];

    public IReadOnlyList<ISourceArchive> Mounts => _mounts;

    public void Mount(ISourceArchive archive) => _mounts.Add(archive);

    public ISourceArchive MountPath(string path, bool prepend = false)
    {
        string full = Path.GetFullPath(path);
        ISourceArchive arch;
        if (Directory.Exists(full))
            arch = new LooseDirectoryArchive(full);
        else if (full.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
            arch = new ValvePakArchive(full);
        else
            arch = new GmaArchive(full);

        if (prepend) _mounts.Insert(0, arch);
        else _mounts.Add(arch);
        return arch;
    }

    public void MountGarrysModDefaults(string gmodDir)
    {
        string fullGmod = Path.GetFullPath(gmodDir);
        string gameRoot = Directory.GetParent(fullGmod)?.FullName ?? fullGmod;

        string[] candidates =
        [
            Path.Combine(fullGmod, "garrysmod_dir.vpk"),
            Path.Combine(fullGmod, "fallbacks_dir.vpk"),
            Path.Combine(gameRoot, "sourceengine", "hl2_misc_dir.vpk"),
            Path.Combine(gameRoot, "sourceengine", "hl2_textures_dir.vpk"),
            Path.Combine(gameRoot, "sourceengine", "content_hl2_dir.vpk"),
            Path.Combine(gameRoot, "sourceengine", "content_cstrike_dir.vpk")
        ];

        foreach (string c in candidates)
        {
            if (File.Exists(c))
            {
                try { Mount(new ValvePakArchive(c)); }
                catch { /* Skip unreadable optional mount */ }
            }
        }
    }

    public bool Exists(string virtualPath)
    {
        string norm = SourcePathUtil.Normalize(virtualPath);
        foreach (var m in _mounts)
            if (m.Contains(norm)) return true;
        return false;
    }

    public byte[]? ReadAllBytes(string virtualPath)
    {
        string norm = SourcePathUtil.Normalize(virtualPath);
        foreach (var m in _mounts)
        {
            var data = m.ReadAllBytes(norm);
            if (data is not null) return data;
        }
        return null;
    }

    public string? ReadAllText(string virtualPath)
    {
        var bytes = ReadAllBytes(virtualPath);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes);
    }

    public void Dispose()
    {
        foreach (var m in _mounts) m.Dispose();
        _mounts.Clear();
    }
}

public sealed record SourceAddonCatalogEntry(
    string SourceKind,
    string AddonId,
    string AddonName,
    string ArchivePath,
    IReadOnlyList<string> ModelPaths);

public static class SourceCatalogScanner
{
    public static List<SourceAddonCatalogEntry> Scan(string? gmodDir, string? workshopDir, string? filter = null)
    {
        var results = new List<SourceAddonCatalogEntry>();

        if (!string.IsNullOrWhiteSpace(gmodDir) && Directory.Exists(gmodDir))
        {
            string gameRoot = Directory.GetParent(Path.GetFullPath(gmodDir))?.FullName ?? gmodDir;
            string[] vpks =
            [
                Path.Combine(gmodDir, "garrysmod_dir.vpk"),
                Path.Combine(gameRoot, "sourceengine", "hl2_misc_dir.vpk")
            ];
            foreach (string vpk in vpks)
            {
                if (!File.Exists(vpk)) continue;
                using var arch = new ValvePakArchive(vpk);
                var mdls = FilterModels(arch.Files, filter);
                if (mdls.Count > 0)
                    results.Add(new SourceAddonCatalogEntry("VPK", Path.GetFileNameWithoutExtension(vpk), arch.DisplayName, vpk, mdls));
            }
        }

        if (!string.IsNullOrWhiteSpace(workshopDir) && Directory.Exists(workshopDir))
        {
            foreach (string sub in Directory.EnumerateDirectories(workshopDir).OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            {
                string wid = Path.GetFileName(sub);
                string? pkg = Directory.EnumerateFiles(sub, "*.gma").FirstOrDefault()
                           ?? Directory.EnumerateFiles(sub, "*.bin").FirstOrDefault();
                if (pkg is null) continue;

                try
                {
                    using var gma = new GmaArchive(pkg, indexOnlyForLegacy: true);
                    var mdls = FilterModels(gma.Files, filter);
                    bool nameMatches = string.IsNullOrWhiteSpace(filter) ||
                                       gma.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                       wid.Contains(filter, StringComparison.OrdinalIgnoreCase);
                    if (!nameMatches && mdls.Count == 0) continue;
                    if (nameMatches && mdls.Count == 0)
                        mdls = FilterModels(gma.Files, null);
                    if (mdls.Count > 0)
                        results.Add(new SourceAddonCatalogEntry(gma.IsLegacyCompressed ? "Workshop-LZMA" : "Workshop-GMA", wid, gma.DisplayName, pkg, mdls));
                }
                catch
                {
                    // Skip corrupt or non-GMA workshop item
                }
            }
        }

        return results;
    }

    private static List<string> FilterModels(IReadOnlyList<string> files, string? filter)
    {
        return files
            .Where(f => f.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(filter) || f.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

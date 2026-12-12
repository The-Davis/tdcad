using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed class LDrawImportOptions
{
    public string LDrawLibraryRoot { get; set; } = "ldraw";
    public double LduToMeters { get; set; } = 0.10;           // 0.10 m/LDU -> 1280 LDU ship = 128m capital ship! (Real LEGO scale = 0.0004)
    public bool StripLegoStuds { get; set; } = true;          // Strips stud*.dat, stug*.dat, logo*.dat, underside tubes
    public bool StripUndersideCavities { get; set; } = true;  // Strips hidden under-brick hollow primitives (box4-5, etc.)
    public bool WeldInternalFaces { get; set; } = true;       // Culls opposing touching faces between adjacent bricks!
    public bool JoinAdjacentBlocks { get; set; } = true;      // Converts rectangular bricks/plates/tiles into BOXes & joins touching same-material blocks!
    public bool ModernizeSciFiMaterials { get; set; } = true; // Brushed armor/gunmetal PBR finishes instead of LEGO plastic
    public bool IncludeEdgeLines { get; set; } = false;       // Type-2 LDraw edge lines
    public bool CenterModelOnOrigin { get; set; } = true;     // Centers bounding box XZ on origin
    public bool KeepLayerPerSubmodel { get; set; } = true;    // Assigns each .ldr submodel to its own toggleable LAYER
    public bool PreserveSubmodelBlocks { get; set; } = false; // Packages each .ldr submodel into BEGIN SUBMODEL / END SUBMODEL
    public bool PreserveExternalSubmodelRefs { get; set; } = false; // Emits REF <child>.tdcad instead of inlining child .ldr submodels!
    public bool HollowInterior { get; set; } = false;         // Culls completely occluded interior faces/boxes via multi-view exterior visibility
    public int HollowResolution { get; set; } = 1024;         // Per-view orthographic z-buffer resolution for HollowInterior
    public int MaxRecursionDepth { get; set; } = 24;
    public Dictionary<string, string> PartSubstitutions { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ExcludedSubmodels { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ExcludedParts { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Custom part filenames in the model directory that must always be inlined (never emitted as external REFs).</summary>
    public HashSet<string> InlineParts { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record LDrawPartReferenceInfo(
    string PartName,
    string SubmodelLayer,
    int ColorCode,
    Vec3 PositionTdcad,
    Mat4 MatrixLdu);

public sealed record LDrawConversionReport(
    string SourceFile,
    int SourceSubmodels,
    int SourcePartInstances,
    int StudsStripped,
    int RawFacesEmitted,
    int InternalFacesWelded,
    int FinalFaces,
    List<string> MissingParts,
    List<string> UsedLibraryFiles,
    List<LDrawPartReferenceInfo> PartInstances,
    BBox BoundsMeters,
    int HollowedFacesRemoved = 0);

public sealed record LDrawLibraryBatchReport(
    int PrimitivesConverted,
    int PartsConverted,
    int FailedCount,
    List<string> Errors,
    string OutputRoot);

public sealed record LDrawDirectoryBatchReport(
    int FilesConverted,
    int TotalSubmodelRefsEmitted,
    int FailedCount,
    List<string> OutputFiles,
    List<string> Errors);

internal readonly struct LDrawMatrix3x4
{
    public readonly double Tx, Ty, Tz;
    public readonly double A, B, C, D, E, F, G, H, I;

    public static LDrawMatrix3x4 Identity => new(0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1);

    public LDrawMatrix3x4(double tx, double ty, double tz,
        double a, double b, double c,
        double d, double e, double f,
        double g, double h, double i)
    {
        Tx = tx; Ty = ty; Tz = tz;
        A = a; B = b; C = c;
        D = d; E = e; F = f;
        G = g; H = h; I = i;
    }

    public double Determinant =>
        A * (E * I - F * H) - B * (D * I - F * G) + C * (D * H - E * G);

    public Vec3 Transform(Vec3 p) => new(
        A * p.X + B * p.Y + C * p.Z + Tx,
        D * p.X + E * p.Y + F * p.Z + Ty,
        G * p.X + H * p.Y + I * p.Z + Tz);

    public static LDrawMatrix3x4 Multiply(LDrawMatrix3x4 p, LDrawMatrix3x4 c)
    {
        return new LDrawMatrix3x4(
            p.A * c.Tx + p.B * c.Ty + p.C * c.Tz + p.Tx,
            p.D * c.Tx + p.E * c.Ty + p.F * c.Tz + p.Ty,
            p.G * c.Tx + p.H * c.Ty + p.I * c.Tz + p.Tz,

            p.A * c.A + p.B * c.D + p.C * c.G,
            p.A * c.B + p.B * c.E + p.C * c.H,
            p.A * c.C + p.B * c.F + p.C * c.I,

            p.D * c.A + p.E * c.D + p.F * c.G,
            p.D * c.B + p.E * c.E + p.F * c.H,
            p.D * c.C + p.E * c.F + p.F * c.I,

            p.G * c.A + p.H * c.D + p.I * c.G,
            p.G * c.B + p.H * c.E + p.I * c.H,
            p.G * c.C + p.H * c.F + p.I * c.I);
    }

    public Mat4 ToMat4() => new(
        A, B, C, Tx,
        D, E, F, Ty,
        G, H, I, Tz,
        0, 0, 0, 1);
}

public static class LDrawConverter
{
    private static readonly string[] StudPrefixes =
    [
        "stud", "stug", "logo"
    ];

    private static readonly HashSet<string> UndersidePrimitives = new(StringComparer.OrdinalIgnoreCase)
    {
        "box4-5.dat", "box4-7a.dat", "box4-1.dat", "box4-1a.dat", "peghole.dat"
    };

    public static bool IsStudPrimitive(string referenceName)
    {
        string file = Path.GetFileName(referenceName.Replace('\\', '/'));
        if (string.IsNullOrEmpty(file)) return false;
        string lower = file.ToLowerInvariant();
        foreach (string p in StudPrefixes)
        {
            if (lower.StartsWith(p, StringComparison.Ordinal) &&
                (lower == p + ".dat" || lower.Length > p.Length && (char.IsDigit(lower[p.Length]) || lower[p.Length] == '-' || lower[p.Length] == '_')))
            {
                return true;
            }
        }
        return false;
    }

    public static bool IsUndersidePrimitive(string referenceName)
    {
        string file = Path.GetFileName(referenceName.Replace('\\', '/'));
        return UndersidePrimitives.Contains(file);
    }

    /// <summary>
    /// Converts a single LDraw `.ldr` / `.mpd` / `.dat` file into a full TDCAD `.tdcad` document
    /// with optional LEGO stud stripping, internal shared-face welding, coordinate conversion (Y-up, +Z bow),
    /// per-submodel layers, and modernized PBR materials.
    /// </summary>
    public static (string TdcadSource, List<TdcadElement> Elements, LDrawConversionReport Report) ConvertModelToTdcad(
        string modelPath,
        LDrawImportOptions options)
    {
        string fullModelPath = Path.GetFullPath(modelPath);
        string modelDir = Path.GetDirectoryName(fullModelPath) ?? "";
        string libRoot = Path.GetFullPath(options.LDrawLibraryRoot);
        var colorTable = LDrawColorTable.LoadFromLibrary(libRoot);

        // Parse MPD embedded subfiles if present
        var mpdFiles = ParseMpdEmbeddedFiles(fullModelPath, out var rootLines);

        var fileLineCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var usedLibFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missingParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedColorCodes = new HashSet<int>();
        var lineColorCodes = new HashSet<int>();
        var partInstances = new List<LDrawPartReferenceInfo>();
        var submodelLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var emittedFaces = new List<EmittedFace>();
        var emittedBoxes = new List<JoinedBox>();
        var emittedLines = new List<LineElement>();
        var emittedRefs  = new List<RefElement>();
        int studsStripped = 0;
        int submodelCount = 0;

        // Cache whether a library part (.dat) is a pure rectangular axis-aligned box after stud stripping (bricks, plates, tiles!)
        var pureBoxCache = new Dictionary<string, BBox?>(StringComparer.OrdinalIgnoreCase);

        BBox? TryGetPureAxisAlignedBoxLdu(string partPath)
        {
            if (pureBoxCache.TryGetValue(partPath, out var cached)) return cached;
            var localFaces = new List<(Vec3 p1, Vec3 p2, Vec3 p3, Vec3? p4)>();

            void CollectLocal(string[] lns, string dir, LDrawMatrix3x4 m, int d)
            {
                if (d > 8) return;
                foreach (string r in lns)
                {
                    var t = r.Trim().Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                    if (t.Length == 0) continue;
                    if (t[0] == "1" && t.Length >= 15)
                    {
                        string rn = string.Join(' ', t.Skip(14)).Trim();
                        if (IsStudPrimitive(rn) || IsUndersidePrimitive(rn)) continue;
                        // Skip hollow underside tubes inside bricks (4-4cylo, 4-4cyli, 4-4edge, 4-4ring) ONLY if part name is standard brick/plate/tile
                        string fn = Path.GetFileName(rn.Replace('\\', '/')).ToLowerInvariant();
                        if (fn.StartsWith("4-4cyl") || fn.StartsWith("4-4ring") || fn.StartsWith("4-4disc") || fn.StartsWith("4-4ndis"))
                        {
                            // Keep it so non-rectangular round parts are NOT misclassified as pure boxes!
                            localFaces.Add((new Vec3(0.123, 0.456, 0.789), new Vec3(1, 2, 3), new Vec3(-1, 5, 2), null)); // forces non-box!
                            return;
                        }
                        string? p = ResolveFilePath(rn, dir);
                        if (p is null) continue;
                        if (!fileLineCache.TryGetValue(p, out var subLns))
                        {
                            subLns = File.ReadAllLines(p);
                            fileLineCache[p] = subLns;
                        }
                        var lm = new LDrawMatrix3x4(ParseD(t[2]), ParseD(t[3]), ParseD(t[4]),
                            ParseD(t[5]), ParseD(t[6]), ParseD(t[7]),
                            ParseD(t[8]), ParseD(t[9]), ParseD(t[10]),
                            ParseD(t[11]), ParseD(t[12]), ParseD(t[13]));
                        CollectLocal(subLns, Path.GetDirectoryName(p) ?? dir, LDrawMatrix3x4.Multiply(m, lm), d + 1);
                    }
                    else if (t[0] == "3" && t.Length >= 11)
                    {
                        localFaces.Add((
                            m.Transform(new Vec3(ParseD(t[2]), ParseD(t[3]), ParseD(t[4]))),
                            m.Transform(new Vec3(ParseD(t[5]), ParseD(t[6]), ParseD(t[7]))),
                            m.Transform(new Vec3(ParseD(t[8]), ParseD(t[9]), ParseD(t[10]))), null));
                    }
                    else if (t[0] == "4" && t.Length >= 14)
                    {
                        localFaces.Add((
                            m.Transform(new Vec3(ParseD(t[2]), ParseD(t[3]), ParseD(t[4]))),
                            m.Transform(new Vec3(ParseD(t[5]), ParseD(t[6]), ParseD(t[7]))),
                            m.Transform(new Vec3(ParseD(t[8]), ParseD(t[9]), ParseD(t[10]))),
                            m.Transform(new Vec3(ParseD(t[11]), ParseD(t[12]), ParseD(t[13])))));
                    }
                }
            }

            if (!fileLineCache.TryGetValue(partPath, out var rootPartLns))
            {
                rootPartLns = File.ReadAllLines(partPath);
                fileLineCache[partPath] = rootPartLns;
            }
            // Only treat standard rectangular LEGO bricks/plates/tiles (check header title for Brick/Plate/Tile without Slope/Round/Wedge/Wing/Clip/Hinge/Handle/Hole/Grille!)
            string header = rootPartLns.FirstOrDefault(l => l.TrimStart().StartsWith("0 ")) ?? "";
            bool looksRectBrick =
                (header.Contains("Brick", StringComparison.OrdinalIgnoreCase) ||
                 header.Contains("Plate", StringComparison.OrdinalIgnoreCase) ||
                 header.Contains("Tile", StringComparison.OrdinalIgnoreCase)) &&
                !header.Contains("Slope", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Round", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Wedge", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Wing", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Clip", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Handle", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Hinge", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Hole", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Grille", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Headlight", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Modified", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Arch", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Corner", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Facet", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Cylinder", StringComparison.OrdinalIgnoreCase) &&
                !header.Contains("Technic", StringComparison.OrdinalIgnoreCase);

            if (!looksRectBrick)
            {
                pureBoxCache[partPath] = null;
                return null;
            }

            CollectLocal(rootPartLns, Path.GetDirectoryName(partPath) ?? libRoot, LDrawMatrix3x4.Identity, 0);
            if (localFaces.Count == 0)
            {
                pureBoxCache[partPath] = null;
                return null;
            }

            var bb = BBox.Empty;
            foreach (var f in localFaces)
            {
                bb.Expand(f.p1); bb.Expand(f.p2); bb.Expand(f.p3);
                if (f.p4.HasValue) bb.Expand(f.p4.Value);
            }
            if (!bb.IsValid || bb.Size.X < 1 || bb.Size.Y < 1 || bb.Size.Z < 1)
            {
                pureBoxCache[partPath] = null;
                return null;
            }

            pureBoxCache[partPath] = bb;
            return bb;
        }

        string? ResolveFilePath(string rawRef, string currentDir)
        {
            string norm = rawRef.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (options.PartSubstitutions.TryGetValue(Path.GetFileName(norm), out string? sub))
                norm = sub;

            string baseFile = Path.GetFileName(norm);
            string[] candidates =
            [
                Path.Combine(currentDir, norm),
                Path.Combine(modelDir, norm),
                Path.Combine(libRoot, "parts", norm),
                Path.Combine(libRoot, "p", norm),
                Path.Combine(libRoot, "parts", "s", norm),
                Path.Combine(libRoot, "p", "48", norm),
                Path.Combine(libRoot, "models", norm),
                // Fallback for flat custom subparts (e.g. s\30363bs1.dat placed directly in the model folder or Subparts/)
                Path.Combine(currentDir, baseFile),
                Path.Combine(modelDir, baseFile),
                Path.Combine(currentDir, "Subparts", baseFile),
                Path.Combine(modelDir, "Subparts", baseFile)
            ];
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return Path.GetFullPath(c);
            }
            // Legacy unofficial LDraw parts (e.g. x464.dat) graduated to official numbers by dropping the 'x' prefix (464.dat -> 42022.dat)
            if (baseFile.Length > 5 && (baseFile[0] == 'x' || baseFile[0] == 'X') && char.IsDigit(baseFile[1]))
            {
                string stripped = Path.Combine(libRoot, "parts", baseFile[1..]);
                if (File.Exists(stripped)) return Path.GetFullPath(stripped);
            }
            return null;
        }

        string[]? LoadLines(string rawRef, string currentDir, out string resolvedDir, out bool isUserSubmodel, out string? resolvedPath)
        {
            resolvedPath = null;
            string cleanKey = Path.GetFileName(rawRef.Replace('\\', '/'));
            if (mpdFiles.TryGetValue(cleanKey, out var embedded) || mpdFiles.TryGetValue(rawRef.Trim(), out embedded))
            {
                resolvedDir = modelDir;
                isUserSubmodel = true;
                return embedded;
            }

            string? path = ResolveFilePath(rawRef, currentDir);
            if (path is null)
            {
                resolvedDir = currentDir;
                isUserSubmodel = false;
                return null;
            }

            resolvedPath = path;
            resolvedDir = Path.GetDirectoryName(path) ?? currentDir;
            bool inLibrary = path.StartsWith(libRoot, StringComparison.OrdinalIgnoreCase);
            bool forceInline = options.InlineParts.Contains(Path.GetFileName(path));
            isUserSubmodel = !forceInline &&
                             (path.EndsWith(".ldr", StringComparison.OrdinalIgnoreCase) ||
                              (!inLibrary && path.StartsWith(modelDir, StringComparison.OrdinalIgnoreCase)));
            if (!isUserSubmodel)
                usedLibFiles.Add(path);

            if (!fileLineCache.TryGetValue(path, out var lines))
            {
                lines = File.ReadAllLines(path);
                fileLineCache[path] = lines;
            }
            return lines;
        }

        void EmitFile(string[] lines, string currentDir, LDrawMatrix3x4 xform, int inheritedColor, string activeLayer, bool parentInverted, int depth)
        {
            if (depth > options.MaxRecursionDepth) return;

            bool localInvertNext = false;
            bool bfcCw = false;

            foreach (string raw in lines)
            {
                string trimmed = raw.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                var tok = trimmed.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length == 0) continue;

                if (tok[0] == "0")
                {
                    if (tok.Length >= 3 && tok[1].Equals("BFC", StringComparison.OrdinalIgnoreCase))
                    {
                        if (tok[2].Equals("INVERTNEXT", StringComparison.OrdinalIgnoreCase))
                            localInvertNext = true;
                        else if (tok.Length >= 4 && tok[2].Equals("CERTIFY", StringComparison.OrdinalIgnoreCase))
                            bfcCw = tok[3].Equals("CW", StringComparison.OrdinalIgnoreCase);
                        else if (tok[2].Equals("CW", StringComparison.OrdinalIgnoreCase))
                            bfcCw = true;
                        else if (tok[2].Equals("CCW", StringComparison.OrdinalIgnoreCase))
                            bfcCw = false;
                    }
                    continue;
                }

                if (tok[0] == "1" && tok.Length >= 15)
                {
                    int cCode = ParseColorCode(tok[1], inheritedColor);
                    double tx = ParseD(tok[2]), ty = ParseD(tok[3]), tz = ParseD(tok[4]);
                    double a = ParseD(tok[5]), b = ParseD(tok[6]), c = ParseD(tok[7]);
                    double d = ParseD(tok[8]), e = ParseD(tok[9]), f = ParseD(tok[10]);
                    double g = ParseD(tok[11]), h = ParseD(tok[12]), i = ParseD(tok[13]);
                    string refName = string.Join(' ', tok.Skip(14)).Trim();

                    bool invertThis = localInvertNext;
                    localInvertNext = false;

                    if (options.StripLegoStuds && IsStudPrimitive(refName))
                    {
                        studsStripped++;
                        continue;
                    }
                    if (options.StripUndersideCavities && IsUndersidePrimitive(refName))
                    {
                        studsStripped++;
                        continue;
                    }

                    string bareRef = Path.GetFileName(refName.Replace('\\', '/'));
                    bool isExcludedSub = options.ExcludedSubmodels.Contains(bareRef) ||
                                         options.ExcludedSubmodels.Contains(Path.GetFileNameWithoutExtension(bareRef));
                    bool isExcludedPart = options.ExcludedParts.Contains(bareRef);
                    if (isExcludedSub || isExcludedPart)
                    {
                        var exM = new LDrawMatrix3x4(tx, ty, tz, a, b, c, d, e, f, g, h, i);
                        var exComb = LDrawMatrix3x4.Multiply(xform, exM);
                        partInstances.Add(new LDrawPartReferenceInfo(
                            bareRef, activeLayer, cCode,
                            ToTdcad(new Vec3(exComb.Tx, exComb.Ty, exComb.Tz), options.LduToMeters),
                            exComb.ToMat4()));
                        continue;
                    }

                    var localM = new LDrawMatrix3x4(tx, ty, tz, a, b, c, d, e, f, g, h, i);
                    var combined = LDrawMatrix3x4.Multiply(xform, localM);
                    bool flipWind = parentInverted ^ invertThis ^ (localM.Determinant < 0);

                    var childLines = LoadLines(refName, currentDir, out string childDir, out bool isSubmodel, out string? resolvedPartPath);
                    if (childLines is null)
                    {
                        missingParts.Add(refName);
                        // Still record part instance position so bespoke tools can inspect or replace missing parts!
                        partInstances.Add(new LDrawPartReferenceInfo(
                            refName, activeLayer, cCode,
                            ToTdcad(new Vec3(combined.Tx, combined.Ty, combined.Tz), options.LduToMeters),
                            combined.ToMat4()));
                        continue;
                    }

                    string childLayer = activeLayer;
                    if (isSubmodel)
                    {
                        submodelCount++;
                        if (options.KeepLayerPerSubmodel)
                        {
                            childLayer = SanitizeLayerName(Path.GetFileNameWithoutExtension(refName));
                            submodelLayers.Add(childLayer);
                        }

                        // Preserve external .ldr submodel as a modular TDCAD REF instead of inlining!
                        if (options.PreserveExternalSubmodelRefs && depth == 0)
                        {
                            string targetTdcad = Path.ChangeExtension(Path.GetFileName(refName.Replace('\\', '/')), ".tdcad");
                            DecomposeLDrawSubmodelToTdcad(combined, options.LduToMeters, out Vec3 refPos, out Vec3 refRot, out Vec3 refScale);
                            emittedRefs.Add(new RefElement
                            {
                                Target = targetTdcad,
                                Position = refPos,
                                RotationDeg = refRot,
                                Scale = refScale,
                                Layer = childLayer
                            });
                            continue;
                        }
                    }
                    else if (depth <= 2)
                    {
                        // Top-level or submodel-level LEGO part instance (not nested primitive)
                        partInstances.Add(new LDrawPartReferenceInfo(
                            refName, activeLayer, cCode,
                            ToTdcad(new Vec3(combined.Tx, combined.Ty, combined.Tz), options.LduToMeters),
                            combined.ToMat4()));

                        // Fast-path: convert rectangular axis-aligned LEGO bricks/plates/tiles directly into clean BOX primitives so adjacent blocks can fuse seamlessly!
                        if (options.JoinAdjacentBlocks && resolvedPartPath is not null && IsAxisAlignedRotation(combined))
                        {
                            var localBox = TryGetPureAxisAlignedBoxLdu(resolvedPartPath);
                            if (localBox.HasValue)
                            {
                                var lb = localBox.Value;
                                var worldBox = BBox.Empty;
                                worldBox.Expand(ToTdcad(combined.Transform(new Vec3(lb.Min.X, lb.Min.Y, lb.Min.Z)), options.LduToMeters));
                                worldBox.Expand(ToTdcad(combined.Transform(new Vec3(lb.Max.X, lb.Max.Y, lb.Max.Z)), options.LduToMeters));
                                usedColorCodes.Add(cCode);
                                emittedBoxes.Add(new JoinedBox(cCode, activeLayer, worldBox.Min, worldBox.Max));
                                studsStripped++;
                                continue;
                            }
                        }
                    }

                    EmitFile(childLines, childDir, combined, cCode, childLayer, flipWind, depth + 1);
                    continue;
                }

                localInvertNext = false;

                if (tok[0] == "3" && tok.Length >= 11)
                {
                    int cCode = ParseColorCode(tok[1], inheritedColor);
                    usedColorCodes.Add(cCode);
                    Vec3 p1 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[2]), ParseD(tok[3]), ParseD(tok[4]))), options.LduToMeters);
                    Vec3 p2 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[5]), ParseD(tok[6]), ParseD(tok[7]))), options.LduToMeters);
                    Vec3 p3 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[8]), ParseD(tok[9]), ParseD(tok[10]))), options.LduToMeters);
                    if (parentInverted ^ bfcCw) (p2, p3) = (p3, p2);
                    emittedFaces.Add(new EmittedFace(cCode, activeLayer, false, p1, p2, p3, Vec3.Zero));
                }
                else if (tok[0] == "4" && tok.Length >= 14)
                {
                    int cCode = ParseColorCode(tok[1], inheritedColor);
                    usedColorCodes.Add(cCode);
                    Vec3 p1 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[2]), ParseD(tok[3]), ParseD(tok[4]))), options.LduToMeters);
                    Vec3 p2 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[5]), ParseD(tok[6]), ParseD(tok[7]))), options.LduToMeters);
                    Vec3 p3 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[8]), ParseD(tok[9]), ParseD(tok[10]))), options.LduToMeters);
                    Vec3 p4 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[11]), ParseD(tok[12]), ParseD(tok[13]))), options.LduToMeters);
                    if (parentInverted ^ bfcCw) (p2, p4) = (p4, p2);
                    emittedFaces.Add(new EmittedFace(cCode, activeLayer, true, p1, p2, p3, p4));
                }
                else if (options.IncludeEdgeLines && tok[0] == "2" && tok.Length >= 8)
                {
                    int cCode = ParseColorCode(tok[1], inheritedColor);
                    usedColorCodes.Add(cCode);
                    lineColorCodes.Add(cCode);
                    Vec3 p1 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[2]), ParseD(tok[3]), ParseD(tok[4]))), options.LduToMeters);
                    Vec3 p2 = ToTdcad(xform.Transform(new Vec3(ParseD(tok[5]), ParseD(tok[6]), ParseD(tok[7]))), options.LduToMeters);
                    emittedLines.Add(new LineElement { Material = colorTable.Resolve(cCode).Name, Layer = activeLayer, P1 = p1, P2 = p2 });
                }
            }
        }

        string rootLayer = SanitizeLayerName(Path.GetFileNameWithoutExtension(fullModelPath));
        submodelLayers.Add(rootLayer);
        EmitFile(rootLines, modelDir, LDrawMatrix3x4.Identity, 7, rootLayer, false, 0);

        int rawFaceCount = emittedFaces.Count + emittedBoxes.Count * 6;

        // Join touching same-material, same-layer rectangular BOX bricks into unified seamless solid slabs!
        int boxesMerged = 0;
        if (options.JoinAdjacentBlocks && emittedBoxes.Count > 1)
        {
            int before = emittedBoxes.Count;
            emittedBoxes = MergeAdjacentBoxes(emittedBoxes);
            boxesMerged = before - emittedBoxes.Count;
        }

        // Weld / cull hidden touching internal faces between remaining non-box parts!
        int weldedRemoved = boxesMerged * 2;
        if (options.WeldInternalFaces && emittedFaces.Count > 0)
        {
            (emittedFaces, int faceWelds) = CullTouchingInternalFaces(emittedFaces);
            weldedRemoved += faceWelds;
        }

        // Compute bounds & optional centering on origin
        var bounds = BBox.Empty;
        foreach (var bx in emittedBoxes)
        {
            bounds.Expand(bx.Min); bounds.Expand(bx.Max);
        }
        foreach (var f in emittedFaces)
        {
            bounds.Expand(f.P1); bounds.Expand(f.P2); bounds.Expand(f.P3);
            if (f.IsQuad) bounds.Expand(f.P4);
        }

        Vec3 offset = Vec3.Zero;
        if (options.CenterModelOnOrigin && bounds.IsValid)
        {
            offset = new Vec3(-bounds.Center.X, -bounds.Center.Y, -bounds.Center.Z);
            for (int k = 0; k < emittedBoxes.Count; k++)
                emittedBoxes[k] = emittedBoxes[k] with { Min = emittedBoxes[k].Min + offset, Max = emittedBoxes[k].Max + offset };
            for (int k = 0; k < emittedFaces.Count; k++)
            {
                var f = emittedFaces[k];
                emittedFaces[k] = f with
                {
                    P1 = f.P1 + offset,
                    P2 = f.P2 + offset,
                    P3 = f.P3 + offset,
                    P4 = f.IsQuad ? f.P4 + offset : Vec3.Zero
                };
            }
            foreach (var ln in emittedLines)
            {
                ln.P1 += offset;
                ln.P2 += offset;
            }
            for (int k = 0; k < partInstances.Count; k++)
                partInstances[k] = partInstances[k] with { PositionTdcad = partInstances[k].PositionTdcad + offset };

            var shifted = BBox.Empty;
            shifted.Expand(bounds.Min + offset);
            shifted.Expand(bounds.Max + offset);
            bounds = shifted;
        }

        // Optional multi-view exterior visibility culling (hollows out buried interior bricks/Technic frames!)
        int hollowedRemoved = 0;
        if (options.HollowInterior && bounds.IsValid && (emittedFaces.Count > 0 || emittedBoxes.Count > 0))
        {
            (emittedFaces, emittedBoxes, hollowedRemoved) = HollowInteriorGeometry(
                emittedFaces, emittedBoxes, bounds, colorTable, options.HollowResolution);

            // Prune layers and materials that belonged exclusively to culled interior geometry
            var activeLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootLayer };
            foreach (var bx in emittedBoxes) activeLayers.Add(bx.Layer);
            foreach (var f in emittedFaces) activeLayers.Add(f.Layer);
            foreach (var ln in emittedLines) activeLayers.Add(ln.Layer);
            foreach (var r in emittedRefs) activeLayers.Add(r.Layer);
            submodelLayers.IntersectWith(activeLayers);

            usedColorCodes.Clear();
            foreach (int lc in lineColorCodes) usedColorCodes.Add(lc);
            foreach (var bx in emittedBoxes) usedColorCodes.Add(bx.ColorCode);
            foreach (var f in emittedFaces) usedColorCodes.Add(f.ColorCode);

            var updatedBounds = BBox.Empty;
            foreach (var bx in emittedBoxes)
            {
                updatedBounds.Expand(bx.Min); updatedBounds.Expand(bx.Max);
            }
            foreach (var f in emittedFaces)
            {
                updatedBounds.Expand(f.P1); updatedBounds.Expand(f.P2); updatedBounds.Expand(f.P3);
                if (f.IsQuad) updatedBounds.Expand(f.P4);
            }
            if (updatedBounds.IsValid)
                bounds = updatedBounds;
        }

        // Assemble clean TDCAD elements & source
        var allElements = new List<TdcadElement>();
        var sb = new StringBuilder();
        sb.AppendLine($"# Imported from LDraw: {Path.GetFileName(fullModelPath)}");
        string hollowTag = options.HollowInterior ? $" | HollowInterior={options.HollowInterior}" : string.Empty;
        sb.AppendLine($"# Scale: {options.LduToMeters.ToString("0.#####", CultureInfo.InvariantCulture)} m/LDU | StripStuds={options.StripLegoStuds} | WeldInternalFaces={options.WeldInternalFaces}{hollowTag}");
        if (missingParts.Count > 0)
            sb.AppendLine($"# Missing LDraw parts ({missingParts.Count}): {string.Join(", ", missingParts.OrderBy(x => x))}");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        // Materials
        var matEntries = usedColorCodes
            .Select(colorTable.Resolve)
            .GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(e => e.Name);

        foreach (var entry in matEntries)
        {
            var mat = colorTable.ToMaterialDef(entry, options.ModernizeSciFiMaterials);
            allElements.Add(mat);
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        }
        sb.AppendLine();

        // Layers (one per sub-model!)
        foreach (string layerName in submodelLayers.OrderBy(x => x))
        {
            var ld = new LayerDef { Name = layerName, Hidden = false, Cutaway = false, Alpha = 0.22f };
            allElements.Add(ld);
            sb.AppendLine(TdcadSerializer.SerializeElement(ld));
        }
        sb.AppendLine();

        // Emit external sub-model REF lines (when PreserveExternalSubmodelRefs is enabled)
        if (emittedRefs.Count > 0)
        {
            sb.AppendLine($"# --- Preserved External Sub-Model References ({emittedRefs.Count}) ---");
            foreach (var r in emittedRefs)
            {
                if (options.CenterModelOnOrigin && offset.LengthSquared > 1e-12)
                    r.Position += offset;
                allElements.Add(r);
                sb.AppendLine(TdcadSerializer.SerializeElement(r));
            }
            sb.AppendLine();
        }

        // Emit geometry grouped cleanly by sub-model layer
        var allLayersWithGeom = emittedBoxes.Select(b => b.Layer)
            .Concat(emittedFaces.Select(f => f.Layer))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x);

        foreach (string layerKey in allLayersWithGeom)
        {
            var layerBoxes = emittedBoxes.Where(b => b.Layer.Equals(layerKey, StringComparison.OrdinalIgnoreCase)).ToList();
            var layerFaces = emittedFaces.Where(f => f.Layer.Equals(layerKey, StringComparison.OrdinalIgnoreCase)).ToList();
            sb.AppendLine($"# --- Sub-model / Layer: {layerKey} ({layerBoxes.Count} joined blocks, {layerFaces.Count} detail faces) ---");
            if (options.PreserveSubmodelBlocks)
            {
                var smBegin = new SubmodelBegin { Name = layerKey };
                allElements.Add(smBegin);
                sb.AppendLine(TdcadSerializer.SerializeElement(smBegin));
            }

            foreach (var bx in layerBoxes)
            {
                string matName = colorTable.Resolve(bx.ColorCode).Name;
                var boxEl = new BoxElement
                {
                    Material = matName,
                    Layer = layerKey,
                    Position = (bx.Min + bx.Max) * 0.5,
                    Size = bx.Max - bx.Min
                };
                allElements.Add(boxEl);
                sb.AppendLine(TdcadSerializer.SerializeElement(boxEl));
            }

            foreach (var f in layerFaces)
            {
                string matName = colorTable.Resolve(f.ColorCode).Name;
                GeometryElement el = f.IsQuad
                    ? new QuadElement { Material = matName, Layer = layerKey, P1 = f.P1, P2 = f.P2, P3 = f.P3, P4 = f.P4 }
                    : new TriElement { Material = matName, Layer = layerKey, P1 = f.P1, P2 = f.P2, P3 = f.P3 };
                allElements.Add(el);
                sb.AppendLine(TdcadSerializer.SerializeElement(el));
            }

            if (options.PreserveSubmodelBlocks)
            {
                var smEnd = new SubmodelEnd();
                allElements.Add(smEnd);
                sb.AppendLine(TdcadSerializer.SerializeElement(smEnd));
                var refEl = new RefElement { Target = "#" + layerKey, Layer = layerKey, Position = Vec3.Zero, RotationDeg = Vec3.Zero };
                allElements.Add(refEl);
                sb.AppendLine(TdcadSerializer.SerializeElement(refEl));
            }
            sb.AppendLine();
        }

        foreach (var ln in emittedLines)
        {
            allElements.Add(ln);
            sb.AppendLine(TdcadSerializer.SerializeElement(ln));
        }

        var report = new LDrawConversionReport(
            SourceFile: fullModelPath,
            SourceSubmodels: submodelCount,
            SourcePartInstances: partInstances.Count,
            StudsStripped: studsStripped,
            RawFacesEmitted: rawFaceCount,
            InternalFacesWelded: weldedRemoved,
            FinalFaces: emittedFaces.Count + emittedBoxes.Count * 6,
            MissingParts: missingParts.OrderBy(x => x).ToList(),
            UsedLibraryFiles: usedLibFiles.OrderBy(x => x).ToList(),
            PartInstances: partInstances,
            BoundsMeters: bounds,
            HollowedFacesRemoved: hollowedRemoved);

        return (sb.ToString(), allElements, report);
    }

    /// <summary>
    /// Scriptable, repeatable batch converter for LDraw parts (`parts/`) and primitives (`p/`) into reusable `.tdcad` files!
    /// Pass `onlyFiles` (e.g. a model's dependency closure) for fast targeted conversion, or null to convert all matching files.
    /// </summary>
    public static LDrawLibraryBatchReport ConvertLibraryPartsAndPrimitives(
        string ldrawRootDir,
        string outputRootDir,
        LDrawImportOptions? baseOptions = null,
        string searchPattern = "*.dat",
        IEnumerable<string>? onlyFiles = null,
        int maxCount = int.MaxValue)
    {
        string libRoot = Path.GetFullPath(ldrawRootDir);
        string outRoot = Path.GetFullPath(outputRootDir);
        Directory.CreateDirectory(outRoot);

        var opts = baseOptions ?? new LDrawImportOptions
        {
            LDrawLibraryRoot = libRoot,
            LduToMeters = 0.01,
            StripLegoStuds = true,
            StripUndersideCavities = true,
            WeldInternalFaces = true,
            CenterModelOnOrigin = false,
            KeepLayerPerSubmodel = false,
            ModernizeSciFiMaterials = true
        };
        opts.LDrawLibraryRoot = libRoot;
        opts.CenterModelOnOrigin = false;
        opts.KeepLayerPerSubmodel = false;

        var targets = new List<(string SrcPath, bool IsPrimitive, string RelPath)>();
        if (onlyFiles is not null)
        {
            foreach (string f in onlyFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(f)) continue;
                string full = Path.GetFullPath(f);
                string rel = Path.GetRelativePath(libRoot, full);
                bool isPrim = rel.StartsWith("p" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                targets.Add((full, isPrim, rel));
            }
        }
        else
        {
            string pDir = Path.Combine(libRoot, "p");
            if (Directory.Exists(pDir))
            {
                foreach (string f in Directory.EnumerateFiles(pDir, searchPattern, SearchOption.TopDirectoryOnly))
                    targets.Add((f, true, Path.GetRelativePath(libRoot, f)));
            }
            string partsDir = Path.Combine(libRoot, "parts");
            if (Directory.Exists(partsDir))
            {
                foreach (string f in Directory.EnumerateFiles(partsDir, searchPattern, SearchOption.TopDirectoryOnly))
                    targets.Add((f, false, Path.GetRelativePath(libRoot, f)));
            }
        }

        int primCount = 0, partCount = 0, failed = 0;
        var errors = new List<string>();

        foreach (var (src, isPrim, rel) in targets.Take(maxCount))
        {
            try
            {
                string destPath = Path.ChangeExtension(Path.Combine(outRoot, rel), ".tdcad");
                string? destDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);

                var (tdcadSrc, _, _) = ConvertModelToTdcad(src, opts);
                File.WriteAllText(destPath, tdcadSrc, Encoding.UTF8);
                if (isPrim) primCount++;
                else partCount++;
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"{rel}: {ex.Message}");
            }
        }

        return new LDrawLibraryBatchReport(primCount, partCount, failed, errors, outRoot);
    }

    /// <summary>
    /// Converts every `.ldr` file in <paramref name="sourceDirectory"/> into a corresponding `.tdcad` file
    /// in <paramref name="outputDirectory"/>, preserving all `.ldr` sub-model references as modular
    /// `REF &lt;submodel&gt;.tdcad` elements rather than inlining them!
    /// Disables per-file origin recentering so every sub-model keeps its exact LDraw local origin.
    /// </summary>
    public static LDrawDirectoryBatchReport ConvertModelDirectoryPreservingRefs(
        string sourceDirectory,
        string outputDirectory,
        LDrawImportOptions baseOptions)
    {
        string fullSrc = Path.GetFullPath(sourceDirectory);
        string fullOut = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(fullOut);

        var opts = new LDrawImportOptions
        {
            LDrawLibraryRoot = baseOptions.LDrawLibraryRoot,
            LduToMeters = baseOptions.LduToMeters,
            StripLegoStuds = baseOptions.StripLegoStuds,
            StripUndersideCavities = baseOptions.StripUndersideCavities,
            WeldInternalFaces = baseOptions.WeldInternalFaces,
            JoinAdjacentBlocks = baseOptions.JoinAdjacentBlocks,
            ModernizeSciFiMaterials = baseOptions.ModernizeSciFiMaterials,
            IncludeEdgeLines = baseOptions.IncludeEdgeLines,
            CenterModelOnOrigin = false, // Must preserve true local origins so parent REF transforms align exactly!
            KeepLayerPerSubmodel = baseOptions.KeepLayerPerSubmodel,
            PreserveSubmodelBlocks = false,
            PreserveExternalSubmodelRefs = true,
            HollowInterior = baseOptions.HollowInterior,
            HollowResolution = baseOptions.HollowResolution,
            MaxRecursionDepth = baseOptions.MaxRecursionDepth
        };
        foreach (var kv in baseOptions.PartSubstitutions) opts.PartSubstitutions[kv.Key] = kv.Value;
        foreach (var ip in baseOptions.InlineParts) opts.InlineParts.Add(ip);
        foreach (var ex in baseOptions.ExcludedSubmodels) opts.ExcludedSubmodels.Add(ex);
        foreach (var ex in baseOptions.ExcludedParts) opts.ExcludedParts.Add(ex);

        var ldrFiles = Directory.EnumerateFiles(fullSrc, "*.*", SearchOption.TopDirectoryOnly)
            .Where(f => (f.EndsWith(".ldr", StringComparison.OrdinalIgnoreCase) ||
                         f.EndsWith(".dat", StringComparison.OrdinalIgnoreCase)) &&
                        !opts.InlineParts.Contains(Path.GetFileName(f)))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var outFiles = new List<string>();
        var errors = new List<string>();
        int totalRefs = 0;

        foreach (string ldrPath in ldrFiles)
        {
            try
            {
                var (tdcadSrc, elements, _) = ConvertModelToTdcad(ldrPath, opts);
                string outFile = Path.Combine(fullOut, Path.ChangeExtension(Path.GetFileName(ldrPath), ".tdcad"));
                File.WriteAllText(outFile, tdcadSrc, Encoding.UTF8);
                outFiles.Add(outFile);
                totalRefs += elements.OfType<RefElement>().Count();
            }
            catch (Exception ex)
            {
                errors.Add($"{Path.GetFileName(ldrPath)}: {ex.Message}");
            }
        }

        return new LDrawDirectoryBatchReport(outFiles.Count, totalRefs, errors.Count, outFiles, errors);
    }

    /// <summary>
    /// Converts an LDraw 3x4 sub-model placement matrix into exact TDCAD `REF` TRS parameters
    /// (`POS`, `ROT pitch yaw roll`, `SCALE`) using the exact axis-change conjugation `C * R_ldu * C`
    /// where `C = diag(1, -1, -1)` (180° X rotation mapping LDraw Y-down/-Z-bow to TDCAD Y-up/+Z-bow).
    /// </summary>
    internal static void DecomposeLDrawSubmodelToTdcad(
        LDrawMatrix3x4 m,
        double scale,
        out Vec3 pos,
        out Vec3 rotDeg,
        out Vec3 scaleVec)
    {
        pos = new Vec3(
            CleanZero(m.Tx * scale),
            CleanZero(-m.Ty * scale),
            CleanZero(-m.Tz * scale));

        // Conjugate 3x3: R_tdcad = C * R_ldu * C
        Vec3 c0 = new( m.A, -m.D, -m.G);
        Vec3 c1 = new(-m.B,  m.E,  m.H);
        Vec3 c2 = new(-m.C,  m.F,  m.I);

        double sx = c0.Length;
        double sy = c1.Length;
        double sz = c2.Length;
        if (sx < 1e-8) sx = 1.0;
        if (sy < 1e-8) sy = 1.0;
        if (sz < 1e-8) sz = 1.0;

        Vec3 q0 = c0 / sx;
        Vec3 q1 = c1 / sy;
        Vec3 q2 = c2 / sz;

        // Handle reflections cleanly via negative X scale so Q is a proper right-handed rotation (det = +1)
        double det = Vec3.Dot(q0, Vec3.Cross(q1, q2));
        if (det < 0.0)
        {
            sx = -sx;
            q0 = -q0;
        }

        // Decompose Q = Rz(rz) * Ry(ry) * Rx(rx) matching Mat4.FromEulerDeg(rx, ry, rz)
        double sinY = System.Math.Clamp(-q0.Z, -1.0, 1.0);
        double ry = System.Math.Asin(sinY);
        double cosY = System.Math.Cos(ry);
        double rx, rz;
        if (System.Math.Abs(cosY) > 1e-6)
        {
            rx = System.Math.Atan2(q1.Z, q2.Z);
            rz = System.Math.Atan2(q0.Y, q0.X);
        }
        else
        {
            rz = 0.0;
            rx = System.Math.Atan2(-q2.Y, q1.Y);
        }

        const double radToDeg = 180.0 / System.Math.PI;
        rotDeg = new Vec3(CleanZero(rx * radToDeg), CleanZero(ry * radToDeg), CleanZero(rz * radToDeg));
        scaleVec = new Vec3(CleanOne(sx), CleanOne(sy), CleanOne(sz));
    }

    private static double CleanZero(double v) => System.Math.Abs(v) < 1e-4 ? 0.0 : v;
    private static double CleanOne(double v) => System.Math.Abs(v - 1.0) < 1e-4 ? 1.0 : (System.Math.Abs(v + 1.0) < 1e-4 ? -1.0 : v);

    private sealed record EmittedFace(int ColorCode, string Layer, bool IsQuad, Vec3 P1, Vec3 P2, Vec3 P3, Vec3 P4);
    private sealed record JoinedBox(int ColorCode, string Layer, Vec3 Min, Vec3 Max);

    private static bool IsAxisAlignedRotation(LDrawMatrix3x4 m)
    {
        static bool IsZeroOrOne(double v) => System.Math.Abs(v) < 1e-4 || System.Math.Abs(System.Math.Abs(v) - 1.0) < 1e-4;
        return IsZeroOrOne(m.A) && IsZeroOrOne(m.B) && IsZeroOrOne(m.C) &&
               IsZeroOrOne(m.D) && IsZeroOrOne(m.E) && IsZeroOrOne(m.F) &&
               IsZeroOrOne(m.G) && IsZeroOrOne(m.H) && IsZeroOrOne(m.I);
    }

    /// <summary>
    /// Iteratively fuses adjacent same-material, same-layer axis-aligned BOX blocks sharing an identical face
    /// along X, Z, or Y into seamless solid hull slabs!
    /// </summary>
    private static List<JoinedBox> MergeAdjacentBoxes(List<JoinedBox> input)
    {
        const double eps = 0.015;
        var list = new List<JoinedBox>(input);
        bool changed = true;
        int pass = 0;

        static bool Eq(double a, double b) => System.Math.Abs(a - b) <= eps;

        while (changed && pass++ < 16)
        {
            changed = false;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                for (int j = i + 1; j < list.Count; j++)
                {
                    var b = list[j];
                    if (a.ColorCode != b.ColorCode || !a.Layer.Equals(b.Layer, StringComparison.OrdinalIgnoreCase))
                        continue;

                    JoinedBox? merged = null;
                    // Touching along X with identical Y & Z spans
                    if (Eq(a.Min.Y, b.Min.Y) && Eq(a.Max.Y, b.Max.Y) && Eq(a.Min.Z, b.Min.Z) && Eq(a.Max.Z, b.Max.Z) &&
                        (Eq(a.Max.X, b.Min.X) || Eq(b.Max.X, a.Min.X)))
                    {
                        merged = a with { Min = new Vec3(System.Math.Min(a.Min.X, b.Min.X), a.Min.Y, a.Min.Z), Max = new Vec3(System.Math.Max(a.Max.X, b.Max.X), a.Max.Y, a.Max.Z) };
                    }
                    // Touching along Z with identical X & Y spans
                    else if (Eq(a.Min.X, b.Min.X) && Eq(a.Max.X, b.Max.X) && Eq(a.Min.Y, b.Min.Y) && Eq(a.Max.Y, b.Max.Y) &&
                             (Eq(a.Max.Z, b.Min.Z) || Eq(b.Max.Z, a.Min.Z)))
                    {
                        merged = a with { Min = new Vec3(a.Min.X, a.Min.Y, System.Math.Min(a.Min.Z, b.Min.Z)), Max = new Vec3(a.Max.X, a.Max.Y, System.Math.Max(a.Max.Z, b.Max.Z)) };
                    }
                    // Touching along Y with identical X & Z spans
                    else if (Eq(a.Min.X, b.Min.X) && Eq(a.Max.X, b.Max.X) && Eq(a.Min.Z, b.Min.Z) && Eq(a.Max.Z, b.Max.Z) &&
                             (Eq(a.Max.Y, b.Min.Y) || Eq(b.Max.Y, a.Min.Y)))
                    {
                        merged = a with { Min = new Vec3(a.Min.X, System.Math.Min(a.Min.Y, b.Min.Y), a.Min.Z), Max = new Vec3(a.Max.X, System.Math.Max(a.Max.Y, b.Max.Y), a.Max.Z) };
                    }

                    if (merged is not null)
                    {
                        list[i] = merged;
                        list.RemoveAt(j);
                        a = merged;
                        changed = true;
                        j--;
                    }
                }
            }
        }
        return list;
    }

    /// <summary>
    /// Detects identical opposing faces where two adjacent LEGO bricks touch face-to-face and strips BOTH
    /// hidden internal faces so stacked bricks fuse into clean, hollow-free solid volumes!
    /// </summary>
    private static (List<EmittedFace> Kept, int Removed) CullTouchingInternalFaces(List<EmittedFace> faces)
    {
        var buckets = new Dictionary<string, List<int>>(faces.Count);
        for (int i = 0; i < faces.Count; i++)
        {
            string key = BuildCanonicalFaceKey(faces[i]);
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<int>(2);
                buckets[key] = list;
            }
            list.Add(i);
        }

        var dead = new bool[faces.Count];
        int removed = 0;

        foreach (var list in buckets.Values)
        {
            if (list.Count < 2) continue;
            // Pair up opposing faces (dot(nA, nB) < -0.95) and cancel both!
            for (int a = 0; a < list.Count; a++)
            {
                int ia = list[a];
                if (dead[ia]) continue;
                Vec3 nA = ComputeFaceNormal(faces[ia]);
                for (int b = a + 1; b < list.Count; b++)
                {
                    int ib = list[b];
                    if (dead[ib]) continue;
                    Vec3 nB = ComputeFaceNormal(faces[ib]);
                    if (Vec3.Dot(nA, nB) < -0.92)
                    {
                        dead[ia] = true;
                        dead[ib] = true;
                        removed += 2;
                        break;
                    }
                }
            }
        }

        var kept = new List<EmittedFace>(faces.Count - removed);
        for (int i = 0; i < faces.Count; i++)
            if (!dead[i]) kept.Add(faces[i]);

        return (kept, removed);
    }

    private static string BuildCanonicalFaceKey(EmittedFace f)
    {
        static string Q(Vec3 v) =>
            $"{(long)System.Math.Round(v.X * 1000.0)},{(long)System.Math.Round(v.Y * 1000.0)},{(long)System.Math.Round(v.Z * 1000.0)}";

        string[] pts = f.IsQuad
            ? [Q(f.P1), Q(f.P2), Q(f.P3), Q(f.P4)]
            : [Q(f.P1), Q(f.P2), Q(f.P3)];
        Array.Sort(pts, StringComparer.Ordinal);
        return string.Join('|', pts);
    }

    private static Vec3 ComputeFaceNormal(EmittedFace f) =>
        Vec3.Cross(f.P2 - f.P1, f.P3 - f.P1).Normalized();

    // Standard LDraw transparent color codes (excludes them from depth occlusion when LDConfig.ldr is absent)
    private static readonly HashSet<int> StandardTransparentLDrawColors =
    [
        33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47,
        52, 54, 57, 231, 234, 284, 285, 293, 294, 295, 297
    ];

    private readonly struct HollowTri(
        float x0, float y0, float z0,
        float x1, float y1, float z1,
        float x2, float y2, float z2,
        int ownerIndex,
        bool isOpaqueOccluder)
    {
        public readonly float X0 = x0, Y0 = y0, Z0 = z0;
        public readonly float X1 = x1, Y1 = y1, Z1 = z1;
        public readonly float X2 = x2, Y2 = y2, Z2 = z2;
        public readonly int OwnerIndex = ownerIndex;
        public readonly bool IsOpaqueOccluder = isOpaqueOccluder;
    }

    private sealed class HollowThreadScratch(int res, int ownerCount)
    {
        public readonly float[] ZBuffer = new float[res * res];
        public readonly byte[] Visible = new byte[ownerCount];
    }

    /// <summary>
    /// Hollows out completely occluded interior faces and boxes by rasterizing two-sided opaque
    /// depth buffers from 66 uniformly distributed exterior orthographic directions and retaining
    /// any face or box visible from at least one direction.
    /// </summary>
    private static (List<EmittedFace> KeptFaces, List<JoinedBox> KeptBoxes, int Removed) HollowInteriorGeometry(
        List<EmittedFace> faces,
        List<JoinedBox> boxes,
        BBox bounds,
        LDrawColorTable colorTable,
        int resolution)
    {
        int faceCount = faces.Count;
        int ownerCount = faceCount + boxes.Count;
        if (ownerCount == 0)
            return (faces, boxes, 0);

        bool IsOpaqueOccluder(int colorCode) =>
            !StandardTransparentLDrawColors.Contains(colorCode) &&
            colorTable.Resolve(colorCode).Alpha >= 0.95f;

        var triList = new List<HollowTri>(faceCount * 2 + boxes.Count * 12);

        static void AddTri(List<HollowTri> list, Vec3 a, Vec3 b, Vec3 c, int owner, bool occluder) =>
            list.Add(new HollowTri(
                (float)a.X, (float)a.Y, (float)a.Z,
                (float)b.X, (float)b.Y, (float)b.Z,
                (float)c.X, (float)c.Y, (float)c.Z,
                owner, occluder));

        for (int i = 0; i < faceCount; i++)
        {
            var f = faces[i];
            bool occ = IsOpaqueOccluder(f.ColorCode);
            AddTri(triList, f.P1, f.P2, f.P3, i, occ);
            if (f.IsQuad)
                AddTri(triList, f.P1, f.P3, f.P4, i, occ);
        }

        for (int b = 0; b < boxes.Count; b++)
        {
            var bx = boxes[b];
            bool occ = IsOpaqueOccluder(bx.ColorCode);
            int owner = faceCount + b;
            Vec3 min = bx.Min, max = bx.Max;
            Vec3 v000 = new(min.X, min.Y, min.Z);
            Vec3 v100 = new(max.X, min.Y, min.Z);
            Vec3 v110 = new(max.X, max.Y, min.Z);
            Vec3 v010 = new(min.X, max.Y, min.Z);
            Vec3 v001 = new(min.X, min.Y, max.Z);
            Vec3 v101 = new(max.X, min.Y, max.Z);
            Vec3 v111 = new(max.X, max.Y, max.Z);
            Vec3 v011 = new(min.X, max.Y, max.Z);

            // -Z, +Z, -Y, +Y, -X, +X
            AddTri(triList, v000, v010, v110, owner, occ); AddTri(triList, v000, v110, v100, owner, occ);
            AddTri(triList, v001, v101, v111, owner, occ); AddTri(triList, v001, v111, v011, owner, occ);
            AddTri(triList, v000, v100, v101, owner, occ); AddTri(triList, v000, v101, v001, owner, occ);
            AddTri(triList, v010, v011, v111, owner, occ); AddTri(triList, v010, v111, v110, owner, occ);
            AddTri(triList, v000, v001, v011, owner, occ); AddTri(triList, v000, v011, v010, owner, occ);
            AddTri(triList, v100, v110, v111, owner, occ); AddTri(triList, v100, v111, v101, owner, occ);
        }

        var tris = triList.ToArray();
        var viewDirs = BuildHollowViewDirections();
        int res = System.Math.Clamp(resolution, 256, 2048);
        float depthBias = (float)System.Math.Clamp(bounds.Size.Length * 0.0005, 0.005, 0.04);

        // Precompute the 8 bounding-box corners as floats
        Vec3 bMin = bounds.Min, bMax = bounds.Max;
        var corners = new (float X, float Y, float Z)[8];
        for (int c = 0; c < 8; c++)
        {
            corners[c] = (
                (float)((c & 1) == 0 ? bMin.X : bMax.X),
                (float)((c & 2) == 0 ? bMin.Y : bMax.Y),
                (float)((c & 4) == 0 ? bMin.Z : bMax.Z));
        }

        var globalVisible = new byte[ownerCount];
        object mergeLock = new();

        Parallel.For(
            0,
            viewDirs.Count,
            () => new HollowThreadScratch(res, ownerCount),
            (vIdx, _, scratch) =>
            {
                Vec3 dir = viewDirs[vIdx];
                Vec3 refUp = System.Math.Abs(dir.Y) < 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
                Vec3 right = Vec3.Cross(refUp, dir).Normalized();
                Vec3 up = Vec3.Cross(dir, right).Normalized();

                float rx = (float)right.X, ry = (float)right.Y, rz = (float)right.Z;
                float ux = (float)up.X, uy = (float)up.Y, uz = (float)up.Z;
                float dx = (float)dir.X, dy = (float)dir.Y, dz = (float)dir.Z;

                float minU = float.PositiveInfinity, maxU = float.NegativeInfinity;
                float minV = float.PositiveInfinity, maxV = float.NegativeInfinity;
                for (int c = 0; c < 8; c++)
                {
                    var (cx, cy, cz) = corners[c];
                    float cu = cx * rx + cy * ry + cz * rz;
                    float cv = cx * ux + cy * uy + cz * uz;
                    if (cu < minU) minU = cu;
                    if (cu > maxU) maxU = cu;
                    if (cv < minV) minV = cv;
                    if (cv > maxV) maxV = cv;
                }

                float scaleU = (res - 5f) / MathF.Max(maxU - minU, 1e-5f);
                float scaleV = (res - 5f) / MathF.Max(maxV - minV, 1e-5f);

                float[] zBuf = scratch.ZBuffer;
                byte[] vis = scratch.Visible;
                Array.Fill(zBuf, float.PositiveInfinity);

                // Pass A: Two-sided opaque depth pre-pass
                for (int t = 0; t < tris.Length; t++)
                {
                    ref readonly var tri = ref tris[t];
                    if (!tri.IsOpaqueOccluder) continue;

                    float x0 = 2f + ((tri.X0 * rx + tri.Y0 * ry + tri.Z0 * rz) - minU) * scaleU;
                    float y0 = 2f + ((tri.X0 * ux + tri.Y0 * uy + tri.Z0 * uz) - minV) * scaleV;
                    float z0 = -(tri.X0 * dx + tri.Y0 * dy + tri.Z0 * dz);

                    float x1 = 2f + ((tri.X1 * rx + tri.Y1 * ry + tri.Z1 * rz) - minU) * scaleU;
                    float y1 = 2f + ((tri.X1 * ux + tri.Y1 * uy + tri.Z1 * uz) - minV) * scaleV;
                    float z1 = -(tri.X1 * dx + tri.Y1 * dy + tri.Z1 * dz);

                    float x2 = 2f + ((tri.X2 * rx + tri.Y2 * ry + tri.Z2 * rz) - minU) * scaleU;
                    float y2 = 2f + ((tri.X2 * ux + tri.Y2 * uy + tri.Z2 * uz) - minV) * scaleV;
                    float z2 = -(tri.X2 * dx + tri.Y2 * dy + tri.Z2 * dz);

                    float area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
                    if (MathF.Abs(area) < 1e-5f) continue;
                    float invArea = 1f / area;

                    float tMinX = MathF.Min(x0, MathF.Min(x1, x2));
                    float tMaxX = MathF.Max(x0, MathF.Max(x1, x2));
                    float tMinY = MathF.Min(y0, MathF.Min(y1, y2));
                    float tMaxY = MathF.Max(y0, MathF.Max(y1, y2));

                    int ix0 = System.Math.Clamp((int)MathF.Ceiling(tMinX - 0.5f), 0, res - 1);
                    int ix1 = System.Math.Clamp((int)MathF.Floor(tMaxX - 0.5f), 0, res - 1);
                    int iy0 = System.Math.Clamp((int)MathF.Ceiling(tMinY - 0.5f), 0, res - 1);
                    int iy1 = System.Math.Clamp((int)MathF.Floor(tMaxY - 0.5f), 0, res - 1);

                    for (int py = iy0; py <= iy1; py++)
                    {
                        float sy = py + 0.5f;
                        int rowOffset = py * res;
                        for (int px = ix0; px <= ix1; px++)
                        {
                            float sx = px + 0.5f;
                            float w0 = ((x1 - sx) * (y2 - sy) - (y1 - sy) * (x2 - sx)) * invArea;
                            if (w0 < -1e-4f) continue;
                            float w1 = ((x2 - sx) * (y0 - sy) - (y2 - sy) * (x0 - sx)) * invArea;
                            if (w1 < -1e-4f) continue;
                            float w2 = 1f - w0 - w1;
                            if (w2 < -1e-4f) continue;

                            float z = w0 * z0 + w1 * z1 + w2 * z2;
                            int idx = rowOffset + px;
                            if (z < zBuf[idx]) zBuf[idx] = z;
                        }
                    }
                }

                // Pass B: Conservative visibility test against opaque z-buffer
                for (int t = 0; t < tris.Length; t++)
                {
                    ref readonly var tri = ref tris[t];
                    if (vis[tri.OwnerIndex] != 0) continue;

                    float x0 = 2f + ((tri.X0 * rx + tri.Y0 * ry + tri.Z0 * rz) - minU) * scaleU;
                    float y0 = 2f + ((tri.X0 * ux + tri.Y0 * uy + tri.Z0 * uz) - minV) * scaleV;
                    float z0 = -(tri.X0 * dx + tri.Y0 * dy + tri.Z0 * dz);

                    float x1 = 2f + ((tri.X1 * rx + tri.Y1 * ry + tri.Z1 * rz) - minU) * scaleU;
                    float y1 = 2f + ((tri.X1 * ux + tri.Y1 * uy + tri.Z1 * uz) - minV) * scaleV;
                    float z1 = -(tri.X1 * dx + tri.Y1 * dy + tri.Z1 * dz);

                    float x2 = 2f + ((tri.X2 * rx + tri.Y2 * ry + tri.Z2 * rz) - minU) * scaleU;
                    float y2 = 2f + ((tri.X2 * ux + tri.Y2 * uy + tri.Z2 * uz) - minV) * scaleV;
                    float z2 = -(tri.X2 * dx + tri.Y2 * dy + tri.Z2 * dz);

                    float area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
                    if (MathF.Abs(area) < 1e-5f) continue;
                    float invArea = 1f / area;

                    float tMinX = MathF.Min(x0, MathF.Min(x1, x2));
                    float tMaxX = MathF.Max(x0, MathF.Max(x1, x2));
                    float tMinY = MathF.Min(y0, MathF.Min(y1, y2));
                    float tMaxY = MathF.Max(y0, MathF.Max(y1, y2));

                    int ix0 = System.Math.Clamp((int)MathF.Ceiling(tMinX - 0.5f), 0, res - 1);
                    int ix1 = System.Math.Clamp((int)MathF.Floor(tMaxX - 0.5f), 0, res - 1);
                    int iy0 = System.Math.Clamp((int)MathF.Ceiling(tMinY - 0.5f), 0, res - 1);
                    int iy1 = System.Math.Clamp((int)MathF.Floor(tMaxY - 0.5f), 0, res - 1);

                    bool testedAnyPixel = false;
                    bool isVis = false;

                    for (int py = iy0; py <= iy1 && !isVis; py++)
                    {
                        float sy = py + 0.5f;
                        int rowOffset = py * res;
                        for (int px = ix0; px <= ix1; px++)
                        {
                            float sx = px + 0.5f;
                            float w0 = ((x1 - sx) * (y2 - sy) - (y1 - sy) * (x2 - sx)) * invArea;
                            if (w0 < -1e-4f) continue;
                            float w1 = ((x2 - sx) * (y0 - sy) - (y2 - sy) * (x0 - sx)) * invArea;
                            if (w1 < -1e-4f) continue;
                            float w2 = 1f - w0 - w1;
                            if (w2 < -1e-4f) continue;

                            testedAnyPixel = true;
                            float z = w0 * z0 + w1 * z1 + w2 * z2;
                            if (z <= zBuf[rowOffset + px] + depthBias)
                            {
                                isVis = true;
                                break;
                            }
                        }
                    }

                    // Sub-pixel triangles that fall between pixel centers: check centroid once
                    if (!isVis && !testedAnyPixel)
                    {
                        float cx = (x0 + x1 + x2) / 3f;
                        float cy = (y0 + y1 + y2) / 3f;
                        float cz = (z0 + z1 + z2) / 3f;
                        int cpx = System.Math.Clamp((int)cx, 0, res - 1);
                        int cpy = System.Math.Clamp((int)cy, 0, res - 1);
                        if (cz <= zBuf[cpy * res + cpx] + depthBias)
                            isVis = true;
                    }

                    if (isVis)
                        vis[tri.OwnerIndex] = 1;
                }

                return scratch;
            },
            scratch =>
            {
                lock (mergeLock)
                {
                    for (int i = 0; i < ownerCount; i++)
                    {
                        if (scratch.Visible[i] != 0)
                            globalVisible[i] = 1;
                    }
                }
            });

        var keptFaces = new List<EmittedFace>();
        for (int i = 0; i < faceCount; i++)
        {
            if (globalVisible[i] != 0)
                keptFaces.Add(faces[i]);
        }

        var keptBoxes = new List<JoinedBox>();
        for (int b = 0; b < boxes.Count; b++)
        {
            if (globalVisible[faceCount + b] != 0)
                keptBoxes.Add(boxes[b]);
        }

        int removed = (faceCount - keptFaces.Count) + (boxes.Count - keptBoxes.Count) * 6;
        return (keptFaces, keptBoxes, removed);
    }

    private static List<Vec3> BuildHollowViewDirections()
    {
        var dirs = new List<Vec3>(66);

        void TryAdd(Vec3 v)
        {
            Vec3 n = v.Normalized();
            foreach (var existing in dirs)
            {
                if (Vec3.Dot(existing, n) > 0.999)
                    return;
            }
            dirs.Add(n);
        }

        // 6 cardinal axes
        TryAdd(new Vec3(1, 0, 0)); TryAdd(new Vec3(-1, 0, 0));
        TryAdd(new Vec3(0, 1, 0)); TryAdd(new Vec3(0, -1, 0));
        TryAdd(new Vec3(0, 0, 1)); TryAdd(new Vec3(0, 0, -1));

        // 12 edge diagonals
        for (int s1 = -1; s1 <= 1; s1 += 2)
        for (int s2 = -1; s2 <= 1; s2 += 2)
        {
            TryAdd(new Vec3(s1, s2, 0));
            TryAdd(new Vec3(s1, 0, s2));
            TryAdd(new Vec3(0, s1, s2));
        }

        // 8 cube corners
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sy = -1; sy <= 1; sy += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            TryAdd(new Vec3(sx, sy, sz));

        // 40 Fibonacci sphere samples
        const int fibCount = 40;
        double goldenAngle = System.Math.PI * (3.0 - System.Math.Sqrt(5.0));
        for (int k = 0; k < fibCount; k++)
        {
            double y = 1.0 - (2.0 * (k + 0.5) / fibCount);
            double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - y * y));
            double theta = goldenAngle * k;
            TryAdd(new Vec3(System.Math.Cos(theta) * r, y, System.Math.Sin(theta) * r));
        }

        return dirs;
    }

    private static Dictionary<string, string[]> ParseMpdEmbeddedFiles(string path, out string[] rootLines)
    {
        var allLines = File.ReadAllLines(path);
        var map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var current = new List<string>();
        string? currentName = null;
        string? firstFileName = null;

        foreach (string line in allLines)
        {
            string t = line.Trim();
            if (t.StartsWith("0 FILE ", StringComparison.OrdinalIgnoreCase))
            {
                if (currentName is not null)
                    map[currentName] = current.ToArray();
                current = new List<string>();
                currentName = t[7..].Trim();
                firstFileName ??= currentName;
            }
            else if (t.Equals("0 NOFILE", StringComparison.OrdinalIgnoreCase))
            {
                if (currentName is not null)
                {
                    map[currentName] = current.ToArray();
                    currentName = null;
                }
                current = new List<string>();
            }
            else
            {
                current.Add(line);
            }
        }

        if (currentName is not null)
            map[currentName] = current.ToArray();

        rootLines = firstFileName is not null && map.TryGetValue(firstFileName, out var first)
            ? first
            : allLines;
        return map;
    }

    // Proper 180° X rotation: LDraw Y-down (-Z bow) -> TDCAD Y-up (+Z bow), det = +1!
    private static Vec3 ToTdcad(Vec3 ldu, double scale) =>
        new(ldu.X * scale, -ldu.Y * scale, -ldu.Z * scale);

    private static int ParseColorCode(string token, int inherited)
    {
        if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (uint.TryParse(token[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex))
                return unchecked((int)hex);
        }
        if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c))
            return (c == 16 || c == 24) ? inherited : c;
        return inherited;
    }

    private static double ParseD(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;

    private static string SanitizeLayerName(string raw)
    {
        var chars = raw.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        string s = new string(chars).Trim('_');
        while (s.Contains("__")) s = s.Replace("__", "_");
        return string.IsNullOrWhiteSpace(s) ? "ldraw_model" : s;
    }
}

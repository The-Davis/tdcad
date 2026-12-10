using Tdcad.Core.Math;

namespace Tdcad.Core.Document;

public enum DiagnosticSeverity
{
    Warning,
    Error
}

public sealed record ParseDiagnostic(int LineNumber, DiagnosticSeverity Severity, string Message);

public sealed class DocumentLine
{
    public int LineNumber { get; set; }
    public string RawText { get; set; } = "";
    public string? TrailingComment { get; set; }
    public TdcadElement? Element { get; set; }
    public string? SubmodelScope { get; set; }
}

public abstract class TdcadElement
{
    public int LineNumber { get; set; }
    public string Layer { get; set; } = "default";
    public abstract TdcadElement Clone();
}

public sealed class UnitDirective : TdcadElement
{
    public string Unit { get; set; } = "meters";
    public override TdcadElement Clone() => new UnitDirective { LineNumber = LineNumber, Unit = Unit };
}

public sealed class MaterialDef : TdcadElement
{
    public string Name { get; set; } = "default";
    public Color4 Color { get; set; } = new(0.68f, 0.72f, 0.76f, 1f);
    public float Alpha { get; set; } = 1f;
    public float Roughness { get; set; } = 0.45f;
    public float Metallic { get; set; } = 0.35f;
    public float Emissive { get; set; } = 0f;
    public string? TexturePath { get; set; }
    public Vec2 Tile { get; set; } = Vec2.One;
    public bool IsCutaway { get; set; }

    public override TdcadElement Clone() => new MaterialDef
    {
        LineNumber = LineNumber,
        Name = Name,
        Color = Color,
        Alpha = Alpha,
        Roughness = Roughness,
        Metallic = Metallic,
        Emissive = Emissive,
        TexturePath = TexturePath,
        Tile = Tile,
        IsCutaway = IsCutaway
    };
}

public sealed class LayerDef : TdcadElement
{
    public string Name { get; set; } = "default";
    public bool Hidden { get; set; }
    public bool Cutaway { get; set; }
    public float Alpha { get; set; } = 0.22f;

    public override TdcadElement Clone() => new LayerDef
    {
        LineNumber = LineNumber,
        Name = Name,
        Hidden = Hidden,
        Cutaway = Cutaway,
        Alpha = Alpha
    };
}

public sealed class SubmodelBegin : TdcadElement
{
    public string Name { get; set; } = "";
    public override TdcadElement Clone() => new SubmodelBegin { LineNumber = LineNumber, Name = Name };
}

public sealed class SubmodelEnd : TdcadElement
{
    public override TdcadElement Clone() => new SubmodelEnd { LineNumber = LineNumber };
}

public abstract class GeometryElement : TdcadElement
{
    public string Material { get; set; } = "default";
}

public sealed class PtElement : GeometryElement
{
    public string Name { get; set; } = "pt";
    public Vec3 Position { get; set; }

    public override TdcadElement Clone() => new PtElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Name = Name,
        Position = Position
    };
}

public sealed class LineElement : GeometryElement
{
    public Vec3 P1 { get; set; }
    public Vec3 P2 { get; set; }

    public override TdcadElement Clone() => new LineElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        P1 = P1,
        P2 = P2
    };
}

public sealed class TriElement : GeometryElement
{
    public Vec3 P1 { get; set; }
    public Vec3 P2 { get; set; }
    public Vec3 P3 { get; set; }
    public bool HasExplicitUv { get; set; }
    public Vec2 Uv1 { get; set; }
    public Vec2 Uv2 { get; set; }
    public Vec2 Uv3 { get; set; }

    public override TdcadElement Clone() => new TriElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        P1 = P1,
        P2 = P2,
        P3 = P3,
        HasExplicitUv = HasExplicitUv,
        Uv1 = Uv1,
        Uv2 = Uv2,
        Uv3 = Uv3
    };
}

public sealed class QuadElement : GeometryElement
{
    public Vec3 P1 { get; set; }
    public Vec3 P2 { get; set; }
    public Vec3 P3 { get; set; }
    public Vec3 P4 { get; set; }
    public bool HasExplicitUv { get; set; }
    public Vec2 Uv1 { get; set; }
    public Vec2 Uv2 { get; set; }
    public Vec2 Uv3 { get; set; }
    public Vec2 Uv4 { get; set; }

    public override TdcadElement Clone() => new QuadElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        P1 = P1,
        P2 = P2,
        P3 = P3,
        P4 = P4,
        HasExplicitUv = HasExplicitUv,
        Uv1 = Uv1,
        Uv2 = Uv2,
        Uv3 = Uv3,
        Uv4 = Uv4
    };
}

public sealed class BoxElement : GeometryElement
{
    public Vec3 Position { get; set; }
    public Vec3 Size { get; set; } = Vec3.One;
    public Vec3 RotationDeg { get; set; }

    public override TdcadElement Clone() => new BoxElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Position = Position,
        Size = Size,
        RotationDeg = RotationDeg
    };
}

public sealed class WedgeElement : GeometryElement
{
    public Vec3 Position { get; set; }
    public Vec3 Size { get; set; } = Vec3.One;
    public Vec3 RotationDeg { get; set; }

    public override TdcadElement Clone() => new WedgeElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Position = Position,
        Size = Size,
        RotationDeg = RotationDeg
    };
}

public sealed class CylElement : GeometryElement
{
    public Vec3 Position { get; set; }
    public double Radius { get; set; } = 0.5;
    public double Length { get; set; } = 1.0;
    public int Segments { get; set; } = 20;
    public Vec3 RotationDeg { get; set; }

    public override TdcadElement Clone() => new CylElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Position = Position,
        Radius = Radius,
        Length = Length,
        Segments = Segments,
        RotationDeg = RotationDeg
    };
}

public sealed class RefElement : GeometryElement
{
    /// <summary>
    /// Either "#submodel_name" for an inline submodel or a relative/absolute file path like "parts/thruster.tdcad".
    /// </summary>
    public string Target { get; set; } = "";
    public Vec3 Position { get; set; }
    public Vec3 RotationDeg { get; set; }
    public Vec3 Scale { get; set; } = Vec3.One;
    public string? MaterialOverride { get; set; }

    public bool IsInlineSubmodel => Target.StartsWith('#');
    public string InlineSubmodelName => IsInlineSubmodel ? Target[1..] : Target;

    public override TdcadElement Clone() => new RefElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Target = Target,
        Position = Position,
        RotationDeg = RotationDeg,
        Scale = Scale,
        MaterialOverride = MaterialOverride
    };
}

public sealed class MeshElement : GeometryElement
{
    /// <summary>Relative or absolute path to an external Wavefront .obj mesh file.</summary>
    public string Target { get; set; } = "";
    public Vec3 Position { get; set; }
    public Vec3 RotationDeg { get; set; }
    public Vec3 Scale { get; set; } = Vec3.One;
    public string? MaterialOverride { get; set; }

    public override TdcadElement Clone() => new MeshElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Target = Target,
        Position = Position,
        RotationDeg = RotationDeg,
        Scale = Scale,
        MaterialOverride = MaterialOverride
    };
}

public enum GreebleStyle
{
    Panels,
    Ribs,
    Vents,
    Scatter
}

public sealed class GreebleElement : GeometryElement
{
    public Vec3 Position { get; set; }
    public Vec3 Size { get; set; } = new(4, 0.25, 4);
    public Vec3 RotationDeg { get; set; }
    public GreebleStyle Style { get; set; } = GreebleStyle.Panels;
    public int Density { get; set; } = 4;
    public double Height { get; set; } = 0.18;
    public int Seed { get; set; } = 42;
    public string? AccentMaterial { get; set; }

    public override TdcadElement Clone() => new GreebleElement
    {
        LineNumber = LineNumber,
        Layer = Layer,
        Material = Material,
        Position = Position,
        Size = Size,
        RotationDeg = RotationDeg,
        Style = Style,
        Density = Density,
        Height = Height,
        Seed = Seed,
        AccentMaterial = AccentMaterial
    };
}

public sealed class TdcadDocument
{
    public string? FilePath { get; set; }
    public string Unit { get; set; } = "meters";
    public List<DocumentLine> Lines { get; } = [];
    public List<ParseDiagnostic> Diagnostics { get; } = [];
    public Dictionary<string, MaterialDef> Materials { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, LayerDef> Layers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<DocumentLine>> Submodels { get; } = new(StringComparer.OrdinalIgnoreCase);

    public TdcadDocument()
    {
        EnsureDefaultMaterials();
        EnsureDefaultLayer();
    }

    public void EnsureDefaultMaterials()
    {
        void AddDefault(string name, string hex, float alpha = 1f, float rough = 0.45f, float metal = 0.4f, float emissive = 0f)
        {
            if (!Materials.ContainsKey(name))
            {
                Color4.TryParseHex(hex, out var c);
                Materials[name] = new MaterialDef
                {
                    Name = name,
                    Color = c,
                    Alpha = alpha,
                    Roughness = rough,
                    Metallic = metal,
                    Emissive = emissive
                };
            }
        }

        AddDefault("default", "#8A95A5", 1f, 0.45f, 0.45f);
        AddDefault("hull_gray", "#747F8D", 1f, 0.48f, 0.62f);
        AddDefault("hull_dark", "#3A424D", 1f, 0.55f, 0.70f);
        AddDefault("armor_white", "#D8DEE6", 1f, 0.38f, 0.25f);
        AddDefault("accent_orange", "#E87A24", 1f, 0.35f, 0.30f);
        AddDefault("glass_cyan", "#55CCFF", 0.28f, 0.08f, 0.10f);
        AddDefault("glow_cyan", "#38E0FF", 1f, 0.15f, 0.0f, 3.2f);
        AddDefault("glow_amber", "#FFB020", 1f, 0.15f, 0.0f, 2.8f);
    }

    public void EnsureDefaultLayer()
    {
        if (!Layers.ContainsKey("default"))
            Layers["default"] = new LayerDef { Name = "default" };
    }

    public MaterialDef ResolveMaterial(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            if (Materials.TryGetValue(name, out var m))
                return m;
            if (name.StartsWith('#') && Color4.TryParseHex(name, out var inlineColor))
            {
                return new MaterialDef
                {
                    Name = name,
                    Color = inlineColor,
                    Alpha = inlineColor.A,
                    Roughness = 0.45f,
                    Metallic = 0.35f
                };
            }
        }
        return Materials["default"];
    }

    public LayerDef ResolveLayer(string name)
    {
        if (!string.IsNullOrWhiteSpace(name) && Layers.TryGetValue(name, out var layer))
            return layer;
        return Layers["default"];
    }

    public DocumentLine? GetLine(int lineNumber)
    {
        int idx = lineNumber - 1;
        return idx >= 0 && idx < Lines.Count ? Lines[idx] : null;
    }

    public IEnumerable<DocumentLine> GetMainGeometryLines() =>
        Lines.Where(l => l.SubmodelScope is null && l.Element is GeometryElement);

    public string ToSourceText() =>
        string.Join(Environment.NewLine, Lines.Select(l => l.RawText));
}

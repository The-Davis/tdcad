using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum WingLayout
{
    Monoplane,
    XWingSFoils,
    StackedBiplane,
    GullWing
}

public enum AirfoilProfile
{
    WedgeFlat,
    DiamondSupersonic,
    NacaCambered
}

public enum WingArchetype
{
    XWingAttack,
    XWingCruise,
    StealthSwept,
    DeltaInterceptor,
    ForwardSwept,
    GullWingCranked
}

public sealed class WingSpec
{
    public string Name { get; set; } = "xwing_sfoils";
    public WingLayout Layout { get; set; } = WingLayout.XWingSFoils;
    public AirfoilProfile Airfoil { get; set; } = AirfoilProfile.DiamondSupersonic;

    public double HalfSpan { get; set; } = 5.6;
    public double RootChord { get; set; } = 2.6;
    public double TipChord { get; set; } = 1.4;
    public double SweepBack { get; set; } = 1.2;        // positive = sweeps aft; negative = forward-swept
    public double AngleDeg { get; set; } = 15.0;        // Dihedral / S-Foil attack spread / inner Gull angle
    public double RootThickness { get; set; } = 0.16;
    public double TipThickness { get; set; } = 0.08;
    public double RootVerticalGap { get; set; } = 0.20; // Gap between upper/lower wings at root (X-Foils or Biplane)

    // Multi-section crank (Root -> Mid-Crank -> Tip) for Gull-Wing & Cranked-Arrow layouts
    public bool UseMidCrank { get; set; } = false;
    public double CrankSpanRatio { get; set; } = 0.45;  // 0.2..0.8 along wing length
    public double CrankChordRatio { get; set; } = 0.68; // fraction of RootChord at crank
    public double CrankSweepRatio { get; set; } = 0.55; // fraction of total sweep reached at crank
    public double OuterAngleDeg { get; set; } = -6.0;   // outer section dihedral angle (e.g. negative for gull wing!)

    // Root hinge position (auto-populated from fuselage mount_wing_R when present!)
    public double RootX { get; set; } = 0.80;
    public double RootY { get; set; } = 1.55;
    public double RootLeadZ { get; set; } = -1.6;

    // Control surfaces & LERX
    public bool IncludeFlapsAilerons { get; set; } = false;
    public bool IncludeLeadingSlats { get; set; } = false;
    public bool IncludeLerx { get; set; } = false;
    public double ControlDeflectionDeg { get; set; } = 0.0; // -25..+35 deg flap/aileron deflection

    // Wing-mounted hardware
    public bool IncludeRootEngines { get; set; } = true;
    public double EngineRadius { get; set; } = 0.36;
    public double EngineLength { get; set; } = 2.6;
    public bool IncludeWingtipCannons { get; set; } = true;
    public double CannonLength { get; set; } = 2.4;
    public bool IncludeSquadronStripes { get; set; } = true;
    public bool IncludeBiplaneStruts { get; set; } = true;
    public bool PackageAsSubmodel { get; set; } = false;

    public string WingMaterial { get; set; } = "armor_white";
    public string EdgeMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string EngineGlowMaterial { get; set; } = "glow_amber";
    public string Layer { get; set; } = "wings";

    public static WingSpec FromArchetype(WingArchetype archetype, Vec3? rightWingMount = null)
    {
        var spec = archetype switch
        {
            WingArchetype.XWingAttack => new WingSpec
            {
                Name = "xwing_sfoils_attack",
                Layout = WingLayout.XWingSFoils,
                Airfoil = AirfoilProfile.WedgeFlat,
                HalfSpan = 5.6,
                RootChord = 2.6,
                TipChord = 1.4,
                SweepBack = 1.2,
                AngleDeg = 15.0,
                RootThickness = 0.14,
                TipThickness = 0.07,
                RootVerticalGap = 0.22,
                IncludeRootEngines = true,
                EngineRadius = 0.35,
                EngineLength = 2.7,
                IncludeWingtipCannons = true,
                CannonLength = 2.5,
                IncludeSquadronStripes = true,
                WingMaterial = "armor_white",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                EngineGlowMaterial = "glow_amber",
                Layer = "sfoils_attack"
            },
            WingArchetype.XWingCruise => new WingSpec
            {
                Name = "xwing_sfoils_cruise",
                Layout = WingLayout.XWingSFoils,
                Airfoil = AirfoilProfile.WedgeFlat,
                HalfSpan = 5.6,
                RootChord = 2.6,
                TipChord = 1.4,
                SweepBack = 1.2,
                AngleDeg = 0.0,
                RootThickness = 0.14,
                TipThickness = 0.07,
                RootVerticalGap = 0.16,
                IncludeRootEngines = true,
                EngineRadius = 0.35,
                EngineLength = 2.7,
                IncludeWingtipCannons = true,
                CannonLength = 2.5,
                IncludeSquadronStripes = true,
                WingMaterial = "armor_white",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                EngineGlowMaterial = "glow_amber",
                Layer = "sfoils_cruise"
            },
            WingArchetype.StealthSwept => new WingSpec
            {
                Name = "wings_stealth",
                Layout = WingLayout.Monoplane,
                Airfoil = AirfoilProfile.DiamondSupersonic,
                HalfSpan = 6.8,
                RootChord = 4.8,
                TipChord = 1.6,
                SweepBack = 3.2,
                AngleDeg = 3.5,
                RootThickness = 0.34,
                TipThickness = 0.10,
                IncludeFlapsAilerons = true,
                IncludeLeadingSlats = true,
                IncludeLerx = true,
                ControlDeflectionDeg = 8.0,
                IncludeRootEngines = false,
                IncludeWingtipCannons = false,
                IncludeSquadronStripes = true,
                WingMaterial = "hull_gray",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                Layer = "wings"
            },
            WingArchetype.DeltaInterceptor => new WingSpec
            {
                Name = "wings_delta",
                Layout = WingLayout.Monoplane,
                Airfoil = AirfoilProfile.DiamondSupersonic,
                HalfSpan = 6.0,
                RootChord = 6.6,
                TipChord = 0.9,
                SweepBack = 5.5,
                AngleDeg = -2.0,
                RootThickness = 0.32,
                TipThickness = 0.08,
                IncludeFlapsAilerons = true,
                IncludeLerx = true,
                IncludeRootEngines = false,
                IncludeWingtipCannons = true,
                CannonLength = 1.6,
                IncludeSquadronStripes = true,
                WingMaterial = "armor_white",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                Layer = "wings"
            },
            WingArchetype.ForwardSwept => new WingSpec
            {
                Name = "wings_forward_swept",
                Layout = WingLayout.Monoplane,
                Airfoil = AirfoilProfile.NacaCambered,
                HalfSpan = 6.4,
                RootChord = 4.2,
                TipChord = 1.5,
                SweepBack = -2.2,
                AngleDeg = 5.0,
                RootThickness = 0.30,
                TipThickness = 0.10,
                IncludeFlapsAilerons = true,
                IncludeLeadingSlats = true,
                IncludeLerx = true,
                IncludeRootEngines = false,
                IncludeWingtipCannons = false,
                IncludeSquadronStripes = true,
                WingMaterial = "hull_gray",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                Layer = "wings"
            },
            WingArchetype.GullWingCranked => new WingSpec
            {
                Name = "wings_gull",
                Layout = WingLayout.GullWing,
                Airfoil = AirfoilProfile.NacaCambered,
                HalfSpan = 6.8,
                RootChord = 4.4,
                TipChord = 1.5,
                SweepBack = 2.4,
                AngleDeg = -14.0,     // Inverted gull drop near root
                OuterAngleDeg = 12.0, // Outer wing climbs back up!
                UseMidCrank = true,
                CrankSpanRatio = 0.38,
                CrankChordRatio = 0.72,
                CrankSweepRatio = 0.42,
                RootThickness = 0.32,
                TipThickness = 0.10,
                IncludeFlapsAilerons = true,
                IncludeLeadingSlats = true,
                IncludeLerx = false,
                IncludeRootEngines = false,
                IncludeWingtipCannons = true,
                CannonLength = 1.5,
                IncludeSquadronStripes = true,
                WingMaterial = "hull_gray",
                EdgeMaterial = "hull_dark",
                AccentMaterial = "accent_orange",
                Layer = "wings"
            },
            _ => new WingSpec()
        };

        if (rightWingMount.HasValue)
            spec.SnapToMount(rightWingMount.Value);

        return spec;
    }

    public void SnapToMount(Vec3 rightWingMount)
    {
        RootX = System.Math.Max(0.25, System.Math.Abs(rightWingMount.X));
        RootY = rightWingMount.Y;
        RootLeadZ = rightWingMount.Z + RootChord * 0.45;
        if (HalfSpan < RootX + 1.5)
            HalfSpan = RootX + 4.5;
    }
}

public sealed record WingPanelPreview(
    Vec3 RootLead, Vec3 TipLead, Vec3 TipTrail, Vec3 RootTrail,
    Vec3? CrankLead, Vec3? CrankTrail,
    Vec3? EngineCenter, double EngineRadius,
    Vec3? CannonStart, Vec3? CannonEnd);

public sealed record WingBuildResult(
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    List<WingPanelPreview> Previews);

public static class AircraftWingBuilder
{
    private readonly record struct AirfoilPoint(double ChordFrac, double UpperFrac, double LowerFrac);

    private static AirfoilPoint[] GetAirfoilSamples(AirfoilProfile profile) => profile switch
    {
        AirfoilProfile.DiamondSupersonic =>
        [
            new(0.00, 0.00,  0.00),
            new(0.38, 0.50, -0.50),
            new(1.00, 0.00,  0.00)
        ],
        AirfoilProfile.NacaCambered =>
        [
            // NACA 2412-inspired cambered profile (fuller upper camber, flatter lower surface)
            new(0.00, 0.00,  0.00),
            new(0.15, 0.48, -0.28),
            new(0.35, 0.62, -0.36),
            new(0.68, 0.38, -0.20),
            new(1.00, 0.00,  0.00)
        ],
        _ =>
        [
            new(0.00, 0.50, -0.50),
            new(1.00, 0.18, -0.18)
        ]
    };

    private readonly record struct WingStation(
        Vec3 LeadCenter,
        Vec3 ThickDir,
        Vec3 SpanDir,
        double Chord,
        double Thickness);

    public static WingBuildResult Build(WingSpec spec)
    {
        var geom = new List<GeometryElement>();
        var mounts = new List<PtElement>();
        var previews = new List<WingPanelPreview>();

        double rootX = System.Math.Max(0.2, spec.RootX);
        double wingLen = System.Math.Max(0.8, spec.HalfSpan - rootX);
        double rootChord = System.Math.Max(0.4, spec.RootChord);
        double tipChord = System.Math.Max(0.2, spec.TipChord);
        double rootThick = System.Math.Max(0.04, spec.RootThickness);
        double tipThick = System.Math.Max(0.02, spec.TipThickness);
        bool multiSection = spec.UseMidCrank || spec.Layout == WingLayout.GullWing;
        var profile = GetAirfoilSamples(spec.Airfoil);

        var verticalConfigs = spec.Layout switch
        {
            WingLayout.XWingSFoils => new (double VSign, double YOffset, double InnerDeg, double OuterDeg, string Tag)[]
            {
                ( 1.0,  spec.RootVerticalGap * 0.5,  spec.AngleDeg,  spec.AngleDeg, "U"),
                (-1.0, -spec.RootVerticalGap * 0.5, -spec.AngleDeg, -spec.AngleDeg, "L")
            },
            WingLayout.StackedBiplane => new (double VSign, double YOffset, double InnerDeg, double OuterDeg, string Tag)[]
            {
                ( 1.0,  System.Math.Max(0.8, spec.RootVerticalGap),  spec.AngleDeg, spec.AngleDeg, "U"),
                (-1.0, -System.Math.Max(0.8, spec.RootVerticalGap),  spec.AngleDeg, spec.AngleDeg, "L")
            },
            WingLayout.GullWing => new (double VSign, double YOffset, double InnerDeg, double OuterDeg, string Tag)[]
            {
                ( 1.0, 0.0, spec.AngleDeg, spec.OuterAngleDeg, "")
            },
            _ => new (double VSign, double YOffset, double InnerDeg, double OuterDeg, string Tag)[]
            {
                ( 1.0, 0.0, spec.AngleDeg, multiSection ? spec.OuterAngleDeg : spec.AngleDeg, "")
            }
        };

        foreach (double side in new[] { -1.0, 1.0 })
        {
            string sideTag = side < 0 ? "L" : "R";

            foreach (var cfg in verticalConfigs)
            {
                double inRad = cfg.InnerDeg * System.Math.PI / 180.0;
                double outRad = cfg.OuterDeg * System.Math.PI / 180.0;
                Vec3 inSpan = new(side * System.Math.Cos(inRad), System.Math.Sin(inRad), 0);
                Vec3 inThick = new(-side * System.Math.Sin(inRad), System.Math.Cos(inRad), 0);
                Vec3 outSpan = new(side * System.Math.Cos(outRad), System.Math.Sin(outRad), 0);
                Vec3 outThick = new(-side * System.Math.Sin(outRad), System.Math.Cos(outRad), 0);

                Vec3 rootLead = new(side * rootX, spec.RootY + cfg.YOffset, spec.RootLeadZ);

                var stations = new List<WingStation>();
                Vec3? crankLead = null, crankTrail = null;
                Vec3 tipLead;
                double tipTiltDeg = cfg.OuterDeg;

                if (multiSection)
                {
                    double crankFrac = System.Math.Clamp(spec.CrankSpanRatio, 0.20, 0.80);
                    double innerLen = wingLen * crankFrac;
                    double outerLen = wingLen * (1.0 - crankFrac);
                    double crankChord = System.Math.Max(tipChord, rootChord * System.Math.Clamp(spec.CrankChordRatio, 0.35, 1.0));
                    double crankSweep = spec.SweepBack * System.Math.Clamp(spec.CrankSweepRatio, 0.15, 0.85);
                    double crankThick = rootThick + (tipThick - rootThick) * crankFrac;

                    Vec3 cLead = rootLead + inSpan * innerLen + new Vec3(0, 0, -crankSweep);
                    Vec3 midThick = (inThick + outThick).Normalized();
                    tipLead = cLead + outSpan * outerLen + new Vec3(0, 0, -(spec.SweepBack - crankSweep));

                    stations.Add(new WingStation(rootLead, inThick, inSpan, rootChord, rootThick));
                    stations.Add(new WingStation(cLead, midThick, outSpan, crankChord, crankThick));
                    stations.Add(new WingStation(tipLead, outThick, outSpan, tipChord, tipThick));

                    crankLead = cLead;
                    crankTrail = cLead + new Vec3(0, 0, -crankChord);
                }
                else
                {
                    tipLead = rootLead + inSpan * wingLen + new Vec3(0, 0, -spec.SweepBack);
                    stations.Add(new WingStation(rootLead, inThick, inSpan, rootChord, rootThick));
                    stations.Add(new WingStation(tipLead, inThick, inSpan, tipChord, tipThick));
                    tipTiltDeg = cfg.InnerDeg;
                }

                // Loft airfoil skins between each consecutive wing station
                for (int seg = 0; seg < stations.Count - 1; seg++)
                    LoftWingSegment(geom, stations[seg], stations[seg + 1], profile, side, spec);

                // Root & Tip caps
                EmitStationCap(geom, stations[0], profile, isTip: false, side, spec.EdgeMaterial, spec.Layer);
                EmitStationCap(geom, stations[^1], profile, isTip: true, side, spec.AccentMaterial, spec.Layer);

                // Optional LERX (Leading-Edge Root Extension curving forward into fuselage flank!)
                if (spec.IncludeLerx && cfg.VSign > 0)
                {
                    double lerxFwd = System.Math.Min(3.2, rootChord * 0.58);
                    double lerxSpan = System.Math.Min(1.25, wingLen * 0.24);
                    Vec3 pRootFwd = rootLead + new Vec3(0, 0, lerxFwd);
                    Vec3 pOutAft = rootLead + inSpan * lerxSpan + new Vec3(0, 0, -spec.SweepBack * (lerxSpan / wingLen));
                    Vec3 pMidCurve = rootLead + inSpan * (lerxSpan * 0.42) + new Vec3(0, 0, lerxFwd * 0.42);
                    Vec3 th = inThick * (rootThick * 0.28);

                    geom.Add(new QuadElement { Material = spec.WingMaterial, Layer = spec.Layer, P1 = pRootFwd + th, P2 = pMidCurve + th, P3 = pOutAft + th, P4 = rootLead + th });
                    geom.Add(new QuadElement { Material = spec.EdgeMaterial, Layer = spec.Layer, P1 = pRootFwd - th, P2 = rootLead - th, P3 = pOutAft - th, P4 = pMidCurve - th });
                    geom.Add(new QuadElement { Material = spec.EdgeMaterial, Layer = spec.Layer, P1 = pRootFwd + th, P2 = pRootFwd - th, P3 = pMidCurve - th, P4 = pMidCurve + th });
                    geom.Add(new QuadElement { Material = spec.EdgeMaterial, Layer = spec.Layer, P1 = pMidCurve + th, P2 = pMidCurve - th, P3 = pOutAft - th, P4 = pOutAft + th });
                }

                // Optional Trailing-Edge Flaps & Ailerons (with configurable deflection!)
                if (spec.IncludeFlapsAilerons)
                {
                    double deflRad = spec.ControlDeflectionDeg * System.Math.PI / 180.0;
                    var lastSegA = stations[0];
                    var lastSegB = stations[^1];
                    // Flap (inboard 12%..50%) + Aileron (outboard 54%..88%)
                    EmitControlSurface(geom, stations, 0.10, 0.48, 0.24, deflRad, isLeadingEdge: false, spec.EdgeMaterial, spec.Layer);
                    EmitControlSurface(geom, stations, 0.54, 0.88, 0.20, -deflRad * 0.5, isLeadingEdge: false, spec.AccentMaterial, spec.Layer);
                }

                // Optional Leading-Edge Slats (outboard 20%..85%)
                if (spec.IncludeLeadingSlats)
                {
                    double slatRad = System.Math.Max(0.0, spec.ControlDeflectionDeg * 0.6) * System.Math.PI / 180.0;
                    EmitControlSurface(geom, stations, 0.20, 0.85, 0.14, slatRad, isLeadingEdge: true, spec.EdgeMaterial, spec.Layer);
                }

                // Optional Squadron Accent Stripes
                if (spec.IncludeSquadronStripes)
                {
                    var stA = SampleStation(stations, 0.24);
                    var stB = SampleStation(stations, 0.36);
                    double outSign = cfg.VSign >= 0 ? 1.0 : -1.0;
                    double offA = stA.Thickness * 0.54;
                    double offB = stB.Thickness * 0.54;
                    geom.Add(new QuadElement
                    {
                        Material = spec.AccentMaterial,
                        Layer = spec.Layer,
                        P1 = stA.LeadCenter + stA.ThickDir * (outSign * offA) + new Vec3(0, 0, -stA.Chord * 0.18),
                        P2 = stB.LeadCenter + stB.ThickDir * (outSign * offB) + new Vec3(0, 0, -stB.Chord * 0.18),
                        P3 = stB.LeadCenter + stB.ThickDir * (outSign * offB * 0.65) + new Vec3(0, 0, -stB.Chord * 0.78),
                        P4 = stA.LeadCenter + stA.ThickDir * (outSign * offA * 0.65) + new Vec3(0, 0, -stA.Chord * 0.78)
                    });
                }

                // Optional Inboard Wing-Root Engine Nacelles (pivots cleanly WITH S-Foil!)
                Vec3? enginePosPreview = null;
                if (spec.IncludeRootEngines)
                {
                    double engRad = System.Math.Max(0.14, spec.EngineRadius);
                    double engLen = System.Math.Max(0.8, spec.EngineLength);
                    double engSpan = engRad * 1.15;
                    double engNormalOff = cfg.VSign * (rootThick * 0.5 + engRad * 0.85);
                    double zTrailRoot = spec.RootLeadZ - rootChord;
                    Vec3 engCenter = new Vec3(side * rootX, spec.RootY + cfg.YOffset, zTrailRoot + engLen * 0.28)
                                     + inSpan * engSpan + inThick * engNormalOff;
                    enginePosPreview = engCenter;

                    geom.Add(new CylElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = engCenter + new Vec3(0, 0, engLen * 0.44), Radius = engRad * 1.06, Length = engLen * 0.16, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                    geom.Add(new CylElement { Material = "hull_gray", Layer = spec.Layer, Position = engCenter, Radius = engRad, Length = engLen, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                    geom.Add(new CylElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = engCenter + new Vec3(0, 0, -engLen * 0.54), Radius = engRad * 0.86, Length = engLen * 0.24, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                    geom.Add(new CylElement { Material = spec.EngineGlowMaterial, Layer = spec.Layer, Position = engCenter + new Vec3(0, 0, -engLen * 0.65), Radius = engRad * 0.68, Length = 0.14, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                }

                // Optional Wingtip Laser Cannons
                Vec3? cannonStart = null, cannonEnd = null;
                var tipSt = stations[^1];
                if (spec.IncludeWingtipCannons)
                {
                    double cLen = System.Math.Max(0.8, spec.CannonLength);
                    Vec3 tipOut = tipSt.LeadCenter + tipSt.SpanDir * 0.08;
                    Vec3 podCenter = tipOut + new Vec3(0, 0, -tipSt.Chord * 0.5);
                    Vec3 barrelMid = tipOut + new Vec3(0, 0, 0.05 + cLen * 0.5);
                    Vec3 muzzlePos = tipOut + new Vec3(0, 0, 0.05 + cLen);
                    cannonStart = tipOut + new Vec3(0, 0, -tipSt.Chord);
                    cannonEnd = muzzlePos;

                    geom.Add(new BoxElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = podCenter, Size = new Vec3(0.22, 0.22, tipSt.Chord * 0.95), RotationDeg = new Vec3(0, 0, side * tipTiltDeg) });
                    geom.Add(new CylElement { Material = spec.WingMaterial, Layer = spec.Layer, Position = barrelMid, Radius = 0.055, Length = cLen, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                    geom.Add(new CylElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = tipOut + new Vec3(0, 0, 0.05 + cLen * 0.28), Radius = 0.088, Length = cLen * 0.22, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                    geom.Add(new BoxElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = tipOut + new Vec3(0, 0, 0.05 + cLen * 0.96), Size = new Vec3(0.05, 0.22, 0.26), RotationDeg = new Vec3(0, 0, side * tipTiltDeg) });
                    geom.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = muzzlePos, Radius = 0.042, Length = 0.14, Segments = 8, RotationDeg = new Vec3(90, 0, 0) });
                }

                // Wingtip mount anchor + underwing ordnance pylon mount (for Monoplane/GullWing!)
                string tipName = string.IsNullOrEmpty(cfg.Tag) ? $"mount_wingtip_{sideTag}" : $"mount_wingtip_{cfg.Tag}{sideTag}";
                mounts.Add(new PtElement { Name = tipName, Position = tipSt.LeadCenter + new Vec3(0, 0, -tipSt.Chord * 0.5) });

                if (spec.Layout is WingLayout.Monoplane or WingLayout.GullWing)
                {
                    var pySt = SampleStation(stations, 0.42);
                    Vec3 pyPos = pySt.LeadCenter - pySt.ThickDir * (pySt.Thickness * 0.55) + new Vec3(0, 0, -pySt.Chord * 0.45);
                    mounts.Add(new PtElement { Name = $"mount_pylon_{sideTag}", Position = pyPos });
                }

                previews.Add(new WingPanelPreview(
                    rootLead,
                    tipLead,
                    tipLead + new Vec3(0, 0, -tipChord),
                    rootLead + new Vec3(0, 0, -rootChord),
                    crankLead,
                    crankTrail,
                    enginePosPreview,
                    spec.EngineRadius,
                    cannonStart,
                    cannonEnd));
            }

            if (spec.Layout == WingLayout.StackedBiplane && spec.IncludeBiplaneStruts)
            {
                double rad = spec.AngleDeg * System.Math.PI / 180.0;
                double gap = System.Math.Max(0.8, spec.RootVerticalGap);
                double strutSpan = wingLen * 0.72;
                double sx = side * (rootX + strutSpan * System.Math.Cos(rad));
                double sy = spec.RootY + strutSpan * System.Math.Sin(rad);
                double sz = spec.RootLeadZ - spec.SweepBack * 0.72 - (rootChord + tipChord) * 0.25;
                geom.Add(new BoxElement { Material = spec.EdgeMaterial, Layer = spec.Layer, Position = new Vec3(sx, sy, sz), Size = new Vec3(0.10, gap * 2.0, 0.45) });
            }
        }

        var all = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        if (spec.PackageAsSubmodel)
        {
            string smName = Sanitize(spec.Name, "wing_assembly");
            all.Add(new SubmodelBegin { Name = smName });
            all.AddRange(geom);
            all.Add(new SubmodelEnd());
            all.Add(new RefElement { Target = $"#{smName}", Position = Vec3.Zero, Layer = spec.Layer });
        }
        else
        {
            all.AddRange(geom);
        }
        all.AddRange(mounts);

        return new WingBuildResult(geom, mounts, all, previews);
    }

    private static void LoftWingSegment(
        List<GeometryElement> geom, WingStation a, WingStation b,
        AirfoilPoint[] profile, double side, WingSpec spec)
    {
        for (int i = 0; i < profile.Length - 1; i++)
        {
            var p0 = profile[i];
            var p1 = profile[i + 1];

            Vec3 aTop0 = EvalProfile(a, p0.ChordFrac, p0.UpperFrac);
            Vec3 aTop1 = EvalProfile(a, p1.ChordFrac, p1.UpperFrac);
            Vec3 bTop0 = EvalProfile(b, p0.ChordFrac, p0.UpperFrac);
            Vec3 bTop1 = EvalProfile(b, p1.ChordFrac, p1.UpperFrac);

            Vec3 aBot0 = EvalProfile(a, p0.ChordFrac, p0.LowerFrac);
            Vec3 aBot1 = EvalProfile(a, p1.ChordFrac, p1.LowerFrac);
            Vec3 bBot0 = EvalProfile(b, p0.ChordFrac, p0.LowerFrac);
            Vec3 bBot1 = EvalProfile(b, p1.ChordFrac, p1.LowerFrac);

            if (side > 0)
            {
                geom.Add(new QuadElement { Material = spec.WingMaterial, Layer = spec.Layer, P1 = aTop0, P2 = bTop0, P3 = bTop1, P4 = aTop1 });
                geom.Add(new QuadElement { Material = spec.WingMaterial, Layer = spec.Layer, P1 = aBot0, P2 = aBot1, P3 = bBot1, P4 = bBot0 });
            }
            else
            {
                geom.Add(new QuadElement { Material = spec.WingMaterial, Layer = spec.Layer, P1 = aTop0, P2 = aTop1, P3 = bTop1, P4 = bTop0 });
                geom.Add(new QuadElement { Material = spec.WingMaterial, Layer = spec.Layer, P1 = aBot0, P2 = bBot0, P3 = bBot1, P4 = aBot1 });
            }
        }

        // If WedgeFlat has blunt leading/trailing faces, cap them cleanly
        if (profile[0].UpperFrac - profile[0].LowerFrac > 0.05)
        {
            Vec3 aLT = EvalProfile(a, 0, profile[0].UpperFrac);
            Vec3 aLB = EvalProfile(a, 0, profile[0].LowerFrac);
            Vec3 bLT = EvalProfile(b, 0, profile[0].UpperFrac);
            Vec3 bLB = EvalProfile(b, 0, profile[0].LowerFrac);
            geom.Add(new QuadElement { Material = spec.EdgeMaterial, Layer = spec.Layer, P1 = aLT, P2 = aLB, P3 = bLB, P4 = bLT });
        }
        if (profile[^1].UpperFrac - profile[^1].LowerFrac > 0.05)
        {
            Vec3 aTT = EvalProfile(a, 1, profile[^1].UpperFrac);
            Vec3 aTB = EvalProfile(a, 1, profile[^1].LowerFrac);
            Vec3 bTT = EvalProfile(b, 1, profile[^1].UpperFrac);
            Vec3 bTB = EvalProfile(b, 1, profile[^1].LowerFrac);
            geom.Add(new QuadElement { Material = spec.EdgeMaterial, Layer = spec.Layer, P1 = aTT, P2 = bTT, P3 = bTB, P4 = aTB });
        }
    }

    private static void EmitStationCap(
        List<GeometryElement> geom, WingStation st, AirfoilPoint[] profile,
        bool isTip, double side, string mat, string layer)
    {
        for (int i = 0; i < profile.Length - 1; i++)
        {
            Vec3 t0 = EvalProfile(st, profile[i].ChordFrac, profile[i].UpperFrac);
            Vec3 b0 = EvalProfile(st, profile[i].ChordFrac, profile[i].LowerFrac);
            Vec3 t1 = EvalProfile(st, profile[i + 1].ChordFrac, profile[i + 1].UpperFrac);
            Vec3 b1 = EvalProfile(st, profile[i + 1].ChordFrac, profile[i + 1].LowerFrac);

            if (Vec3.Distance(t0, b0) < 1e-4)
                geom.Add(new TriElement { Material = mat, Layer = layer, P1 = t0, P2 = isTip ? b1 : t1, P3 = isTip ? t1 : b1 });
            else if (Vec3.Distance(t1, b1) < 1e-4)
                geom.Add(new TriElement { Material = mat, Layer = layer, P1 = t1, P2 = isTip ? t0 : b0, P3 = isTip ? b0 : t0 });
            else
                geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = t0, P2 = b0, P3 = b1, P4 = t1 });
        }
    }

    private static void EmitControlSurface(
        List<GeometryElement> geom, List<WingStation> stations,
        double f0, double f1, double chordFrac, double deflRad,
        bool isLeadingEdge, string mat, string layer)
    {
        var stA = SampleStation(stations, f0);
        var stB = SampleStation(stations, f1);

        double cA = stA.Chord * chordFrac;
        double cB = stB.Chord * chordFrac;
        double dirZ = isLeadingEdge ? 1.0 : -1.0;

        Vec3 hingeA = isLeadingEdge ? stA.LeadCenter : stA.LeadCenter + new Vec3(0, 0, -stA.Chord);
        Vec3 hingeB = isLeadingEdge ? stB.LeadCenter : stB.LeadCenter + new Vec3(0, 0, -stB.Chord);

        // Deflected edge extends outward along dirZ and tilts downward by sin(deflRad)
        Vec3 edgeA = hingeA + new Vec3(0, 0, dirZ * cA * System.Math.Cos(deflRad)) - stA.ThickDir * (cA * System.Math.Sin(deflRad));
        Vec3 edgeB = hingeB + new Vec3(0, 0, dirZ * cB * System.Math.Cos(deflRad)) - stB.ThickDir * (cB * System.Math.Sin(deflRad));

        Vec3 thA = stA.ThickDir * (stA.Thickness * 0.16);
        Vec3 thB = stB.ThickDir * (stB.Thickness * 0.16);

        geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = hingeA + thA, P2 = hingeB + thB, P3 = edgeB + thB * 0.4, P4 = edgeA + thA * 0.4 });
        geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = hingeA - thA, P2 = edgeA - thA * 0.4, P3 = edgeB - thB * 0.4, P4 = hingeB - thB });
    }

    private static WingStation SampleStation(List<WingStation> stations, double t)
    {
        t = System.Math.Clamp(t, 0.0, 1.0);
        if (stations.Count == 2)
            return LerpStation(stations[0], stations[1], t);
        if (t <= 0.5)
            return LerpStation(stations[0], stations[1], t * 2.0);
        return LerpStation(stations[1], stations[2], (t - 0.5) * 2.0);
    }

    private static WingStation LerpStation(WingStation a, WingStation b, double t) => new(
        Vec3.Lerp(a.LeadCenter, b.LeadCenter, t),
        Vec3.Lerp(a.ThickDir, b.ThickDir, t).Normalized(),
        Vec3.Lerp(a.SpanDir, b.SpanDir, t).Normalized(),
        a.Chord + (b.Chord - a.Chord) * t,
        a.Thickness + (b.Thickness - a.Thickness) * t);

    private static Vec3 EvalProfile(WingStation st, double chordFrac, double thickFrac) =>
        st.LeadCenter + new Vec3(0, 0, -st.Chord * chordFrac) + st.ThickDir * (st.Thickness * thickFrac);

    private static string Sanitize(string s, string fallback)
    {
        var chars = s.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string cleaned = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}

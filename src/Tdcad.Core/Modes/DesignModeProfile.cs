using Tdcad.Core.Editing;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum DesignMode
{
    HumanScale,
    Vehicles,
    Mechs,
    Aircraft,
    Starships,
    Buildings
}

public sealed record DesignModeProfile(
    DesignMode Mode,
    string DisplayName,
    string ShortLabel,
    string ScaleSummary,
    string Description,
    double GridSpacing,
    int GridHalfCount,
    int GridMajorEvery,
    double DefaultCameraDistance,
    NudgePreset[] NudgePresets,
    int DefaultNudgePresetIndex,
    string[] RoadmapHighlights);

public sealed record OverlayLine(Vec3 P0, Vec3 P1, float R, float G, float B, float A);

public sealed record OverlayBox(Vec3 Center, Vec3 Size, Vec3 RotationDeg, float R, float G, float B, float A);

public sealed class ReferenceOverlayData
{
    public List<OverlayLine> Lines { get; } = [];
    public List<OverlayBox> GhostBoxes { get; } = [];
}

public static class DesignModeCatalog
{
    private static readonly Dictionary<DesignMode, DesignModeProfile> Profiles = new()
    {
        [DesignMode.HumanScale] = new DesignModeProfile(
            Mode: DesignMode.HumanScale,
            DisplayName: "Human Scale",
            ShortLabel: "Human",
            ScaleSummary: "1.8 m reference | Grid: 0.1 m",
            Description: "Battle armor, powered exosuits, infantry weapons, helmets, and human-scale drones.",
            GridSpacing: 0.1,
            GridHalfCount: 25,
            GridMajorEvery: 5,
            DefaultCameraDistance: 3.6,
            NudgePresets:
            [
                new("Coarse (F9)", 0.10, 0.10, 0.10, 45.0),
                new("Medium (F10)", 0.05, 0.05, 0.05, 15.0),
                new("Fine (F11)", 0.01, 0.01, 0.01, 5.0),
                new("Micro (F12)", 0.002, 0.002, 0.002, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Articulated human rig with pose presets (T-pose, combat stance, crouched, seated)",
                "Clearance/collision heatmap checking armor plates against joint range-of-motion",
                "Interactive skeletal animation playback to test armor clipping during walking/aiming",
                "Anatomical landmark snap points (shoulders, wrists, chest hardpoint, visor)",
                "Curved compound armor plate lofting & visor contour tool"
            ]),

        [DesignMode.Vehicles] = new DesignModeProfile(
            Mode: DesignMode.Vehicles,
            DisplayName: "Vehicles",
            ShortLabel: "Vehicles",
            ScaleSummary: "4–10 m ground scale | Grid: 0.5 m",
            Description: "Main battle tanks, APCs, wheeled scouts, hovertanks, and mobile artillery.",
            GridSpacing: 0.5,
            GridHalfCount: 24,
            GridMajorEvery: 4,
            DefaultCameraDistance: 13.0,
            NudgePresets:
            [
                new("Coarse (F9)", 0.50, 0.50, 0.50, 45.0),
                new("Medium (F10)", 0.20, 0.20, 0.20, 15.0),
                new("Fine (F11)", 0.05, 0.05, 0.05, 5.0),
                new("Micro (F12)", 0.01, 0.01, 0.01, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Parametric tank tread path builder with automatic sprocket/idler/road-wheel tensioning",
                "Suspension travel preview & terrain slope clearance checker",
                "Turret traverse & gun depression/elevation arc visualizer",
                "Sloped reactive armor (ERA) tile array generator & stowage rack kitbashing",
                "Interior crew compartment cutaway templates (driver/gunner/commander seats)"
            ]),

        [DesignMode.Mechs] = new DesignModeProfile(
            Mode: DesignMode.Mechs,
            DisplayName: "Mechs",
            ShortLabel: "Mechs",
            ScaleSummary: "8–16 m walker scale | Grid: 1.0 m",
            Description: "Bipedal & quadrupedal combat walkers, industrial loaders, and titan-class mechs.",
            GridSpacing: 1.0,
            GridHalfCount: 20,
            GridMajorEvery: 5,
            DefaultCameraDistance: 20.0,
            NudgePresets:
            [
                new("Coarse (F9)", 1.00, 1.00, 1.00, 45.0),
                new("Medium (F10)", 0.25, 0.25, 0.25, 15.0),
                new("Fine (F11)", 0.05, 0.05, 0.05, 5.0),
                new("Micro (F12)", 0.01, 0.01, 0.01, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Live IK leg rigging (humanoid, digitigrade/chicken-walker, and spider/quadruped)",
                "Center-of-gravity & footprint stability indicator for believable mech posture",
                "Hydraulic actuator & cable auto-routing that stretches cleanly between moving limbs",
                "Modular hardpoint socket system (shoulder cannons, arm pods, jump jets)",
                "Walk-cycle & torso-twist pose previewer with armor clearance checks"
            ]),

        [DesignMode.Aircraft] = new DesignModeProfile(
            Mode: DesignMode.Aircraft,
            DisplayName: "Aircraft",
            ShortLabel: "Aircraft",
            ScaleSummary: "10–24 m aerospace scale | Grid: 1.0 m",
            Description: "Aerospace fighters, interceptors, gunships, VTOL dropships, and atmospheric craft.",
            GridSpacing: 1.0,
            GridHalfCount: 24,
            GridMajorEvery: 5,
            DefaultCameraDistance: 24.0,
            NudgePresets:
            [
                new("Coarse (F9)", 1.00, 1.00, 1.00, 45.0),
                new("Medium (F10)", 0.25, 0.25, 0.25, 15.0),
                new("Fine (F11)", 0.05, 0.05, 0.05, 5.0),
                new("Micro (F12)", 0.01, 0.01, 0.01, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Parametric airfoil & swept/delta/forward-swept wing lofting with control surfaces",
                "Cross-section fuselage loft builder (nose cone, intakes, spine, tail boom)",
                "Bubble & faceted canopy generator with seated pilot eye-line visibility check",
                "Underwing ordnance pylons, landing gear bays & retracted/deployed gear toggle",
                "Live bilateral symmetry editing & RCS thruster / afterburner plume presets"
            ]),

        [DesignMode.Starships] = new DesignModeProfile(
            Mode: DesignMode.Starships,
            DisplayName: "Starships",
            ShortLabel: "Starships",
            ScaleSummary: "30–300 m+ capital scale | Grid: 5.0 m",
            Description: "Corvettes, frigates, cruisers, freighters, and modular space stations.",
            GridSpacing: 5.0,
            GridHalfCount: 24,
            GridMajorEvery: 5,
            DefaultCameraDistance: 45.0,
            NudgePresets:
            [
                new("Coarse (F9)", 5.00, 5.00, 5.00, 45.0),
                new("Medium (F10)", 1.00, 1.00, 1.00, 15.0),
                new("Fine (F11)", 0.25, 0.25, 0.25, 5.0),
                new("Micro (F12)", 0.05, 0.05, 0.05, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Multi-deck interior planner with automatic 3m deck guides & cutaway slice presets",
                "Hangar bay clearance validator (drop your Aircraft models inside Starship bays!)",
                "Window strip & lit-porthole procedural generator for instant capital-ship scale",
                "Broadside turret arc-of-fire & thruster thrust-axis alignment indicators",
                "Radial/linear hull-rib & rotating habitat-ring array generators"
            ]),

        [DesignMode.Buildings] = new DesignModeProfile(
            Mode: DesignMode.Buildings,
            DisplayName: "Buildings & Architecture",
            ShortLabel: "Buildings",
            ScaleSummary: "3–200 m+ architectural scale | Grid: 1.0 m (4 m bays)",
            Description: "Sci-fi outposts, armored bunkers, colony corridors, orbital towers, starport hangars & multi-floor interiors.",
            GridSpacing: 1.0,
            GridHalfCount: 24,
            GridMajorEvery: 4,
            DefaultCameraDistance: 28.0,
            NudgePresets:
            [
                new("Bay (F9)", 4.00, 4.00, 4.00, 45.0),
                new("Meter (F10)", 1.00, 1.00, 1.00, 15.0),
                new("Fine (F11)", 0.25, 0.25, 0.25, 5.0),
                new("Trim (F12)", 0.05, 0.05, 0.05, 1.0)
            ],
            DefaultNudgePresetIndex: 1,
            RoadmapHighlights:
            [
                "Modular bay & structural frame generator (Columns × Rows × Stories on 3m/4m/6m grids)",
                "Sci-fi archetypes: Habitat Dome, Armored Bunker, Colony Corridor, Orbital Tower & Starport Pad",
                "Parametric sliding airlocks, circular pressure hatches & mech/vehicle garage doors (Open ↔ Closed)",
                "Code-calibrated staircases, sloped vehicle/mech access ramps & glass/armored elevator shafts",
                "Gridded catwalks with safety railings, illuminated curtain-wall facades & multi-floor cutaway inspector"
            ])
    };

    public static IReadOnlyList<DesignModeProfile> All { get; } =
    [
        Profiles[DesignMode.HumanScale],
        Profiles[DesignMode.Vehicles],
        Profiles[DesignMode.Mechs],
        Profiles[DesignMode.Aircraft],
        Profiles[DesignMode.Starships],
        Profiles[DesignMode.Buildings]
    ];

    public static DesignModeProfile Get(DesignMode mode) => Profiles[mode];

    /// <summary>
    /// Builds a non-destructive 3D visual scale reference overlay (human mannequin, vehicle envelope,
    /// mech skeleton + pilot + live CG/footprint stability polygon, aircraft sweep guides + seated pilot sight-line cone,
    /// or starship deck/scale bars + turret firing arcs + thrust axis + hangar bay envelope).
    /// </summary>
    public static ReferenceOverlayData BuildReferenceOverlay(
        DesignMode mode,
        Vec3? activeMountAnchor = null,
        MechStabilityReport? mechStability = null,
        StarshipOverlayInfo? starshipInfo = null,
        HumanClearanceReport? humanClearance = null)
    {
        var data = new ReferenceOverlayData();
        switch (mode)
        {
            case DesignMode.HumanScale:
                AddHumanMannequinOverlay(data, Vec3.Zero, 1.0, 0.22f, 0.85f, 1.0f);
                // 1.8m height guide line beside mannequin
                AddAxisTickLine(data, new Vec3(-0.75, 0, 0), new Vec3(-0.75, 1.80, 0), 0.2, 0.4f, 0.9f, 0.7f);
                // Live 3D Joint Clearance Heatmap & Articulated Pose Bones!
                if (humanClearance != null)
                    HumanScaleRigAndArmorBuilder.AppendHumanClearanceOverlay(data, humanClearance);
                break;

            case DesignMode.Vehicles:
                // 3.6m W x 2.6m H x 7.0m L MBT/APC reference envelope
                AddWireBox(data, new Vec3(0, 1.3, 0), new Vec3(3.6, 2.6, 7.0), 0.30f, 0.85f, 1.0f, 0.55f);
                // Ground clearance line at 0.45m
                AddWireBox(data, new Vec3(0, 0.225, 0), new Vec3(3.4, 0.45, 6.4), 0.95f, 0.72f, 0.22f, 0.45f);
                // Standing 1.8m crew silhouette beside vehicle for instant scale feel
                AddHumanMannequinOverlay(data, new Vec3(-2.8, 0, 1.2), 1.0, 0.95f, 0.80f, 0.30f);
                // Turret Traverse Ring, Gun Depression/Elevation Arcs & 30-deg Slope Clearance Lines
                VehicleTurretAndDetailBuilder.AppendVehicleOverlayGuides(data, activeMountAnchor ?? new Vec3(0, 1.55, 0.25));
                break;

            case DesignMode.Mechs:
                // 10m Mech skeleton + joint crosshairs
                AddMechSkeletonOverlay(data);
                // Standing 1.8m pilot at foot for dramatic scale contrast
                AddHumanMannequinOverlay(data, new Vec3(-3.6, 0, 1.8), 1.0, 0.95f, 0.80f, 0.30f);
                AddAxisTickLine(data, new Vec3(-4.6, 0, 0), new Vec3(-4.6, 10.0, 0), 1.0, 0.4f, 0.9f, 0.7f);
                // Live 3D Center-of-Gravity Plumb Line & Support Footprint Stability Polygon!
                if (mechStability != null)
                    MechWeaponAndArmorBuilder.AppendMechStabilityOverlay(data, mechStability);
                break;

            case DesignMode.Aircraft:
                // Aerospace fighter envelope: 14m wingspan, 16m length, centerline datum, sweep lines (30 deg & 45 deg)
                AddWireBox(data, new Vec3(0, 1.6, 0), new Vec3(14.0, 3.2, 16.0), 0.25f, 0.80f, 1.0f, 0.35f);
                // Fuselage datum line
                data.Lines.Add(new OverlayLine(new Vec3(0, 1.5, -9.0), new Vec3(0, 1.5, 9.5), 0.30f, 0.95f, 1.0f, 0.85f));
                // 30-degree & 45-degree wing sweep guide rays from (0, 1.5, 2.0)
                double span = 7.5;
                double z30 = 2.0 - span * System.Math.Tan(30.0 * System.Math.PI / 180.0);
                double z45 = 2.0 - span * System.Math.Tan(45.0 * System.Math.PI / 180.0);
                data.Lines.Add(new OverlayLine(new Vec3(0, 1.5, 2.0), new Vec3(span, 1.5, z30), 0.95f, 0.78f, 0.25f, 0.65f));
                data.Lines.Add(new OverlayLine(new Vec3(0, 1.5, 2.0), new Vec3(-span, 1.5, z30), 0.95f, 0.78f, 0.25f, 0.65f));
                data.Lines.Add(new OverlayLine(new Vec3(0, 1.5, 2.0), new Vec3(span, 1.5, z45), 0.45f, 0.95f, 0.65f, 0.55f));
                data.Lines.Add(new OverlayLine(new Vec3(0, 1.5, 2.0), new Vec3(-span, 1.5, z45), 0.45f, 0.95f, 0.65f, 0.55f));
                // Seated 1.8m pilot silhouette + Pilot Sight-Line Cone (anchored to fuselage mount_cockpit when present!)
                Vec3 seatPos = activeMountAnchor.HasValue
                    ? activeMountAnchor.Value + new Vec3(0, -0.35, 0)
                    : new Vec3(0, 1.35, 3.2);
                AddSeatedPilotOverlay(data, seatPos, 0.95f, 0.82f, 0.30f);
                AircraftCanopyBuilder.AppendPilotSightLines(data, activeMountAnchor ?? new Vec3(0, 1.75, 3.2));
                break;

            case DesignMode.Starships:
                if (starshipInfo != null)
                {
                    StarshipSystemsBuilder.AppendStarshipOverlay(data, starshipInfo);
                    // 14m fighter comparison silhouette beside ship for scale feel
                    double refX = starshipInfo.ShipBounds.Min.X - 16.0;
                    AddWireBox(data, new Vec3(refX, 0, 0), new Vec3(12.0, 3.0, 15.0), 0.95f, 0.78f, 0.25f, 0.60f);
                }
                else
                {
                    // 60m Corvette/Frigate bounding envelope + 3m deck-level planes + 15m fighter hangar silhouette
                    AddWireBox(data, new Vec3(0, 0, 0), new Vec3(24.0, 15.0, 60.0), 0.25f, 0.80f, 1.0f, 0.35f);
                    // Deck level guide rails every 3.0m along spine
                    for (double dy = -6.0; dy <= 6.0; dy += 3.0)
                    {
                        data.Lines.Add(new OverlayLine(new Vec3(-12, dy, -30), new Vec3(-12, dy, 30), 0.35f, 0.90f, 0.70f, 0.45f));
                        data.Lines.Add(new OverlayLine(new Vec3(12, dy, -30), new Vec3(12, dy, 30), 0.35f, 0.90f, 0.70f, 0.45f));
                    }
                    // 14m fighter comparison silhouette next to hull for scale feel
                    AddWireBox(data, new Vec3(-22, 0, 0), new Vec3(12.0, 3.0, 15.0), 0.95f, 0.78f, 0.25f, 0.60f);
                    data.Lines.Add(new OverlayLine(new Vec3(-22, 0, 7.5), new Vec3(-28, 0, -4.5), 0.95f, 0.78f, 0.25f, 0.75f));
                    data.Lines.Add(new OverlayLine(new Vec3(-22, 0, 7.5), new Vec3(-16, 0, -4.5), 0.95f, 0.78f, 0.25f, 0.75f));
                    data.Lines.Add(new OverlayLine(new Vec3(-28, 0, -4.5), new Vec3(-16, 0, -4.5), 0.95f, 0.78f, 0.25f, 0.75f));
                }
                break;

            case DesignMode.Buildings:
                // 16m x 12m x 16m architectural 4m-bay reference envelope + 4.0m story elevation rails
                AddWireBox(data, new Vec3(0, 6.0, 0), new Vec3(16.0, 12.0, 16.0), 0.25f, 0.82f, 1.0f, 0.40f);
                for (double sy = 4.0; sy <= 12.0; sy += 4.0)
                {
                    data.Lines.Add(new OverlayLine(new Vec3(-8, sy, -8), new Vec3(8, sy, -8), 0.35f, 0.92f, 0.70f, 0.45f));
                    data.Lines.Add(new OverlayLine(new Vec3(-8, sy,  8), new Vec3(8, sy,  8), 0.35f, 0.92f, 0.70f, 0.45f));
                }
                // Standing 1.8m human scale figure + 2.4m standard doorway frame right beside entrance!
                AddHumanMannequinOverlay(data, new Vec3(-1.4, 0, 9.2), 1.0, 0.95f, 0.82f, 0.30f);
                AddWireBox(data, new Vec3(0, 1.2, 8.0), new Vec3(1.6, 2.4, 0.25), 0.45f, 0.95f, 0.55f, 0.85f);
                // Vertical story elevation ruler (0..16m in 4m story ticks)
                AddAxisTickLine(data, new Vec3(-9.5, 0, 8.0), new Vec3(-9.5, 16.0, 8.0), 4.0, 0.4f, 0.9f, 0.7f);
                break;
        }
        return data;
    }

    private static void AddHumanMannequinOverlay(ReferenceOverlayData d, Vec3 origin, double s, float r, float g, float b)
    {
        void Part(double x, double y, double z, double sx, double sy, double sz)
        {
            var c = origin + new Vec3(x * s, y * s, z * s);
            var size = new Vec3(sx * s, sy * s, sz * s);
            d.GhostBoxes.Add(new OverlayBox(c, size, Vec3.Zero, r, g, b, 0.24f));
            AddWireBox(d, c, size, r, g, b, 0.70f);
        }

        // Standard 1.80m human proportions (feet at Y=0, crown at Y=1.80)
        Part(0, 1.68, 0, 0.17, 0.23, 0.20);        // Head
        Part(0, 1.52, 0, 0.10, 0.09, 0.10);        // Neck
        Part(0, 1.24, 0, 0.38, 0.46, 0.22);        // Torso / Chest
        Part(0, 0.94, 0, 0.34, 0.16, 0.20);        // Pelvis
        // Arms (slightly relaxed A-pose)
        Part(-0.26, 1.28, 0, 0.10, 0.32, 0.10);    // Left upper arm
        Part( 0.26, 1.28, 0, 0.10, 0.32, 0.10);    // Right upper arm
        Part(-0.28, 0.97, 0.02, 0.09, 0.28, 0.09); // Left forearm
        Part( 0.28, 0.97, 0.02, 0.09, 0.28, 0.09); // Right forearm
        Part(-0.29, 0.78, 0.03, 0.08, 0.12, 0.06); // Left hand
        Part( 0.29, 0.78, 0.03, 0.08, 0.12, 0.06); // Right hand
        // Legs & Feet
        Part(-0.11, 0.66, 0, 0.14, 0.42, 0.15);    // Left thigh
        Part( 0.11, 0.66, 0, 0.14, 0.42, 0.15);    // Right thigh
        Part(-0.11, 0.26, 0, 0.11, 0.38, 0.12);    // Left shin
        Part( 0.11, 0.26, 0, 0.11, 0.38, 0.12);    // Right shin
        Part(-0.11, 0.04, 0.05, 0.11, 0.08, 0.24); // Left foot
        Part( 0.11, 0.04, 0.05, 0.11, 0.08, 0.24); // Right foot
    }

    private static void AddSeatedPilotOverlay(ReferenceOverlayData d, Vec3 seatOrigin, float r, float g, float b)
    {
        void Part(double x, double y, double z, double sx, double sy, double sz)
        {
            var c = seatOrigin + new Vec3(x, y, z);
            var size = new Vec3(sx, sy, sz);
            d.GhostBoxes.Add(new OverlayBox(c, size, Vec3.Zero, r, g, b, 0.28f));
            AddWireBox(d, c, size, r, g, b, 0.80f);
        }
        Part(0, 0.76, -0.08, 0.22, 0.25, 0.24); // Helmeted head
        Part(0, 0.36, -0.05, 0.44, 0.54, 0.24); // Torso
        Part(0, 0.05, 0.25, 0.40, 0.16, 0.48);  // Thighs forward
        Part(0, -0.18, 0.56, 0.34, 0.40, 0.16); // Lower legs to pedals
    }

    private static void AddMechSkeletonOverlay(ReferenceOverlayData d)
    {
        const float r = 0.25f, g = 0.88f, b = 1.0f;
        // Torso & pelvis guide boxes
        d.GhostBoxes.Add(new OverlayBox(new Vec3(0, 7.6, 0.2), new Vec3(3.4, 3.0, 3.2), Vec3.Zero, r, g, b, 0.14f));
        AddWireBox(d, new Vec3(0, 7.6, 0.2), new Vec3(3.4, 3.0, 3.2), r, g, b, 0.65f);
        AddWireBox(d, new Vec3(0, 5.4, 0), new Vec3(2.4, 1.0, 2.0), r, g, b, 0.65f);

        // Digitigrade skeletal leg stick-lines + joint markers
        foreach (double side in new[] { -1.0, 1.0 })
        {
            Vec3 hip = new(side * 1.5, 5.2, 0.0);
            Vec3 knee = new(side * 1.65, 3.3, 0.9);
            Vec3 ankle = new(side * 1.65, 1.4, -0.5);
            Vec3 foot = new(side * 1.65, 0.3, 0.2);

            d.Lines.Add(new OverlayLine(new Vec3(0, 5.4, 0), hip, r, g, b, 0.85f));
            d.Lines.Add(new OverlayLine(hip, knee, r, g, b, 0.90f));
            d.Lines.Add(new OverlayLine(knee, ankle, r, g, b, 0.90f));
            d.Lines.Add(new OverlayLine(ankle, foot, r, g, b, 0.90f));
            AddWireBox(d, foot, new Vec3(1.2, 0.6, 2.2), r, g, b, 0.65f);

            // Shoulder + arm hardpoint guide
            Vec3 shoulder = new(side * 2.3, 8.2, 0.0);
            Vec3 elbow = new(side * 2.5, 6.2, -0.2);
            Vec3 weapon = new(side * 2.5, 5.8, 2.2);
            d.Lines.Add(new OverlayLine(new Vec3(0, 8.2, 0), shoulder, r, g, b, 0.75f));
            d.Lines.Add(new OverlayLine(shoulder, elbow, r, g, b, 0.75f));
            d.Lines.Add(new OverlayLine(elbow, weapon, 0.95f, 0.72f, 0.25f, 0.80f));
        }
    }

    private static void AddAxisTickLine(ReferenceOverlayData d, Vec3 a, Vec3 b, double tickStep, float r, float g, float bl)
    {
        d.Lines.Add(new OverlayLine(a, b, r, g, bl, 0.75f));
        double len = Vec3.Distance(a, b);
        Vec3 dir = (b - a).Normalized();
        for (double dist = 0; dist <= len + 1e-6; dist += tickStep)
        {
            Vec3 p = a + dir * dist;
            d.Lines.Add(new OverlayLine(p - Vec3.UnitX * 0.12, p + Vec3.UnitX * 0.12, r, g, bl, 0.75f));
        }
    }

    private static void AddWireBox(ReferenceOverlayData d, Vec3 center, Vec3 size, float r, float g, float b, float a)
    {
        double hx = size.X * 0.5, hy = size.Y * 0.5, hz = size.Z * 0.5;
        Vec3[] v =
        [
            center + new Vec3(-hx, -hy,  hz),
            center + new Vec3( hx, -hy,  hz),
            center + new Vec3( hx,  hy,  hz),
            center + new Vec3(-hx,  hy,  hz),
            center + new Vec3(-hx, -hy, -hz),
            center + new Vec3( hx, -hy, -hz),
            center + new Vec3( hx,  hy, -hz),
            center + new Vec3(-hx,  hy, -hz),
        ];
        int[,] e = { {0,1},{1,2},{2,3},{3,0},{4,5},{5,6},{6,7},{7,4},{0,4},{1,5},{2,6},{3,7} };
        for (int i = 0; i < 12; i++)
            d.Lines.Add(new OverlayLine(v[e[i, 0]], v[e[i, 1]], r, g, b, a));
    }
}

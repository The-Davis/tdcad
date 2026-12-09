using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record Arrow4RackBuildReport(
    string UpperRackPath,
    string LowerRackPath,
    string UpperRackOpenPath,
    string LowerRackOpenPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int ElementsPerTube,
    int FrontDoorElements,
    int RearDoorElements);

/// <summary>
/// Builds high-resolution, muddy-camouflage &amp; dark-gray armored modular launcher tubes for the
/// <b>Arrow IV Assault Vehicle</b>:
/// <list type="bullet">
///   <item><c>Arrow-IVRack_Modernized.tdcad</c> — Upper tier launcher tube (front &amp; rear armored blast doors hinged at TOP, swinging UPWARD).</item>
///   <item><c>Arrow-IVLRack_Modernized.tdcad</c> — Lower tier launcher tube (front &amp; rear armored blast doors hinged at BOTTOM, swinging DOWNWARD).</item>
///   <item><c>Arrow-IVRack_Open.tdcad</c> &amp; <c>Arrow-IVLRack_Open.tdcad</c> — Firing-ready open-door variants exposing the hollow circular launch bore and loaded crimson-nosed <c>ArrowIV_Missile_Stowed.tdcad</c>.</item>
/// </list>
/// Each tube is instanced 4× side-by-side in <c>Arrow-IVTank.tdcad</c> (4 rockets in the upper rack + 4 rockets in the lower rack = 8 loaded Arrow IV missiles).
/// </summary>
public static class Arrow4RackBuilder
{
    public const string UpperRackFileName     = "Arrow-IVRack_Modernized.tdcad";
    public const string LowerRackFileName     = "Arrow-IVLRack_Modernized.tdcad";
    public const string UpperRackOpenFileName = "Arrow-IVRack_Open.tdcad";
    public const string LowerRackOpenFileName = "Arrow-IVLRack_Open.tdcad";

    // Exact tube envelope matching original Arrow-IVRack.tdcad / Arrow-IVLRack.tdcad (1.125 W x 1.05 H x 6.90 L)
    public const double HalfW    =  0.556;  // 1.112 m wide -> crisp 1.3 cm seam between adjacent 1.125 m spaced cells!
    public const double YBottom  = -0.750;
    public const double YTop     =  0.300;
    public const double BoreY    = -0.225;  // Dead-center of [-0.750 .. +0.300]
    public const double BoreR    =  0.405;  // Fits ArrowIV_Missile_Stowed (body R=0.31, folded fins R<=0.37) cleanly!
    public const double ZRear    = -3.900;
    public const double ZFront   =  2.920;

    // Exact seated missile placement inside the hollow launch canister (6.70 m rocket spans Z = -3.87 .. +2.83 m!)
    public static readonly Vec3 LoadedMissileLocalPos = new(0.0, BoreY, -0.420);

    public static Arrow4RackBuildReport BuildStandaloneRacks(string arrow4ModelDir, bool updateRootTank = true)
    {
        Directory.CreateDirectory(arrow4ModelDir);
        string texDir = Path.Combine(arrow4ModelDir, "textures");

        // Ensure the loaded stowed Arrow IV missile exists so REF ArrowIV_Missile_Stowed.tdcad always resolves!
        if (!File.Exists(Path.Combine(arrow4ModelDir, Arrow4MissileBuilder.StowedFileName)))
            Arrow4MissileBuilder.BuildStandaloneMissiles(arrow4ModelDir);

        int newTex = IndustrialTextureGenerator.GenerateArrow4RackTextures(texDir);

        string upperPath     = Path.Combine(arrow4ModelDir, UpperRackFileName);
        string lowerPath     = Path.Combine(arrow4ModelDir, LowerRackFileName);
        string upperOpenPath = Path.Combine(arrow4ModelDir, UpperRackOpenFileName);
        string lowerOpenPath = Path.Combine(arrow4ModelDir, LowerRackOpenFileName);

        var (uSrc, totalEls, fDoorEls, rDoorEls) = BuildRackTubeTdcad(isUpperTier: true,  doorsOpen: false);
        var (lSrc, _, _, _)                      = BuildRackTubeTdcad(isUpperTier: false, doorsOpen: false);
        var (uOpenSrc, _, _, _)                  = BuildRackTubeTdcad(isUpperTier: true,  doorsOpen: true);
        var (lOpenSrc, _, _, _)                  = BuildRackTubeTdcad(isUpperTier: false, doorsOpen: true);

        File.WriteAllText(upperPath, uSrc, Encoding.UTF8);
        File.WriteAllText(lowerPath, lSrc, Encoding.UTF8);
        File.WriteAllText(upperOpenPath, uOpenSrc, Encoding.UTF8);
        File.WriteAllText(lowerOpenPath, lOpenSrc, Encoding.UTF8);

        if (updateRootTank)
            UpdateRootTankAssembly(Path.Combine(arrow4ModelDir, "Arrow-IVTank.tdcad"));

        return new Arrow4RackBuildReport(
            upperPath, lowerPath, upperOpenPath, lowerOpenPath,
            texDir, newTex, totalEls, fDoorEls, rDoorEls);
    }

    /// <summary>
    /// Updates <c>Arrow-IVTank.tdcad</c> to reference the modernized upper &amp; lower racks (each containing
    /// a loaded <c>ArrowIV_Missile_Stowed.tdcad</c> = 4 rockets per tier, 8 total) and strips the obsolete
    /// loose red LEGO cone (<c>ld_rgb_7b2e2f</c>) that previously poked out of the top-left tube.
    /// </summary>
    private static void UpdateRootTankAssembly(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);
        foreach (string raw in lines)
        {
            // Remove obsolete loose red LEGO missile cone faces (replaced by the 8 real Arrow IV missiles inside the tubes!)
            if (raw.Contains("ld_rgb_7b2e2f", StringComparison.OrdinalIgnoreCase))
                continue;

            string line = raw
                .Replace("REF Arrow-IVRack.tdcad ", $"REF {UpperRackFileName} ", StringComparison.OrdinalIgnoreCase)
                .Replace("REF Arrow-IVLRack.tdcad ", $"REF {LowerRackFileName} ", StringComparison.OrdinalIgnoreCase);
            outLines.Add(line);
        }
        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int FrontDoorElements, int RearDoorElements) BuildRackTubeTdcad(
        bool isUpperTier, bool doorsOpen)
    {
        string tierTag = isUpperTier ? "UPPER TIER (TOP-HINGED DOORS)" : "LOWER TIER (BOTTOM-HINGED DOORS)";
        string layerHull  = isUpperTier ? "arrow4_rack_upper" : "arrow4_rack_lower";
        string layerDoors = "arrow4_rack_doors";
        string layerMsl   = "arrow4_loaded_missile";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Muddy Field Camouflage + Dark Charcoal-Gray Armored Launcher PBR Palette!
        AddMat("ar_camo_muddy",  new Color4(0.96f, 0.96f, 0.94f, 1f), 0.62f, 0.28f, 0f, "textures/arrow4_camo_muddy_olive.png");
        AddMat("ar_dark_armor",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.50f, 0.56f, 0f, "textures/arrow4_camo_dark_armor.png");
        AddMat("ar_blast_door",  new Color4(0.98f, 0.98f, 0.98f, 1f), 0.48f, 0.58f, 0f, "textures/arrow4_blast_door.png");
        AddMat("ar_louver",      new Color4(0.96f, 0.96f, 0.98f, 1f), 0.46f, 0.68f, 0f, "textures/arrow4_launcher_louver.png");

        // Structural Steel, Hydraulics, Bore Liner & Status Accents
        AddMat("ar_steel",       new Color4(0.38f, 0.40f, 0.43f, 1f), 0.34f, 0.86f);
        AddMat("ar_bore_dark",   new Color4(0.11f, 0.12f, 0.13f, 1f), 0.88f, 0.35f);
        AddMat("ar_bronze",      new Color4(0.58f, 0.42f, 0.25f, 1f), 0.30f, 0.86f);
        AddMat("ar_chrome",      new Color4(0.80f, 0.84f, 0.88f, 1f), 0.14f, 0.96f);
        AddMat("ar_crimson",     new Color4(0.68f, 0.14f, 0.13f, 1f), 0.40f, 0.28f);
        AddMat("ar_status_red",  new Color4(1.00f, 0.22f, 0.16f, 1f), 0.14f, 0.10f, 2.8f);
        AddMat("ar_status_amb",  new Color4(1.00f, 0.72f, 0.18f, 1f), 0.14f, 0.10f, 2.4f);

        foreach (string l in new[] { layerHull, layerDoors, layerMsl })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, frontDoorEls = 0, rearDoorEls = 0;

        void AddRoot(GeometryElement el, string? layer = null)
        {
            el.Layer = layer ?? layerHull;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SUBMODEL: SOLID ARMORED FRONT BLAST DOOR (#arrow4_front_door)
        //    Hinge pivot at (0,0,0); hangs DOWN (y in [-1.00..0]) for Upper Tier,
        //    or stands UP (y in [0..+1.00]) for Lower Tier!
        // =====================================================================
        double doorW = 1.03;
        double doorH = 0.99;
        double doorThick = 0.055;
        double ySign = isUpperTier ? -1.0 : 1.0; // Direction from hinge line to door center!
        double yMid  = ySign * (doorH * 0.5);

        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_front_door" } });
        void AddFrontDoor(GeometryElement el)
        {
            el.Layer = layerDoors;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_front_door" });
            frontDoorEls++;
        }

        // Main solid stamped armored blast door core slab
        AddFrontDoor(new BoxElement { Material = "ar_dark_armor", Position = new Vec3(0, yMid, doorThick * 0.5), Size = new Vec3(doorW, doorH, doorThick) });
        // Textured front armor face (`arrow4_blast_door.png` with crimson warhead-ready center reticle & hazard lip!)
        AddFrontDoor(new QuadElement
        {
            Material = "ar_blast_door",
            P1 = new Vec3(-doorW * 0.49, yMid - doorH * 0.49, doorThick + 0.004),
            P2 = new Vec3( doorW * 0.49, yMid - doorH * 0.49, doorThick + 0.004),
            P3 = new Vec3( doorW * 0.49, yMid + doorH * 0.49, doorThick + 0.004),
            P4 = new Vec3(-doorW * 0.49, yMid + doorH * 0.49, doorThick + 0.004),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });
        // Iconic 3D Raised Stamped Diagonal X-Brace Ribs (straight from the Matt Plog technical drawing!)
        foreach (double diagDeg in new[] { 44.0, -44.0 })
        {
            AddFrontDoor(new BoxElement
            {
                Material = "ar_dark_armor",
                Position = new Vec3(0, yMid, doorThick + 0.016),
                Size = new Vec3(1.06, 0.078, 0.026),
                RotationDeg = new Vec3(0, 0, diagDeg)
            });
        }
        // Raised Perimeter Blast-Armor Frame Rails (top, bottom, left, right)
        AddFrontDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(0, yMid + doorH * 0.46, doorThick + 0.014), Size = new Vec3(doorW, 0.068, 0.024) });
        AddFrontDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(0, yMid - doorH * 0.46, doorThick + 0.014), Size = new Vec3(doorW, 0.068, 0.024) });
        AddFrontDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(-doorW * 0.465, yMid, doorThick + 0.014), Size = new Vec3(0.068, doorH, 0.024) });
        AddFrontDoor(new BoxElement { Material = "ar_steel", Position = new Vec3( doorW * 0.465, yMid, doorThick + 0.014), Size = new Vec3(0.068, doorH, 0.024) });
        // Centered Armored Crimson Warhead-Status Boss Collar (subtle 3D nod to the red cone right behind!)
        AddFrontDoor(new CylElement { Material = "ar_steel",   Position = new Vec3(0, yMid, doorThick + 0.026), Radius = 0.165, Length = 0.024, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        AddFrontDoor(new CylElement { Material = "ar_crimson", Position = new Vec3(0, yMid, doorThick + 0.036), Radius = 0.118, Length = 0.016, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        // Inner blast-seal circular baffle ring on the back face of the door (visible when door swings open!)
        AddFrontDoor(new CylElement { Material = "ar_bore_dark", Position = new Vec3(0, yMid, -0.010), Radius = 0.375, Length = 0.022, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        // Heavy Cylindrical Forged Titanium Hinge Knuckles & Bronze Hinge Pin along Y = 0!
        foreach (double hx in new[] { -0.34, 0.34 })
        {
            AddFrontDoor(new CylElement { Material = "ar_steel",  Position = new Vec3(hx, 0, 0.015), Radius = 0.042, Length = 0.18, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            AddFrontDoor(new CylElement { Material = "ar_bronze", Position = new Vec3(hx, 0, 0.015), Radius = 0.048, Length = 0.04, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        }
        // Hydraulic opener clevis & lock latch opposite the hinge edge
        AddFrontDoor(new BoxElement { Material = "ar_bronze",     Position = new Vec3(0, ySign * (doorH - 0.05), doorThick + 0.024), Size = new Vec3(0.18, 0.055, 0.032) });
        AddFrontDoor(new BoxElement { Material = "ar_status_red", Position = new Vec3(0.36, yMid + 0.36, doorThick + 0.026), Size = new Vec3(0.065, 0.035, 0.016) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 2. ARTICULATED SUBMODEL: REAR BACKBLAST EXHAUST DOOR (#arrow4_rear_door)
        //    Opens on rocket launch to vent the Arrow IV booster exhaust cleanly!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_rear_door" } });
        void AddRearDoor(GeometryElement el)
        {
            el.Layer = layerDoors;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_rear_door" });
            rearDoorEls++;
        }

        AddRearDoor(new BoxElement { Material = "ar_dark_armor", Position = new Vec3(0, yMid, -doorThick * 0.5), Size = new Vec3(doorW, doorH, doorThick) });
        // Back face diagonal X-brace blast reinforcement ribs (matching the Matt Plog rear door!)
        foreach (double diagDeg in new[] { 44.0, -44.0 })
        {
            AddRearDoor(new BoxElement
            {
                Material = "ar_steel",
                Position = new Vec3(0, yMid, -doorThick - 0.014),
                Size = new Vec3(1.04, 0.072, 0.024),
                RotationDeg = new Vec3(0, 0, diagDeg)
            });
        }
        // Perimeter blast frame & recessed exhaust deflector baffle on inner side
        AddRearDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(0, yMid + doorH * 0.46, -doorThick - 0.012), Size = new Vec3(doorW, 0.065, 0.022) });
        AddRearDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(0, yMid - doorH * 0.46, -doorThick - 0.012), Size = new Vec3(doorW, 0.065, 0.022) });
        AddRearDoor(new BoxElement { Material = "ar_steel", Position = new Vec3(-doorW * 0.465, yMid, -doorThick - 0.012), Size = new Vec3(0.065, doorH, 0.022) });
        AddRearDoor(new BoxElement { Material = "ar_steel", Position = new Vec3( doorW * 0.465, yMid, -doorThick - 0.012), Size = new Vec3(0.065, doorH, 0.022) });
        // Center circular exhaust pressure relief vent grille
        AddRearDoor(new CylElement { Material = "ar_bore_dark", Position = new Vec3(0, yMid, -doorThick - 0.016), Radius = 0.20, Length = 0.024, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        AddRearDoor(new CylElement { Material = "ar_bronze",    Position = new Vec3(0, yMid, -doorThick - 0.022), Radius = 0.14, Length = 0.018, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        // Heavy rear hinge knuckles along Y = 0
        foreach (double hx in new[] { -0.34, 0.34 })
        {
            AddRearDoor(new CylElement { Material = "ar_steel",  Position = new Vec3(hx, 0, -0.015), Radius = 0.042, Length = 0.18, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            AddRearDoor(new CylElement { Material = "ar_bronze", Position = new Vec3(hx, 0, -0.015), Radius = 0.048, Length = 0.04, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        }
        AddRearDoor(new BoxElement { Material = "ar_status_amb", Position = new Vec3(-0.36, yMid + 0.36, -doorThick - 0.022), Size = new Vec3(0.070, 0.032, 0.016) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate articulated Front & Rear doors with exact Matt Plog open/closed rotation!
        // Upper tier front opens upright (-168 deg), rear flips up (+142 deg); Lower tier flips down (+132 / -125 deg)!
        double hingeY = isUpperTier ? (YTop - 0.015) : (YBottom + 0.015);
        double frontOpenDeg = doorsOpen ? (isUpperTier ? -168.0 :  132.0) : 0.0;
        double rearOpenDeg  = doorsOpen ? (isUpperTier ?  142.0 : -125.0) : 0.0;

        AddRoot(new RefElement
        {
            Target = "#arrow4_front_door",
            Position = new Vec3(0, hingeY, ZFront + 0.010),
            RotationDeg = new Vec3(frontOpenDeg, 0, 0)
        }, layerDoors);
        AddRoot(new RefElement
        {
            Target = "#arrow4_rear_door",
            Position = new Vec3(0, hingeY, ZRear - 0.010),
            RotationDeg = new Vec3(rearOpenDeg, 0, 0)
        }, layerDoors);

        // =====================================================================
        // 3. LOADED ARROW IV ROCKET INSTANCE (1 per tube -> 4 per rack tier, 8 total!)
        // =====================================================================
        AddRoot(new RefElement
        {
            Target = Arrow4MissileBuilder.StowedFileName,
            Position = LoadedMissileLocalPos,
            RotationDeg = Vec3.Zero
        }, layerMsl);

        // =====================================================================
        // 4. HOLLOW 3-ZONE ARMORED LAUNCHER TUBE HOUSING (MUDDY CAMO + DARK GRAY CAPS)
        //    Front Cap (Z=+2.10..+2.92) | Main Camo Hull (Z=-2.92..+2.10) | Aft Shroud (Z=-3.90..-2.92)
        // =====================================================================
        // Outer chamfered rectangular shell belts (exact 1.112 m x 1.050 m profile!)
        EmitChamferedTubeShell(el => AddRoot(el), "ar_dark_armor", z0:  2.10, z1:  2.92, hw: HalfW, yBot: YBottom, yTop: YTop, cham: 0.055, uvScale: 0.45);
        EmitChamferedTubeShell(el => AddRoot(el), "ar_camo_muddy", z0: -2.92, z1:  2.10, hw: HalfW, yBot: YBottom, yTop: YTop, cham: 0.048, uvScale: 0.42);
        EmitChamferedTubeShell(el => AddRoot(el), "ar_dark_armor", z0: -3.90, z1: -2.92, hw: HalfW, yBot: YBottom, yTop: YTop, cham: 0.055, uvScale: 0.45);

        // True Hollow Bulkhead End-Faces with 20-Sided Circular Bore Cutout (R = 0.405 m) at BOTH Front & Rear!
        EmitHollowBoreBulkhead(el => AddRoot(el), "ar_dark_armor", z: ZFront, hw: HalfW, yBot: YBottom, yTop: YTop, cham: 0.055, boreY: BoreY, boreR: BoreR, faceForward: true);
        EmitHollowBoreBulkhead(el => AddRoot(el), "ar_dark_armor", z: ZRear,  hw: HalfW, yBot: YBottom, yTop: YTop, cham: 0.055, boreY: BoreY, boreR: BoreR, faceForward: false);

        // Full-Length Hollow Dark Cylindrical Launch Canister Bore Liner + 4 Internal Launch Guide Rails!
        EmitInnerBoreCylinder(el => AddRoot(el), "ar_bore_dark", z0: ZRear, z1: ZFront, boreY: BoreY, boreR: BoreR, segs: 20);
        // Machined Front & Rear Muzzle Blast Collar Rings inside the bore mouth
        foreach (double cz in new[] { ZFront - 0.06, ZRear + 0.06 })
            EmitInnerBoreCylinder(el => AddRoot(el), "ar_steel", z0: cz - 0.06, z1: cz + 0.06, boreY: BoreY, boreR: BoreR - 0.008, segs: 20);
        // 4 Internal Forged Steel Launch-Tube Guide Rails (at 0/90/180/270 deg — aligns with missile bronze shoes!)
        foreach (double rDeg in new[] { 0.0, 90.0, 180.0, 270.0 })
        {
            double rr = rDeg * System.Math.PI / 180.0;
            AddRoot(new BoxElement
            {
                Material = "ar_steel",
                Position = new Vec3(System.Math.Cos(rr) * (BoreR - 0.028), BoreY + System.Math.Sin(rr) * (BoreR - 0.028), (ZRear + ZFront) * 0.5),
                Size = new Vec3(0.044, 0.056, 6.64),
                RotationDeg = new Vec3(0, 0, rDeg)
            });
        }

        // =====================================================================
        // 5. INDUSTRIAL GREEBLING: HORIZONTAL SIDE STRAKES, RECESSED COOLING LOUVERS,
        //    INTER-ZONE ARMOR RIBS, DOOR ACTUATORS, DORSAL VENTS & HOIST SHACKLES!
        // =====================================================================
        // Raised Dark-Gray Armor Reinforcement Collars at the Front & Rear Zone Seams (Z = +2.10 & -2.92 m!)
        foreach (double jz in new[] { 2.10, -2.92 })
        {
            AddRoot(new BoxElement { Material = "ar_steel", Position = new Vec3(0, YTop + 0.012, jz), Size = new Vec3(HalfW * 1.94, 0.036, 0.14) });
            AddRoot(new BoxElement { Material = "ar_steel", Position = new Vec3(0, YBottom - 0.012, jz), Size = new Vec3(HalfW * 1.94, 0.036, 0.14) });
            foreach (double sx in new[] { -1.0, 1.0 })
                AddRoot(new BoxElement { Material = "ar_steel", Position = new Vec3(sx * (HalfW + 0.004), BoreY, jz), Size = new Vec3(0.022, 0.96, 0.14) });
        }

        // Iconic Horizontal Armored Side Strakes & Recessed Cooling Louver Banks on BOTH Outer Flanks!
        // (Directly emphasizes both the original side grille tiles AND the Matt Plog technical drawing!)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            double fx = sx * (HalfW + 0.004);
            // Recessed louvered thermal vent strip along mid-body (Z = -2.45 .. +1.65 m)
            AddRoot(new QuadElement
            {
                Material = "ar_louver",
                P1 = new Vec3(fx, BoreY - 0.24, -2.45),
                P2 = new Vec3(fx, BoreY - 0.24,  1.65),
                P3 = new Vec3(fx, BoreY + 0.24,  1.65),
                P4 = new Vec3(fx, BoreY + 0.24, -2.45),
                HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(3.5, 0), Uv3 = new(3.5, 1.0), Uv4 = new(0, 1.0)
            });
            // 3 Heavy Horizontal Armored Protection Strake Ribs framing the side louvers (Matt Plog signature!)
            foreach (double sy in new[] { BoreY - 0.26, BoreY, BoreY + 0.26 })
            {
                AddRoot(new BoxElement
                {
                    Material = "ar_camo_muddy",
                    Position = new Vec3(sx * (HalfW + 0.005), sy, -0.40),
                    Size = new Vec3(0.016, 0.056, 4.32)
                });
            }
            // Aft dark-gray end-cap side inspection hatch & stencil panel
            AddRoot(new BoxElement { Material = "ar_steel", Position = new Vec3(sx * (HalfW + 0.004), BoreY, -3.40), Size = new Vec3(0.016, 0.42, 0.56) });
            AddRoot(new BoxElement { Material = "ar_bronze", Position = new Vec3(sx * (HalfW + 0.006), BoreY + 0.28, 2.52), Size = new Vec3(0.016, 0.08, 0.34) });
        }

        // Top Deck Industrial Greebling (Dorsal Cooling Louver Bays, Armor Spine Channels & Hoist Shackles!)
        // Aft dorsal backblast relief louver bay (matches the slatted rear deck in the technical drawing!)
        AddRoot(new QuadElement
        {
            Material = "ar_louver",
            P1 = new Vec3(-0.38, YTop + 0.006, -3.76),
            P2 = new Vec3(-0.38, YTop + 0.006, -3.02),
            P3 = new Vec3( 0.38, YTop + 0.006, -3.02),
            P4 = new Vec3( 0.38, YTop + 0.006, -3.76),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(0, 1.4), Uv3 = new(1.0, 1.4), Uv4 = new(1.0, 0)
        });
        // Mid-body narrow dorsal recessed vent spine so muddy camouflage dominates the broad top roof armor!
        AddRoot(new QuadElement
        {
            Material = "ar_louver",
            P1 = new Vec3(-0.11, YTop + 0.006, -2.55),
            P2 = new Vec3(-0.11, YTop + 0.006,  1.75),
            P3 = new Vec3( 0.11, YTop + 0.006,  1.75),
            P4 = new Vec3( 0.11, YTop + 0.006, -2.55),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(0, 3.8), Uv3 = new(1.0, 3.8), Uv4 = new(1.0, 0)
        });
        foreach (double rx in new[] { -0.44, 0.44 })
        {
            AddRoot(new BoxElement { Material = "ar_dark_armor", Position = new Vec3(rx, YTop + 0.012, -0.40), Size = new Vec3(0.065, 0.024, 4.70) });
            // Forged bronze crane hoist lifting shackles near front & rear caps (for resupply crane loading!)
            foreach (double hz in new[] { 2.45, -3.35 })
                AddRoot(new BoxElement { Material = "ar_bronze", Position = new Vec3(rx * 0.85, YTop + 0.034, hz), Size = new Vec3(0.06, 0.055, 0.14) });
        }

        // Ventral Structural Inter-Tier Cradle Rails & Lock Clamps (bridges cleanly between Upper & Lower tiers!)
        foreach (double vx in new[] { -0.40, 0.40 })
        {
            AddRoot(new BoxElement { Material = "ar_steel", Position = new Vec3(vx, YBottom - 0.025, -0.45), Size = new Vec3(0.14, 0.05, 6.20) });
            foreach (double vz in new[] { -2.80, -0.50, 1.80 })
                AddRoot(new BoxElement { Material = "ar_bronze", Position = new Vec3(vx, YBottom - 0.048, vz), Size = new Vec3(0.16, 0.04, 0.24) });
        }

        // Hydraulic Door-Opener Actuator Cylinders mounted right behind the Front & Rear Hinge Edges!
        double actY = isUpperTier ? (YTop + 0.034) : (YBottom - 0.034);
        foreach (double az in new[] { ZFront - 0.24, ZRear + 0.24 })
        {
            AddRoot(new CylElement { Material = "ar_steel",  Position = new Vec3(0, actY, az), Radius = 0.036, Length = 0.34, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "ar_chrome", Position = new Vec3(0, actY, az + (az > 0 ? 0.16 : -0.16)), Radius = 0.018, Length = 0.18, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        // =====================================================================
        // 6. RIGGING MARKERS FOR FILM STUDIO LAUNCH SEQUENCES!
        // =====================================================================
        AddRoot(new PtElement { Name = "front_door_hinge", Position = new Vec3(0, hingeY, ZFront + 0.010) }, layerDoors);
        AddRoot(new PtElement { Name = "rear_door_hinge",  Position = new Vec3(0, hingeY, ZRear - 0.010) }, layerDoors);
        AddRoot(new PtElement { Name = "launch_muzzle",    Position = new Vec3(0, BoreY, ZFront + 0.10) }, layerMsl);
        AddRoot(new PtElement { Name = "backblast_exit",   Position = new Vec3(0, BoreY, ZRear - 0.10) }, layerMsl);

        string openTag = doorsOpen ? "DOORS OPEN (FIRING READY)" : "DOORS CLOSED (ARMORED TRANSIT)";
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# ARROW IV ASSAULT VEHICLE — MODERNIZED LAUNCHER TUBE ({tierTag} | {openTag})");
        sb.AppendLine("# Muddy Field Camouflage + Dark-Gray Armor End Caps, Hollow 0.81 m Canister Bore,");
        sb.AppendLine("# Articulated X-Braced Front/Rear Blast Doors & Loaded ArrowIV_Missile_Stowed.tdcad");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, frontDoorEls, rearDoorEls);
    }

    private static Vec3[] BuildChamferedRectRing(double z, double hw, double yBot, double yTop, double cham) =>
    [
        new(-hw + cham, yTop,        z),
        new( hw - cham, yTop,        z),
        new( hw,        yTop - cham, z),
        new( hw,        yBot + cham, z),
        new( hw - cham, yBot,        z),
        new(-hw + cham, yBot,        z),
        new(-hw,        yBot + cham, z),
        new(-hw,        yTop - cham, z)
    ];

    private static void EmitChamferedTubeShell(
        Action<GeometryElement> add, string mat,
        double z0, double z1, double hw, double yBot, double yTop, double cham, double uvScale)
    {
        var r0 = BuildChamferedRectRing(z0, hw, yBot, yTop, cham);
        var r1 = BuildChamferedRectRing(z1, hw, yBot, yTop, cham);
        double uSpan = System.Math.Abs(z1 - z0) * uvScale;
        double vAcc = 0.0;
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            double segLen = (r0[next] - r0[i]).Length * uvScale;
            add(new QuadElement
            {
                Material = mat,
                P1 = r0[i], P2 = r1[i], P3 = r1[next], P4 = r0[next],
                HasExplicitUv = true,
                Uv1 = new(0, vAcc), Uv2 = new(uSpan, vAcc), Uv3 = new(uSpan, vAcc + segLen), Uv4 = new(0, vAcc + segLen)
            });
            vAcc += segLen;
        }
    }

    /// <summary>
    /// Emits a true hollow bulkhead ring connecting the outer chamfered rectangular launcher perimeter
    /// to the inner circular launch canister bore (<c>segs = 20</c>) with zero blocking cap across the bore!
    /// </summary>
    private static void EmitHollowBoreBulkhead(
        Action<GeometryElement> add, string mat,
        double z, double hw, double yBot, double yTop, double cham,
        double boreY, double boreR, bool faceForward)
    {
        const int segs = 20;
        double halfH = (yTop - yBot) * 0.5;
        double cy = boreY;

        Vec3 OuterPoint(double ang)
        {
            double ca = System.Math.Cos(ang);
            double sa = System.Math.Sin(ang);
            double tx = System.Math.Abs(ca) > 1e-6 ? (hw / System.Math.Abs(ca)) : 1e9;
            double ty = System.Math.Abs(sa) > 1e-6 ? (halfH / System.Math.Abs(sa)) : 1e9;
            double t = System.Math.Min(tx, ty);
            double ox = ca * t;
            double oy = sa * t;
            // Apply subtle corner bevel matching BuildChamferedRectRing
            double ax = System.Math.Abs(ox), ay = System.Math.Abs(oy);
            if (ax > hw - cham && ay > halfH - cham)
            {
                double excess = (ax - (hw - cham)) + (ay - (halfH - cham)) - cham;
                if (excess > 0)
                {
                    ox -= System.Math.Sign(ox) * excess * 0.5;
                    oy -= System.Math.Sign(oy) * excess * 0.5;
                }
            }
            return new Vec3(ox, cy + oy, z);
        }

        for (int i = 0; i < segs; i++)
        {
            double a0 = i * (2.0 * System.Math.PI / segs);
            double a1 = (i + 1) * (2.0 * System.Math.PI / segs);
            Vec3 in0 = new(System.Math.Cos(a0) * boreR, cy + System.Math.Sin(a0) * boreR, z);
            Vec3 in1 = new(System.Math.Cos(a1) * boreR, cy + System.Math.Sin(a1) * boreR, z);
            Vec3 out0 = OuterPoint(a0);
            Vec3 out1 = OuterPoint(a1);

            add(faceForward
                ? new QuadElement
                {
                    Material = mat, P1 = in0, P2 = out0, P3 = out1, P4 = in1,
                    HasExplicitUv = true,
                    Uv1 = new(0.5 + in0.X / (2 * hw), 0.5 + (in0.Y - cy) / (2 * halfH)),
                    Uv2 = new(0.5 + out0.X / (2 * hw), 0.5 + (out0.Y - cy) / (2 * halfH)),
                    Uv3 = new(0.5 + out1.X / (2 * hw), 0.5 + (out1.Y - cy) / (2 * halfH)),
                    Uv4 = new(0.5 + in1.X / (2 * hw), 0.5 + (in1.Y - cy) / (2 * halfH))
                }
                : new QuadElement
                {
                    Material = mat, P1 = in0, P2 = in1, P3 = out1, P4 = out0,
                    HasExplicitUv = true,
                    Uv1 = new(0.5 + in0.X / (2 * hw), 0.5 + (in0.Y - cy) / (2 * halfH)),
                    Uv2 = new(0.5 + in1.X / (2 * hw), 0.5 + (in1.Y - cy) / (2 * halfH)),
                    Uv3 = new(0.5 + out1.X / (2 * hw), 0.5 + (out1.Y - cy) / (2 * halfH)),
                    Uv4 = new(0.5 + out0.X / (2 * hw), 0.5 + (out0.Y - cy) / (2 * halfH))
                });
        }
    }

    private static void EmitInnerBoreCylinder(
        Action<GeometryElement> add, string mat,
        double z0, double z1, double boreY, double boreR, int segs)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * (2.0 * System.Math.PI / segs);
            double a1 = (i + 1) * (2.0 * System.Math.PI / segs);
            Vec3 p00 = new(System.Math.Cos(a0) * boreR, boreY + System.Math.Sin(a0) * boreR, z0);
            Vec3 p10 = new(System.Math.Cos(a1) * boreR, boreY + System.Math.Sin(a1) * boreR, z0);
            Vec3 p11 = new(System.Math.Cos(a1) * boreR, boreY + System.Math.Sin(a1) * boreR, z1);
            Vec3 p01 = new(System.Math.Cos(a0) * boreR, boreY + System.Math.Sin(a0) * boreR, z1);
            // Inward-facing bore cylinder lining
            add(new QuadElement { Material = mat, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
        }
    }
}

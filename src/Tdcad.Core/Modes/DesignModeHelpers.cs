using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

/// <summary>
/// Proof-of-concept geometry helper generators tailored to each DesignMode.
/// Every generator produces standard, hand-editable TDCAD elements (BOX, WEDGE, CYL, QUAD, TRI, PT, LAYER).
/// </summary>
public static class DesignModeHelpers
{
    // =========================================================================
    // 1. HUMAN SCALE HELPERS (Battle Armor, Weapons, Drones)
    // =========================================================================

    /// <summary>
    /// Inserts an editable 1.80m human dummy mannequin on a cutaway layer ('ref_human') to sculpt armor around.
    /// </summary>
    public static List<TdcadElement> BuildHumanMannequinCutaway()
    {
        const string layer = "ref_human";
        const string mat = "glass_cyan";
        return
        [
            new LayerDef { Name = layer, Cutaway = true, Alpha = 0.30f },
            new BoxElement { Material = mat, Layer = layer, Position = new Vec3(0, 1.68, 0), Size = new Vec3(0.17, 0.23, 0.20) },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3(0, 1.52, 0), Radius = 0.055, Length = 0.09, Segments = 12 },
            new BoxElement { Material = mat, Layer = layer, Position = new Vec3(0, 1.24, 0), Size = new Vec3(0.38, 0.46, 0.22) },
            new BoxElement { Material = mat, Layer = layer, Position = new Vec3(0, 0.94, 0), Size = new Vec3(0.34, 0.16, 0.20) },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3(-0.26, 1.28, 0), Radius = 0.052, Length = 0.32, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3( 0.26, 1.28, 0), Radius = 0.052, Length = 0.32, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3(-0.28, 0.97, 0.02), Radius = 0.045, Length = 0.28, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3( 0.28, 0.97, 0.02), Radius = 0.045, Length = 0.28, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3(-0.11, 0.66, 0), Radius = 0.072, Length = 0.42, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3( 0.11, 0.66, 0), Radius = 0.072, Length = 0.42, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3(-0.11, 0.26, 0), Radius = 0.056, Length = 0.38, Segments = 12 },
            new CylElement { Material = mat, Layer = layer, Position = new Vec3( 0.11, 0.26, 0), Radius = 0.056, Length = 0.38, Segments = 12 },
            new BoxElement { Material = mat, Layer = layer, Position = new Vec3(-0.11, 0.04, 0.05), Size = new Vec3(0.11, 0.08, 0.24) },
            new BoxElement { Material = mat, Layer = layer, Position = new Vec3( 0.11, 0.04, 0.05), Size = new Vec3(0.11, 0.08, 0.24) }
        ];
    }

    public static List<TdcadElement> BuildBattleArmorStarter(string armorMat = "armor_white", string trimMat = "hull_dark")
    {
        return
        [
            // Chest Cuirass & Backplate
            new BoxElement { Material = armorMat, Position = new Vec3(0, 1.28, 0.13), Size = new Vec3(0.42, 0.38, 0.08) },
            new WedgeElement { Material = armorMat, Position = new Vec3(0, 1.41, 0.18), Size = new Vec3(0.36, 0.12, 0.08), RotationDeg = new Vec3(0, 0, 0) },
            new BoxElement { Material = trimMat, Position = new Vec3(0, 1.28, -0.14), Size = new Vec3(0.36, 0.40, 0.12) },
            // Symmetric Pauldrons (L + R)
            new BoxElement { Material = armorMat, Position = new Vec3(-0.31, 1.40, 0), Size = new Vec3(0.16, 0.20, 0.24), RotationDeg = new Vec3(0, 0, 18) },
            new BoxElement { Material = armorMat, Position = new Vec3( 0.31, 1.40, 0), Size = new Vec3(0.16, 0.20, 0.24), RotationDeg = new Vec3(0, 0, -18) },
            // Helmet Shell + Glowing Visor
            new BoxElement { Material = armorMat, Position = new Vec3(0, 1.70, -0.01), Size = new Vec3(0.24, 0.26, 0.26) },
            new BoxElement { Material = "glow_cyan", Position = new Vec3(0, 1.70, 0.12), Size = new Vec3(0.18, 0.07, 0.03) },
            // Symmetric Greaves (L + R)
            new BoxElement { Material = armorMat, Position = new Vec3(-0.11, 0.28, 0.03), Size = new Vec3(0.15, 0.34, 0.17) },
            new BoxElement { Material = armorMat, Position = new Vec3( 0.11, 0.28, 0.03), Size = new Vec3(0.15, 0.34, 0.17) },
            new PtElement { Name = "chest_hardpoint", Position = new Vec3(0, 1.32, 0.20) }
        ];
    }

    public static List<TdcadElement> BuildInfantryRifleBlank(string bodyMat = "hull_dark", string accentMat = "hull_gray")
    {
        return
        [
            // Ergonomic 0.86m sci-fi pulse carbine positioned at waist/ready height (Y=1.15, pointing +Z)
            new BoxElement { Material = bodyMat, Position = new Vec3(0, 1.15, 0.05), Size = new Vec3(0.055, 0.10, 0.36) },      // Receiver
            new BoxElement { Material = accentMat, Position = new Vec3(0, 1.16, 0.34), Size = new Vec3(0.048, 0.075, 0.24) },   // Shroud
            new CylElement { Material = bodyMat, Position = new Vec3(0, 1.17, 0.50), Radius = 0.014, Length = 0.22, Segments = 12, RotationDeg = new Vec3(90, 0, 0) }, // Barrel
            new BoxElement { Material = bodyMat, Position = new Vec3(0, 1.13, -0.24), Size = new Vec3(0.042, 0.11, 0.22) },     // Stock
            new BoxElement { Material = bodyMat, Position = new Vec3(0, 1.04, 0.10), Size = new Vec3(0.036, 0.14, 0.07), RotationDeg = new Vec3(12, 0, 0) }, // Mag
            new BoxElement { Material = bodyMat, Position = new Vec3(0, 1.05, -0.06), Size = new Vec3(0.036, 0.11, 0.05), RotationDeg = new Vec3(-18, 0, 0) }, // Grip
            new BoxElement { Material = accentMat, Position = new Vec3(0, 1.23, 0.08), Size = new Vec3(0.042, 0.05, 0.14) },    // Optic
            new BoxElement { Material = "glow_cyan", Position = new Vec3(0, 1.19, 0.32), Size = new Vec3(0.052, 0.015, 0.10) }, // Rail strip
            new PtElement { Name = "muzzle", Position = new Vec3(0, 1.17, 0.62) }
        ];
    }

    // =========================================================================
    // 2. VEHICLE HELPERS (Tank Treads, Wheels, Turrets)
    // =========================================================================

    /// <summary>
    /// Generates a tracked vehicle running-gear assembly (track loop, drive sprocket, idler,
    /// road wheels, and optional armored side skirts). Supports symmetric left+right pairs.
    /// </summary>
    public static List<TdcadElement> BuildTankTreadAssembly(
        double trackLength = 5.8,
        double trackHeight = 1.05,
        double trackWidth = 0.62,
        double halfTrackSpan = 1.45,
        int roadWheels = 5,
        bool symmetricPair = true,
        bool includeSkirts = true,
        string trackMat = "hull_dark",
        string armorMat = "hull_gray")
    {
        var result = new List<TdcadElement>();
        double[] sides = symmetricPair ? [-halfTrackSpan, halfTrackSpan] : [halfTrackSpan];
        int wheelCount = System.Math.Clamp(roadWheels, 2, 10);
        double wheelRad = trackHeight * 0.34;
        double sprocketRad = trackHeight * 0.38;
        double straightLen = System.Math.Max(1.0, trackLength - sprocketRad * 2.4);

        foreach (double x in sides)
        {
            // Top & bottom track runs
            result.Add(new BoxElement { Material = trackMat, Position = new Vec3(x, trackHeight - 0.07, 0), Size = new Vec3(trackWidth, 0.14, straightLen + sprocketRad * 1.4) });
            result.Add(new BoxElement { Material = trackMat, Position = new Vec3(x, 0.07, 0), Size = new Vec3(trackWidth, 0.14, straightLen) });

            // Front idler & rear drive sprocket
            double endZ = straightLen * 0.5 + sprocketRad * 0.65;
            result.Add(new CylElement { Material = armorMat, Position = new Vec3(x, trackHeight * 0.60, endZ), Radius = sprocketRad, Length = trackWidth * 0.92, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            result.Add(new CylElement { Material = armorMat, Position = new Vec3(x, trackHeight * 0.60, -endZ), Radius = sprocketRad, Length = trackWidth * 0.92, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

            // Sloped front & rear track rises
            result.Add(new WedgeElement { Material = trackMat, Position = new Vec3(x, trackHeight * 0.32, straightLen * 0.5 + sprocketRad * 0.35), Size = new Vec3(trackWidth, trackHeight * 0.55, sprocketRad * 1.3), RotationDeg = new Vec3(180, 180, 0) });
            result.Add(new WedgeElement { Material = trackMat, Position = new Vec3(x, trackHeight * 0.32, -(straightLen * 0.5 + sprocketRad * 0.35)), Size = new Vec3(trackWidth, trackHeight * 0.55, sprocketRad * 1.3), RotationDeg = new Vec3(180, 0, 0) });

            // Road wheels along bottom span
            for (int i = 0; i < wheelCount; i++)
            {
                double t = wheelCount == 1 ? 0.5 : (double)i / (wheelCount - 1);
                double z = -straightLen * 0.44 + t * (straightLen * 0.88);
                result.Add(new CylElement
                {
                    Material = armorMat,
                    Position = new Vec3(x, wheelRad + 0.10, z),
                    Radius = wheelRad,
                    Length = trackWidth * 0.85,
                    Segments = 16,
                    RotationDeg = new Vec3(0, 0, 90)
                });
            }

            // Optional side armor skirts
            if (includeSkirts)
            {
                double skirtX = x + (x >= 0 ? trackWidth * 0.56 : -trackWidth * 0.56);
                result.Add(new BoxElement
                {
                    Material = armorMat,
                    Position = new Vec3(skirtX, trackHeight * 0.78, 0),
                    Size = new Vec3(0.12, trackHeight * 0.56, trackLength * 0.96)
                });
            }
        }

        return result;
    }

    public static List<TdcadElement> BuildArmoredWheelPair(
        int axles = 3,
        double wheelRadius = 0.62,
        double wheelWidth = 0.42,
        double halfTrackSpan = 1.35,
        double wheelbase = 4.6)
    {
        var result = new List<TdcadElement>();
        int count = System.Math.Clamp(axles, 2, 6);
        for (int i = 0; i < count; i++)
        {
            double t = count == 1 ? 0.5 : (double)i / (count - 1);
            double z = -wheelbase * 0.5 + t * wheelbase;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double x = side * halfTrackSpan;
                result.Add(new CylElement { Material = "hull_dark", Position = new Vec3(x, wheelRadius, z), Radius = wheelRadius, Length = wheelWidth, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
                result.Add(new CylElement { Material = "hull_gray", Position = new Vec3(x + side * 0.04, wheelRadius, z), Radius = wheelRadius * 0.52, Length = wheelWidth * 0.95, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            }
            // Axle bar
            result.Add(new CylElement { Material = "hull_dark", Position = new Vec3(0, wheelRadius, z), Radius = wheelRadius * 0.18, Length = halfTrackSpan * 2.0, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        }
        return result;
    }

    public static List<TdcadElement> BuildTankTurret(double baseY = 1.55, string armorMat = "hull_gray", string barrelMat = "hull_dark")
    {
        return
        [
            new CylElement { Material = barrelMat, Position = new Vec3(0, baseY + 0.12, -0.1), Radius = 1.15, Length = 0.24, Segments = 20 },
            new BoxElement { Material = armorMat, Position = new Vec3(0, baseY + 0.55, -0.35), Size = new Vec3(2.2, 0.72, 2.5) },
            new WedgeElement { Material = armorMat, Position = new Vec3(0, baseY + 0.55, 1.35), Size = new Vec3(1.9, 0.72, 0.95) },
            new BoxElement { Material = barrelMat, Position = new Vec3(0, baseY + 0.58, 1.75), Size = new Vec3(0.65, 0.44, 0.45) }, // Mantlet
            new CylElement { Material = barrelMat, Position = new Vec3(0, baseY + 0.60, 3.65), Radius = 0.11, Length = 3.8, Segments = 14, RotationDeg = new Vec3(90, 0, 0) }, // Barrel
            new CylElement { Material = armorMat, Position = new Vec3(0, baseY + 0.60, 3.30), Radius = 0.17, Length = 0.65, Segments = 14, RotationDeg = new Vec3(90, 0, 0) }, // Bore evacuator
            new CylElement { Material = armorMat, Position = new Vec3(-0.48, baseY + 1.02, -0.65), Radius = 0.38, Length = 0.24, Segments = 14 }, // Cupola
            new PtElement { Name = "turret_muzzle", Position = new Vec3(0, baseY + 0.60, 5.60) }
        ];
    }

    // =========================================================================
    // 3. MECH HELPERS (Digitigrade Legs, Cockpit Torso, Missile Pods)
    // =========================================================================

    public static List<TdcadElement> BuildMechLegPair(string armorMat = "hull_gray", string frameMat = "hull_dark")
    {
        var result = new List<TdcadElement>();
        // Pelvis block + hip axle
        result.Add(new BoxElement { Material = frameMat, Position = new Vec3(0, 5.3, 0), Size = new Vec3(2.2, 0.9, 1.8) });
        result.Add(new CylElement { Material = frameMat, Position = new Vec3(0, 5.2, 0), Radius = 0.42, Length = 3.4, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

        foreach (double s in new[] { -1.0, 1.0 })
        {
            double x = s * 1.65;
            // Upper thigh (angled forward)
            result.Add(new BoxElement { Material = armorMat, Position = new Vec3(x, 4.25, 0.45), Size = new Vec3(0.95, 2.2, 1.05), RotationDeg = new Vec3(-24, 0, 0) });
            // Reverse knee actuator drum
            result.Add(new CylElement { Material = frameMat, Position = new Vec3(x, 3.3, 0.9), Radius = 0.48, Length = 1.1, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            // Lower shin (angled back to ankle)
            result.Add(new BoxElement { Material = armorMat, Position = new Vec3(x, 2.35, 0.2), Size = new Vec3(0.82, 2.4, 0.92), RotationDeg = new Vec3(34, 0, 0) });
            // Ankle drum
            result.Add(new CylElement { Material = frameMat, Position = new Vec3(x, 1.25, -0.45), Radius = 0.36, Length = 0.95, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            // Foot core + front toes + heel stabilizer
            result.Add(new BoxElement { Material = frameMat, Position = new Vec3(x, 0.45, 0.1), Size = new Vec3(1.15, 0.55, 1.35) });
            result.Add(new WedgeElement { Material = armorMat, Position = new Vec3(x - 0.32, 0.25, 1.25), Size = new Vec3(0.45, 0.50, 1.05) });
            result.Add(new WedgeElement { Material = armorMat, Position = new Vec3(x + 0.32, 0.25, 1.25), Size = new Vec3(0.45, 0.50, 1.05) });
            result.Add(new WedgeElement { Material = armorMat, Position = new Vec3(x, 0.25, -0.95), Size = new Vec3(0.65, 0.48, 0.85), RotationDeg = new Vec3(0, 180, 0) });
        }
        return result;
    }

    public static List<TdcadElement> BuildMechCockpitTorso(string armorMat = "armor_white", string frameMat = "hull_dark")
    {
        return
        [
            new CylElement { Material = frameMat, Position = new Vec3(0, 6.0, 0), Radius = 0.88, Length = 0.75, Segments = 18 }, // Waist turntable
            new BoxElement { Material = armorMat, Position = new Vec3(0, 7.6, -0.1), Size = new Vec3(3.4, 2.6, 2.8) },
            new WedgeElement { Material = armorMat, Position = new Vec3(0, 7.4, 1.9), Size = new Vec3(2.4, 2.0, 1.35) },
            new BoxElement { Material = "glass_cyan", Position = new Vec3(0, 7.95, 1.75), Size = new Vec3(1.7, 0.75, 0.95), RotationDeg = new Vec3(18, 0, 0) }, // Canopy
            new BoxElement { Material = frameMat, Position = new Vec3(0, 7.8, -1.8), Size = new Vec3(2.4, 2.0, 0.9) }, // Reactor backpack
            new PtElement { Name = "shoulder_left", Position = new Vec3(-2.1, 8.4, 0.0) },
            new PtElement { Name = "shoulder_right", Position = new Vec3( 2.1, 8.4, 0.0) }
        ];
    }

    public static List<TdcadElement> BuildMechMissilePod(Vec3 pos)
    {
        var list = new List<TdcadElement>
        {
            new BoxElement { Material = "hull_dark", Position = pos, Size = new Vec3(1.25, 1.25, 1.65) },
            new BoxElement { Material = "accent_orange", Position = pos + new Vec3(0, 0.66, 0), Size = new Vec3(1.28, 0.12, 1.45) }
        };
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iy = -1; iy <= 1; iy++)
            {
                list.Add(new CylElement
                {
                    Material = "glow_amber",
                    Position = pos + new Vec3(ix * 0.34, iy * 0.34, 0.82),
                    Radius = 0.11,
                    Length = 0.12,
                    Segments = 10,
                    RotationDeg = new Vec3(90, 0, 0)
                });
            }
        }
        return list;
    }

    // =========================================================================
    // 4. AIRCRAFT HELPERS (POC Foundation for Next PR!)
    // =========================================================================

    /// <summary>
    /// Generates a clean symmetric swept wing pair (L + R) using QUAD upper/lower skins + leading/trailing edges.
    /// </summary>
    public static List<TdcadElement> BuildSweptWingPair(
        double halfSpan = 6.5,
        double rootChord = 4.8,
        double tipChord = 1.6,
        double sweepBack = 3.2,
        double dihedralDeg = 4.0,
        double rootThickness = 0.36,
        double tipThickness = 0.12,
        double rootX = 1.15,
        double rootY = 1.45,
        double rootLeadZ = 1.8,
        string wingMat = "armor_white")
    {
        var result = new List<TdcadElement>();
        double tipY = rootY + (halfSpan - rootX) * System.Math.Tan(dihedralDeg * System.Math.PI / 180.0);
        double tipLeadZ = rootLeadZ - sweepBack;
        double rootTrailZ = rootLeadZ - rootChord;
        double tipTrailZ = tipLeadZ - tipChord;

        foreach (double s in new[] { -1.0, 1.0 })
        {
            double rx = s * rootX;
            double tx = s * halfSpan;
            double rt = rootThickness * 0.5;
            double tt = tipThickness * 0.5;

            Vec3 rLeadTop = new(rx, rootY + rt, rootLeadZ);
            Vec3 rTrailTop = new(rx, rootY + rt * 0.4, rootTrailZ);
            Vec3 tLeadTop = new(tx, tipY + tt, tipLeadZ);
            Vec3 tTrailTop = new(tx, tipY + tt * 0.4, tipTrailZ);

            Vec3 rLeadBot = new(rx, rootY - rt, rootLeadZ);
            Vec3 rTrailBot = new(rx, rootY - rt * 0.4, rootTrailZ);
            Vec3 tLeadBot = new(tx, tipY - tt, tipLeadZ);
            Vec3 tTrailBot = new(tx, tipY - tt * 0.4, tipTrailZ);

            // Top skin, bottom skin, leading edge, trailing edge, wingtip cap
            result.Add(new QuadElement { Material = wingMat, P1 = rLeadTop, P2 = tLeadTop, P3 = tTrailTop, P4 = rTrailTop });
            result.Add(new QuadElement { Material = wingMat, P1 = rLeadBot, P2 = rTrailBot, P3 = tTrailBot, P4 = tLeadBot });
            result.Add(new QuadElement { Material = "hull_dark", P1 = rLeadTop, P2 = rLeadBot, P3 = tLeadBot, P4 = tLeadTop });
            result.Add(new QuadElement { Material = "hull_dark", P1 = rTrailTop, P2 = tTrailTop, P3 = tTrailBot, P4 = rTrailBot });
            result.Add(new QuadElement { Material = "accent_orange", P1 = tLeadTop, P2 = tLeadBot, P3 = tTrailBot, P4 = tTrailTop });
        }
        return result;
    }

    public static List<TdcadElement> BuildFighterFuselage(string hullMat = "armor_white", string darkMat = "hull_dark")
    {
        return
        [
            new BoxElement { Material = hullMat, Position = new Vec3(0, 1.50, -0.4), Size = new Vec3(2.3, 1.35, 8.2) },
            new WedgeElement { Material = hullMat, Position = new Vec3(0, 1.48, 5.9), Size = new Vec3(2.1, 1.25, 4.4) },
            new WedgeElement { Material = darkMat, Position = new Vec3(0, 1.15, 5.7), Size = new Vec3(1.9, 0.55, 4.0), RotationDeg = new Vec3(180, 0, 0) },
            // Bubble cockpit canopy (transparent glass)
            new BoxElement { Material = "glass_cyan", Position = new Vec3(0, 2.38, 3.1), Size = new Vec3(1.18, 0.72, 2.8), RotationDeg = new Vec3(8, 0, 0) },
            new WedgeElement { Material = "glass_cyan", Position = new Vec3(0, 2.28, 4.95), Size = new Vec3(1.12, 0.56, 1.15) },
            // Dorsal spine fairing
            new BoxElement { Material = hullMat, Position = new Vec3(0, 2.28, -1.2), Size = new Vec3(1.05, 0.55, 5.8) },
            new PtElement { Name = "nose_pitot", Position = new Vec3(0, 1.20, 8.3) },
            new PtElement { Name = "center_pylon", Position = new Vec3(0, 0.78, 0.4) }
        ];
    }

    public static List<TdcadElement> BuildTwinTailFins(
        double cantDeg = 20.0,
        string finMat = "armor_white",
        Vec3? rightTailMount = null)
    {
        double mx = rightTailMount.HasValue ? System.Math.Abs(rightTailMount.Value.X) : 1.45;
        double my = rightTailMount.HasValue ? rightTailMount.Value.Y + 1.05 : 2.85;
        double mz = rightTailMount.HasValue ? rightTailMount.Value.Z : -4.2;
        double tipOffset = System.Math.Sin(cantDeg * System.Math.PI / 180.0) * 1.15;

        var list = new List<TdcadElement>();
        foreach (double s in new[] { -1.0, 1.0 })
        {
            list.Add(new WedgeElement
            {
                Material = finMat,
                Position = new Vec3(s * mx, my, mz),
                Size = new Vec3(0.18, 2.3, 3.2),
                RotationDeg = new Vec3(0, 180, -s * cantDeg)
            });
            list.Add(new BoxElement
            {
                Material = "accent_orange",
                Position = new Vec3(s * (mx + tipOffset), my + 1.07, mz - 0.4),
                Size = new Vec3(0.20, 0.25, 1.35),
                RotationDeg = new Vec3(0, 0, -s * cantDeg)
            });
        }
        return list;
    }

    public static List<TdcadElement> BuildAfterburnerNacellePair(
        string casingMat = "hull_dark",
        Vec3? rightEngineMount = null)
    {
        double ex = rightEngineMount.HasValue ? System.Math.Max(0.45, System.Math.Abs(rightEngineMount.Value.X)) : 0.82;
        double ey = rightEngineMount.HasValue ? rightEngineMount.Value.Y : 1.42;
        double ez = rightEngineMount.HasValue ? rightEngineMount.Value.Z - 0.55 : -5.2;

        var list = new List<TdcadElement>();
        foreach (double s in new[] { -1.0, 1.0 })
        {
            double x = s * ex;
            list.Add(new CylElement { Material = casingMat, Position = new Vec3(x, ey, ez), Radius = 0.52, Length = 1.9, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            list.Add(new CylElement { Material = "glow_cyan", Position = new Vec3(x, ey, ez - 0.98), Radius = 0.40, Length = 0.24, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        }
        return list;
    }

    /// <summary>
    /// Bolts a transparent bubble cockpit canopy + windscreen + frame rail onto a fuselage mount_cockpit anchor.
    /// </summary>
    public static List<TdcadElement> BuildBoltOnCockpit(Vec3? cockpitMount = null, string frameMat = "hull_dark")
    {
        Vec3 c = cockpitMount ?? new Vec3(0, 2.20, 2.4);
        return
        [
            new BoxElement { Material = frameMat, Position = c + new Vec3(0, 0.04, 0), Size = new Vec3(1.26, 0.14, 3.1) },
            new BoxElement { Material = "glass_cyan", Position = c + new Vec3(0, 0.36, -0.15), Size = new Vec3(1.16, 0.66, 2.55), RotationDeg = new Vec3(6, 0, 0) },
            new WedgeElement { Material = "glass_cyan", Position = c + new Vec3(0, 0.30, 1.55), Size = new Vec3(1.08, 0.56, 1.15) },
            new WedgeElement { Material = frameMat, Position = c + new Vec3(0, 0.28, -1.85), Size = new Vec3(1.08, 0.50, 1.05), RotationDeg = new Vec3(0, 180, 0) }
        ];
    }

    /// <summary>
    /// Bolts an angular, faceted starfighter canopy (sloped windscreen + canopy frame rails + headrest fairing)
    /// onto mount_cockpit, and optionally adds a recessed astromech/utility droid dome at mount_droid_socket.
    /// </summary>
    public static List<TdcadElement> BuildFacetedStarfighterCanopy(
        Vec3? cockpitMount = null,
        Vec3? droidMount = null,
        string frameMat = "hull_dark",
        string hullMat = "armor_white")
    {
        Vec3 c = cockpitMount ?? new Vec3(0, 2.20, -0.8);
        var list = new List<TdcadElement>
        {
            // Canopy sill frame
            new BoxElement { Material = frameMat, Position = c + new Vec3(0, 0.04, 0), Size = new Vec3(1.06, 0.10, 2.7) },
            // Forward angled flat windscreen (glass)
            new WedgeElement { Material = "glass_cyan", Position = c + new Vec3(0, 0.28, 1.05), Size = new Vec3(0.92, 0.48, 1.10) },
            // Main faceted mid-canopy glass
            new BoxElement { Material = "glass_cyan", Position = c + new Vec3(0, 0.30, -0.05), Size = new Vec3(0.94, 0.46, 1.15) },
            // Canopy frame ribs (left, right, center bow)
            new BoxElement { Material = frameMat, Position = c + new Vec3(0, 0.54, 0.50), Size = new Vec3(0.96, 0.05, 0.08) },
            new BoxElement { Material = frameMat, Position = c + new Vec3(-0.47, 0.52, -0.05), Size = new Vec3(0.06, 0.06, 1.18) },
            new BoxElement { Material = frameMat, Position = c + new Vec3( 0.47, 0.52, -0.05), Size = new Vec3(0.06, 0.06, 1.18) },
            // Armored rear cockpit spine fairing
            new WedgeElement { Material = hullMat, Position = c + new Vec3(0, 0.28, -1.10), Size = new Vec3(0.96, 0.50, 1.00), RotationDeg = new Vec3(0, 180, 0) }
        };

        if (droidMount.HasValue)
        {
            Vec3 d = droidMount.Value;
            // Recessed astromech / utility droid bay collar + dome + optical sensor
            list.Add(new CylElement { Material = frameMat, Position = d + new Vec3(0, 0.05, 0), Radius = 0.34, Length = 0.14, Segments = 16 });
            list.Add(new CylElement { Material = hullMat, Position = d + new Vec3(0, 0.22, 0), Radius = 0.28, Length = 0.24, Segments = 16 });
            list.Add(new CylElement { Material = "hull_gray", Position = d + new Vec3(0, 0.37, 0), Radius = 0.20, Length = 0.10, Segments = 16 });
            list.Add(new BoxElement { Material = "glow_cyan", Position = d + new Vec3(0, 0.26, 0.26), Size = new Vec3(0.11, 0.09, 0.06) });
        }

        return list;
    }

    /// <summary>
    /// Bolts a tricycle landing gear set (nose + main L/R struts & wheels) from fuselage belly mounts down to Y=0.
    /// Placed on a dedicated 'landing_gear' layer so you can toggle gear Retracted/Deployed cleanly!
    /// </summary>
    public static List<TdcadElement> BuildBoltOnLandingGear(
        Vec3? noseMount = null,
        Vec3? mainLeftMount = null,
        Vec3? mainRightMount = null)
    {
        const string layer = "landing_gear";
        Vec3 nose = noseMount ?? new Vec3(0, 0.95, 4.2);
        Vec3 mainL = mainLeftMount ?? new Vec3(-1.1, 0.85, -1.2);
        Vec3 mainR = mainRightMount ?? new Vec3(1.1, 0.85, -1.2);

        var list = new List<TdcadElement> { new LayerDef { Name = layer, Hidden = false } };

        void AddGearLeg(Vec3 mount, double wheelRad, double wheelW)
        {
            double strutLen = System.Math.Max(0.25, mount.Y - wheelRad);
            list.Add(new CylElement
            {
                Material = "hull_gray",
                Layer = layer,
                Position = new Vec3(mount.X, wheelRad + strutLen * 0.5, mount.Z),
                Radius = 0.075,
                Length = strutLen,
                Segments = 10
            });
            list.Add(new CylElement
            {
                Material = "hull_dark",
                Layer = layer,
                Position = new Vec3(mount.X, wheelRad, mount.Z),
                Radius = wheelRad,
                Length = wheelW,
                Segments = 16,
                RotationDeg = new Vec3(0, 0, 90)
            });
        }

        AddGearLeg(nose, 0.24, 0.18);
        AddGearLeg(mainL, 0.34, 0.26);
        AddGearLeg(mainR, 0.34, 0.26);
        return list;
    }

    // =========================================================================
    // 5. STARSHIP HELPERS (Multi-Deck Hulls, Bridge Towers, Engine Banks, Turrets)
    // =========================================================================

    public static List<TdcadElement> BuildStarshipDeckSection(
        int decks = 3,
        double deckHeight = 3.0,
        double width = 16.0,
        double length = 24.0)
    {
        int count = System.Math.Clamp(decks, 1, 8);
        double totalH = count * deckHeight;
        var list = new List<TdcadElement>
        {
            new LayerDef { Name = "outer_hull", Cutaway = false },
            new LayerDef { Name = "interior", Cutaway = false },
            // Outer armor hull shell (top, bottom, port, starboard walls so cutaway reveals decks!)
            new BoxElement { Material = "hull_gray", Layer = "outer_hull", Position = new Vec3(0, totalH * 0.5, 0), Size = new Vec3(width, 0.6, length) },
            new BoxElement { Material = "hull_gray", Layer = "outer_hull", Position = new Vec3(0, -totalH * 0.5, 0), Size = new Vec3(width, 0.6, length) },
            new BoxElement { Material = "hull_gray", Layer = "outer_hull", Position = new Vec3(-width * 0.5, 0, 0), Size = new Vec3(0.6, totalH, length) },
            new BoxElement { Material = "hull_gray", Layer = "outer_hull", Position = new Vec3( width * 0.5, 0, 0), Size = new Vec3(0.6, totalH, length) }
        };

        for (int i = 0; i < count; i++)
        {
            double y = -totalH * 0.5 + 0.5 + i * deckHeight;
            list.Add(new BoxElement
            {
                Material = "armor_white",
                Layer = "interior",
                Position = new Vec3(0, y, 0),
                Size = new Vec3(width - 1.4, 0.25, length - 0.8)
            });
        }

        // Central glowing core conduit
        list.Add(new CylElement { Material = "glow_cyan", Layer = "interior", Position = new Vec3(0, 0, 0), Radius = 1.2, Length = length - 2.0, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        return list;
    }

    public static List<TdcadElement> BuildBridgeTower(double baseY = 5.0)
    {
        return
        [
            new BoxElement { Material = "hull_dark", Position = new Vec3(0, baseY + 2.0, -4.0), Size = new Vec3(5.0, 4.0, 7.0) },
            new BoxElement { Material = "hull_gray", Position = new Vec3(0, baseY + 5.2, -3.5), Size = new Vec3(7.4, 2.4, 5.2) },
            new BoxElement { Material = "glass_cyan", Position = new Vec3(0, baseY + 5.3, -0.82), Size = new Vec3(6.4, 1.1, 0.35) },
            new BoxElement { Material = "armor_white", Position = new Vec3(0, baseY + 6.9, -3.8), Size = new Vec3(4.2, 1.0, 3.6) },
            new CylElement { Material = "hull_dark", Position = new Vec3(0, baseY + 9.2, -4.2), Radius = 0.28, Length = 3.8, Segments = 12 },
            new BoxElement { Material = "glow_amber", Position = new Vec3(0, baseY + 11.2, -4.2), Size = new Vec3(3.6, 0.25, 0.35) }
        ];
    }

    public static List<TdcadElement> BuildEngineBank(double rearZ = -18.0, int cols = 2, int rows = 2, double spacing = 4.2, double radius = 1.65)
    {
        var list = new List<TdcadElement>();
        for (int ix = 0; ix < cols; ix++)
        {
            for (int iy = 0; iy < rows; iy++)
            {
                double x = (ix - (cols - 1) * 0.5) * spacing;
                double y = (iy - (rows - 1) * 0.5) * spacing;
                list.Add(new CylElement { Material = "hull_dark", Position = new Vec3(x, y, rearZ), Radius = radius, Length = 4.5, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = "glow_cyan", Position = new Vec3(x, y, rearZ - 2.2), Radius = radius * 0.78, Length = 0.4, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            }
        }
        return list;
    }

    public static List<TdcadElement> BuildCapitalTurret(Vec3 pos)
    {
        return
        [
            new CylElement { Material = "hull_dark", Position = pos + new Vec3(0, 0.35, 0), Radius = 1.6, Length = 0.7, Segments = 18 },
            new BoxElement { Material = "hull_gray", Position = pos + new Vec3(0, 1.1, -0.2), Size = new Vec3(2.8, 1.1, 3.2) },
            new CylElement { Material = "hull_dark", Position = pos + new Vec3(-0.55, 1.15, 3.2), Radius = 0.22, Length = 4.4, Segments = 12, RotationDeg = new Vec3(90, 0, 0) },
            new CylElement { Material = "hull_dark", Position = pos + new Vec3( 0.55, 1.15, 3.2), Radius = 0.22, Length = 4.4, Segments = 12, RotationDeg = new Vec3(90, 0, 0) }
        ];
    }
}

using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Canids;

public sealed partial class FoxWardrobeSystem : ModSystem
{
    private const string Clothing = "entity/humanoid/seraph/clothing/";
    private const string Armor = "entity/humanoid/seraph/armor/";
    private const string FrontTorso = "LowerTorso";
    private const string HindTorso = "UpperTorso";
    private bool subscribed;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;

    // Run after PlayerModelLib's bone sizing and the fox's neckline material transfer.
    public override double ExecuteOrder() => 0.36;

    public override void StartClientSide(ICoreClientAPI api)
    {
        WearablesTesselatorBehavior.BeforeWearableShapeAttached += Fit;
        subscribed = true;
    }

    public override void Dispose()
    {
        if (subscribed) WearablesTesselatorBehavior.BeforeWearableShapeAttached -= Fit;
        base.Dispose();
    }

    private static void Fit(WearablesTesselatorBehavior renderer, IInventory inventory, ItemSlot slot,
        ref Shape entityShape, ref string[] hidden, ref Shape? garment, ref CompositeShape? source)
    {
        if (renderer.PlayerEntity.WatchedAttributes.GetString("skinModel") != "feralfox:feralfox" ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location)
            return;

        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        // ItemGlider supplies its opening and deployed meshes through a separate engine path.
        if (path == "item/bag/glider-backpack")
        {
            if (renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitStowedPack(garment, roots, HindTorso, .9, 4.27, 1.54, -90, .45);
            return;
        }
        if (path == "item/bag/quiver-attached")
        {
            FitStowedPack(garment, roots, FrontTorso, 2.4, 2.85, 4.12, -103, .72);
            return;
        }
        if (slot is not ItemSlotCharacter dress) return;
        if (path.StartsWith(Armor, StringComparison.Ordinal))
        {
            FitArmor(garment, roots, dress.Type, item.Path);
            return;
        }
        if (!path.StartsWith(Clothing, StringComparison.Ordinal)) return;

        switch (dress.Type)
        {
            case EnumCharacterDressType.LowerBody:
                FitLowerBody(garment, roots, item.Path);
                break;
            case EnumCharacterDressType.Waist:
                if (FitHipWrap(garment, roots, path, item.Path)) return;
                if (item.Path.EndsWith("-sash"))
                    FitClothSash(garment, roots);
                else if (item.Path.Contains("chain") || item.Path.EndsWith("-belt") &&
                    !path.Contains("tool-belt") && !path.Contains("jambiya"))
                    FitWaist(garment, roots, item.Path);
                break;
            case EnumCharacterDressType.Neck:
                FitNeck(garment, roots, item.Path.Contains("torc"), false);
                break;
            case EnumCharacterDressType.Emblem:
                FitPin(garment, roots, item.Path.Contains("butterfly"));
                break;
            case EnumCharacterDressType.UpperBody:
            case EnumCharacterDressType.UpperBodyOver:
            case EnumCharacterDressType.Shoulder:
                FitTop(garment, roots, dress.Type, path, item.Path);
                break;
            case EnumCharacterDressType.Head:
                FitHeadwear(roots, item.Path);
                break;
            case EnumCharacterDressType.Face:
                FitFace(roots, item.Path);
                break;
            case EnumCharacterDressType.Arm:
                if (item.Path.Contains("bracelet") || item.Path.Contains("armlet"))
                    FitArmJewelry(garment, roots);
                break;
            case EnumCharacterDressType.Foot:
                if (!item.Path.Contains("anklet") && !item.Path.Contains("fortuneteller") &&
                    !item.Path.Contains("acrobat"))
                    FitPaws(garment, roots, item.Path.Contains("sandals"), false);
                break;
            case EnumCharacterDressType.Hand:
                FitPaws(garment, roots, false, true);
                break;
        }
    }

    internal static void FitClothSash(Shape garment, ShapeElement[] roots)
    {
        if (roots is not [{ StepParentName: FrontTorso } root] || Material(roots) is not { } fabric) return;
        var tails = (root.Children ?? []).Where(child => HasName(child, "sash-")).ToArray();
        if (tails.Length == 0) return;
        const double x = 1.08;
        const double end = 1.97;
        var pieces = new List<ShapeElement>
        {
            Box("FoxSashAcrossBack", HindTorso, [x, 3.63, -.25], [end, 3.76, 3.75], fabric),
            Box("FoxSashAcrossBelly", HindTorso, [x, -.25, -.25], [end, -.12, 3.75], fabric),
            Box("FoxSashNearFlank", HindTorso, [x, -.12, -.26], [end, 3.63, -.13], fabric),
            Box("FoxSashFarFlank", HindTorso, [x, -.12, 3.63], [end, 3.63, 3.76], fabric),
        };
        foreach (var tail in tails)
        {
            bool longTail = HasName(tail, "big");
            pieces.Add(Mount(tail, "FoxSashKnot" + tail.Name, HindTorso,
                [longTail ? 1.20 : 1.53, longTail ? .32 : .75, 3.83], [.55, .34, .64],
                longTail ? -9 : 13, 90));
        }
        garment.Elements = pieces.ToArray();
        garment.Animations = [];
    }

    internal static void FitLowerBody(Shape garment, ShapeElement[] roots, string item)
    {
        var waist = roots.Where(r => r.StepParentName == FrontTorso).ToArray();
        if (waist.Length == 0 || Material(waist) is not { } cloth) return;
        var seat = Box("FoxTrouserSeat", HindTorso, [.38, -.12, -.14], [4.83, 3.6, 3.64], cloth);
        seat.FacesResolved![BlockFacing.EAST.Index] = null!;
        var rearHem = Box("FoxTrouserRearHem", HindTorso, [4.79, -.07, -.12], [4.86, 1.67, 3.62], cloth);
        if (item.Contains("skirt"))
        {
            var left = Box("FoxSkirtLeft", HindTorso, [.35, -.86, -.30], [4.48, 2.92, -.12], cloth, -8);
            var right = Box("FoxSkirtRight", HindTorso, [.35, -.86, 3.61], [4.48, 2.92, 3.80], cloth, -8);
            garment.Elements = [seat, rearHem, left, right];
            garment.Animations = [];
            return;
        }

        var legs = roots.Except(waist).ToArray();
        foreach (var leg in legs)
        {
            if (leg.StepParentName?.StartsWith("UpperFoot") == true)
            {
                Move(leg, 0, .15, 0);
                ScaleAtCenter(leg, 1, 1.10, 1.05);
            }
            else if (item.Contains("leggings") && leg.StepParentName?.StartsWith("LowerFoot") == true)
                ScaleAtCenter(leg, .96, .88, .95);
        }
        garment.Elements = [seat, rearHem, .. legs];
    }

    internal static void FitWaist(Shape garment, ShapeElement[] roots, string item)
    {
        if (Material(roots) is not { } belt) return;
        bool chain = item.Contains("chain");
        double width = chain ? .27 : .6;
        const double x = 1.22;
        var fastener = Parts(roots).FirstOrDefault(r => HasName(r, "buckle") || HasName(r, "Front-Top"));
        var clasp = fastener == null ? belt : Material([fastener]) ?? belt;
        garment.Elements =
        [
            Box("FoxBeltBack", HindTorso, [x, 3.67, -.25], [x + width, 3.78, 3.75], belt),
            Box("FoxBeltBelly", HindTorso, [x, -.26, -.25], [x + width, -.13, 3.75], belt),
            Box("FoxBeltLeft", HindTorso, [x, -.14, -.26], [x + width, 3.68, -.14], belt),
            Box("FoxBeltRight", HindTorso, [x, -.14, 3.63], [x + width, 3.68, 3.76], belt),
            Box("FoxBeltClasp", HindTorso, [x - .08, 3.78, .90], [x + width + .08, 3.93, 1.66], clasp),
        ];
        if (chain)
        {
            garment.Elements = [.. garment.Elements,
                Box("FoxBeltChainDrop", HindTorso, [x, 1.76, 3.68], [x + .95, 1.93, 3.82], belt, -20),
                Box("FoxBeltChainDropOtherSide", HindTorso, [x, 1.76, -.29], [x + .95, 1.93, -.15], belt, -20)];
            var gem = Parts(roots).FirstOrDefault(p => HasName(p, "Gem"));
            if (gem != null)
                garment.Elements = [.. garment.Elements,
                    Mount(gem, "FoxBeltGem", HindTorso, [x, 1.55, -.27], [.49, .49, .49], 0, -90)];
        }
        garment.Animations = [];
    }

    internal static void FitNeck(Shape garment, ShapeElement[] roots, bool torc, bool scarf,
        ShapeElementFace? scarfFabric = null)
    {
        var pendant = Parts(roots).FirstOrDefault(r => HasName(r, "breasts") || HasName(r, "pendant"));
        if (!torc && !scarf && pendant == null) return;
        var bandPart = Parts(roots).FirstOrDefault(r => HasName(r, "chain") || HasName(r, "Cube19"));
        var band = scarfFabric ?? (bandPart == null ? null : Material([bandPart])) ?? Material(roots);
        if (band == null) return;
        double x = scarf ? 1.38 : 1.47;
        double width = scarf ? .82 : torc ? .27 : .20;
        double d = scarf ? .23 : .13;
        const string neck = "Neck";
        ShapeElement Band(string name, double y, double z, double height, double span) =>
            Box(name, neck, [x, y, z], [x + width, y + height, z + span], band);

        var pieces = new List<ShapeElement>
        {
            Band("FoxCollarTop", 3.04, .19, d, 2.62),
            Band("FoxCollarLeft", .20, -d, 2.64, d + .05),
            Band("FoxCollarRight", .20, 2.95, 2.64, d + .05),
            Band("FoxCollarTopLeft", 2.82, -.04, .23 + d, .26),
            Band("FoxCollarTopRight", 2.82, 2.78, .23 + d, .26),
            Band("FoxCollarThroatLeft", -d, -.04, .24 + d, torc ? 1.24 : 1.56),
            Band("FoxCollarThroatRight", -d, torc ? 1.80 : 1.48, .24 + d, torc ? 1.24 : 1.56),
        };
        if (scarf)
        {
            pieces.Add(Box("FoxScarfTail", neck, [1.52, -.83, -.12], [2.99, -.10, .43], band, 12));
            pieces.Add(Box("FoxScarfFold", neck, [1.82, -.57, -.21], [2.80, .06, .38], band, -5));
        }
        else if (torc)
        {
            pieces.Add(Band("FoxTorcTipLeft", -.21, 1.09, .32, .19));
            pieces.Add(Band("FoxTorcTipRight", -.21, 1.72, .32, .19));
        }
        else if (pendant != null)
            pieces.Add(Mount(pendant, "FoxPendant", neck, [1.77, -.96, 1.15], [.67, .67, .67], -4));
        garment.Elements = pieces.ToArray();
        garment.Animations = [];
    }

    internal static void FitPin(Shape garment, ShapeElement[] roots, bool butterfly)
    {
        if (roots.Length != 1 || roots[0].StepParentName != HindTorso) return;
        var pin = butterfly ? roots[0] : Parts(roots).FirstOrDefault(r => HasName(r, "breasts")) ?? roots[0];
        garment.Elements = [Mount(pin, "FoxShoulderPin", FrontTorso,
            [1.02, 2.76, 4.31], [.65, .65, .65], 0, 90)];
        garment.Animations = [];
    }

    private static void FitTop(Shape garment, ShapeElement[] roots, EnumCharacterDressType slot, string path, string item)
    {
        if (slot == EnumCharacterDressType.Shoulder && FitOuterwear(garment, roots, path, item)) return;
        if ((slot, item, path) is
            (EnumCharacterDressType.UpperBody, "clothes-upperbody-tailor-blouse", Clothing + "upperbody/longsleeve") or
            (EnumCharacterDressType.UpperBodyOver, "clothes-upperbodyover-tailor-jacket", Clothing + "upperbodyover/shortsleeve"))
            ShortenNeckline(roots);

        // The woolen scarf shares its cape mesh with ponchos. Sample the opaque
        // strip of its hanging end so the cape's cutouts don't puncture the wrap.
        if (slot == EnumCharacterDressType.Shoulder && item == "clothes-shoulder-woolen-scarf" &&
            path == Clothing + "shoulder/cape" &&
            roots.Any(r => r.StepParentName == FrontTorso) &&
            roots.FirstOrDefault(r => r.StepParentName == HindTorso && HasName(r, "UpperTorsoOrigin"))
                ?.FacesResolved?[BlockFacing.NORTH.Index] is { Enabled: true, Texture.Length: > 0 } wool &&
            wool.Texture.EndsWith("shouldertexture", StringComparison.OrdinalIgnoreCase))
        {
            FitNeck(garment, roots, false, true, CapeFabric(wool, [9, 8, 11, 13], 0));
            return;
        }
        if (FitScarfOrApron(garment, roots, slot, path)) return;
        TrimTops(roots, slot);
        if (slot == EnumCharacterDressType.Shoulder && (item.Contains("cape") || item.Contains("poncho")))
            FitCape(garment, roots, item == "clothes-shoulder-hooded-cape");
    }

    internal static bool FitScarfOrApron(Shape garment, ShapeElement[] roots, EnumCharacterDressType slot, string path)
    {
        if (slot == EnumCharacterDressType.Shoulder && path.Contains("scarf"))
        {
            FitNeck(garment, roots, false, true);
            return true;
        }
        if (path.Contains("apron") && Material(roots) is { } apron)
        {
            var bib = Parts(roots).FirstOrDefault(r => HasName(r, "FrontTile"));
            if (bib != null)
            {
                garment.Elements =
                [
                    Box("FoxApronBib", FrontTorso, [-.38, -.33, .60], [-.17, 2.75, 3.39],
                        Material([bib]) ?? apron, 7),
                    Box("FoxApronStrapLeft", FrontTorso, [-.12, 4.12, .55], [2.9, 4.24, .82], apron),
                    Box("FoxApronStrapRight", FrontTorso, [-.12, 4.12, 3.16], [2.9, 4.24, 3.43], apron),
                    Box("FoxApronChestLeft", FrontTorso, [-.24, 2.48, .55], [-.11, 4.16, .82], apron, 7),
                    Box("FoxApronChestRight", FrontTorso, [-.24, 2.48, 3.16], [-.11, 4.16, 3.43], apron, 7),
                    Box("FoxApronTieLeft", FrontTorso, [-.12, 2.30, -.14], [3.27, 2.54, .03], apron),
                    Box("FoxApronTieRight", FrontTorso, [-.12, 2.30, 3.97], [3.27, 2.54, 4.14], apron),
                ];
                garment.Animations = [];
            }
            return true;
        }
        return false;
    }

    internal static void TrimTops(ShapeElement[] roots, EnumCharacterDressType slot)
    {
        foreach (var part in Parts(roots))
        {
            if (HasName(part, "ShirtFrontTile") || HasName(part, "ShirtBackTile") ||
                HasName(part, "CoatFrontTile") || HasName(part, "CoatBackTile") ||
                HasName(part, "ShouldertextureFrontLower") || HasName(part, "shouldertextureFrontTile") ||
                HasName(part, "shouldertextureBackTile"))
                ScaleAtCenter(part, 1, .60, 1);
        }
        if (slot is EnumCharacterDressType.UpperBody or EnumCharacterDressType.UpperBodyOver)
            foreach (var sleeve in roots.Where(r => r.StepParentName?.StartsWith("LowerArm") == true))
            {
                ScaleAtCenter(sleeve, 1.02, .76, 1.02);
                Move(sleeve, 0, .23, 0);
            }

        if (slot == EnumCharacterDressType.UpperBodyOver)
        {
            foreach (var root in roots.Where(r => r.StepParentName is FrontTorso or HindTorso))
                ScaleAtCenter(root, 1, 1.035, 1.05);
        }
    }

    internal static void FitCape(Shape garment, ShapeElement[] roots, bool hooded, string frontAnchor = FrontTorso)
    {
        int up = BlockFacing.UP.Index;
        int north = BlockFacing.NORTH.Index;
        int south = BlockFacing.SOUTH.Index;
        var front = roots.FirstOrDefault(r => r.StepParentName == frontAnchor)?.FacesResolved;
        var rear = roots.FirstOrDefault(r => r.StepParentName == HindTorso)?.FacesResolved;
        if (front?[up] is not { Enabled: true } ||
            rear?[BlockFacing.EAST.Index] is not { Enabled: true, Uv.Length: 4 } back ||
            rear[north] is not { Enabled: true } left ||
            rear[south] is not { Enabled: true } right)
            return;

        // Lay the back's weave along the spine as one strip across both joints.
        // The long hooded cape has its own continuous lower tile and hem strips.
        float u0 = back.Uv[0], v0 = back.Uv[1], u1 = back.Uv[2], v1 = back.Uv[3];
        float seam = hooded ? 11.5f : (v0 + v1 - .5f) / 2;
        float hem = hooded ? 20.5f : v1 - .5f;
        front[up] = CapeFabric(back, [u0, v0, u1, seam], 270);
        var backPanel = CapeFabric(back, [u0, seam, u1, hem], 270);
        if (hooded)
        {
            // These separate long cloth strips are opaque where the sleeve seams
            // in the torso tiles are cut away. Counter-rotate the opposite faces.
            left = CapeFabric(back, [0, 22, 3.5f, 30.5f], 90);
            right = CapeFabric(back, [21, 22, 24, 27.5f], 270);
        }

        var edge = CapeFabric(back, [u0 + 1, v0 + 1, u0 + 1.5f, v0 + 1.5f], 0);
        var spine = Box("FoxCapeBack", HindTorso, [-.14, 3.64, -.23], [4.33, 3.76, 3.72], edge, -.8);
        var leftDrape = Box("FoxCapeLeft", HindTorso, [-.05, 1.69, -.27], [4.23, 3.65, -.17], edge, -4);
        var rightDrape = Box("FoxCapeRight", HindTorso, [-.05, 1.69, 3.67], [4.23, 3.65, 3.77], edge, -4);
        spine.FacesResolved![up] = backPanel;
        leftDrape.FacesResolved![north] = left;
        rightDrape.FacesResolved![south] = right;
        garment.Elements = [.. roots, spine, leftDrape, rightDrape];
    }

    internal static ShapeElementFace CapeFabric(ShapeElementFace source, float[] uv, float rotation) => new()
    {
        Texture = source.Texture, Uv = uv, Rotation = rotation,
        Glow = source.Glow, ReflectiveMode = source.ReflectiveMode,
    };

    internal static void FitHeadwear(ShapeElement[] roots, string item)
    {
        // The crown stays put so the ear tips remain visible through hats and hoods.
        if (item.Contains("diadem"))
            foreach (var root in roots.Where(r => r.StepParentName == "Head")) Move(root, .13, .18, 0);
        foreach (var part in Parts(roots))
        {
            if (HasName(part, "Brim")) Move(part, 0, .10, 0);
            if (HasName(part, "LowerHood") || HasName(part, "RimBottom"))
                ScaleAtCenter(part, 1, .82, 1);
        }
    }

    internal static void FitFace(ShapeElement[] roots, string item)
    {
        foreach (var root in roots.Where(r => r.StepParentName == "Head"))
        {
            if (item.Contains("glasses"))
            {
                Move(root, .34, .39, 0);
                ScaleAtCenter(root, 1, 1, 1.06);
            }
            else if (item.Contains("headband")) Move(root, -.11, .17, 0);
            else if (item.Contains("mask")) Move(root, -.14, .18, 0);
        }
    }

    internal static void FitArmJewelry(Shape garment, ShapeElement[] roots)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not { } arm ||
            (!arm.StartsWith("UpperArm") && !arm.StartsWith("LowerArm")) ||
            Material(roots) is not { } metal) return;
        bool upper = arm.StartsWith("UpperArm");
        double end = upper ? 1.5 : 1;
        double y = upper ? .54 : 1.14;
        double width = upper ? .31 : .21;
        garment.Elements =
        [
            Box("FoxArmBandFront", arm, [-.13, y, -.12], [0, y + width, end + .12], metal),
            Box("FoxArmBandBack", arm, [end, y, -.12], [end + .13, y + width, end + .12], metal),
            Box("FoxArmBandLeft", arm, [0, y, -.13], [end, y + width, 0], metal),
            Box("FoxArmBandRight", arm, [0, y, end], [end, y + width, end + .13], metal),
        ];
        var gem = Parts(roots).FirstOrDefault(r => HasName(r, "big gem"));
        if (gem != null)
            garment.Elements = [.. garment.Elements,
                Mount(gem, "FoxArmBandGem", arm, [.28, y - .12, -.15], [.54, .54, .54], 0)];
        garment.Animations = [];
    }

    private static void FitPaws(Shape garment, ShapeElement[] roots, bool sandal, bool glove)
    {
        string anchor = glove ? "LowerArm" : "LowerFoot";
        var soles = new List<ShapeElement>();
        foreach (var root in roots.Where(r => r.StepParentName?.StartsWith(anchor) == true))
        {
            if (glove)
            {
                ScaleAtCenter(root, 1.07, .62, 1);
                Move(root, -.15, -.29, 0);
                continue;
            }
            // Low sole-only roots and open sandals should keep their original open toe.
            var toeMaterial = root.FacesResolved?[BlockFacing.WEST.Index];
            bool sculptToe = !sandal && root.To![1] - root.From![1] >= .32 &&
                toeMaterial is { Enabled: true, Uv.Length: 4 };
            ScaleAtCenter(root, sandal ? 1.13 : 1.10, sandal ? .91 : .82, 1.02);
            Move(root, -.15, sandal ? -.03 : -.13, 0);
            if (Material([root]) is not { } sole) continue;
            // Keep the sole on the same animated paw as the fitted boot or sandal.
            soles.Add(Box("FoxPawSole" + root.Name, root.StepParentName,
                sculptToe ? [-.34, -.09, -.10] : [-.38, -.08, -.12],
                sculptToe ? [.94, .10, 1.10] : [.92, .14, 1.12], sole));
            if (sculptToe)
            {
                soles.Add(Box("FoxPawToe" + root.Name, root.StepParentName,
                    [-.50, -.02, .04], [-.16, .36, .96], toeMaterial!));
            }
        }
        if (soles.Count > 0) garment.Elements = [.. roots, .. soles];
    }

    internal static void FitArmor(Shape garment, ShapeElement[] roots, EnumCharacterDressType type, string item)
    {
        if (type == EnumCharacterDressType.ArmorHead && item == "armor-head-plate-steel")
        {
            var guard = Parts(roots).FirstOrDefault(r => HasName(r, "HelmetFront"));
            if (guard != null)
            {
                Move(guard, -.28, 0, 0);
                ScaleAtCenter(guard, 1, 1.03, 1.08);
            }
        }
        else if (type == EnumCharacterDressType.ArmorBody)
        {
            foreach (var part in Parts(roots).Where(r => HasName(r, "GamCollar")))
            {
                ScaleAtCenter(part, 1, .63, 1);
                Move(part, 0, -.19, 0);
            }
            var front = roots.FirstOrDefault(r => r.StepParentName == FrontTorso);
            if (item.Contains("-plate-") && front != null && Material([front]) is { } plate)
                garment.Elements = [.. roots,
                    Box("FoxBreastplateBridge", FrontTorso, [.58, 4.04, .28], [3.97, 4.29, 3.72], plate, -3)];
        }
        else if (type == EnumCharacterDressType.ArmorLegs)
        {
            foreach (var leg in roots.Where(r => r.StepParentName?.StartsWith("UpperFoot") == true))
            {
                ScaleAtCenter(leg, .85, .85, .93);
                Move(leg, -.10, .16, 0);
            }
        }
    }

    private static void FitStowedPack(Shape garment, ShapeElement[] roots, string bone,
        double x, double y, double z, double rotation, double scale)
    {
        if (roots.Length != 1) return;
        garment.Elements = [Mount(roots[0], "FoxStowedPack", bone, [x, y, z], [scale, scale, scale], rotation)];
    }

    internal static ShapeElement Box(string name, string? bone, double[] from, double[] to,
        ShapeElementFace material, double tilt = 0)
    {
        var part = new ShapeElement
        {
            Name = name, StepParentName = bone, From = from, To = to, RotationOrigin = from.ToArray(), RotationZ = tilt
        };
        Array.Fill(part.FacesResolved!, material);
        return part;
    }

    internal static ShapeElement Mount(ShapeElement original, string name, string bone, double[] point,
        double[] scale, double pitch, double yaw = 0)
    {
        var piece = original.Clone();
        piece.StepParentName = null;
        var origin = piece.From!;
        Move(piece, -origin[0], -origin[1], -origin[2]);
        return new ShapeElement
        {
            Name = name, StepParentName = bone, From = point, To = point.ToArray(), RotationOrigin = point.ToArray(),
            RotationZ = pitch, RotationY = yaw, ScaleX = scale[0], ScaleY = scale[1], ScaleZ = scale[2],
            Children = [piece],
        };
    }

    internal static void Move(ShapeElement part, double x, double y, double z)
    {
        var offset = new[] { x, y, z };
        for (int axis = 0; axis < 3; axis++)
        {
            part.From![axis] += offset[axis];
            part.To![axis] += offset[axis];
            if (part.RotationOrigin != null) part.RotationOrigin[axis] += offset[axis];
        }
    }

    internal static void ScaleAtCenter(ShapeElement part, double x, double y, double z)
    {
        part.RotationOrigin ??=
            [(part.From![0] + part.To![0]) * .5, (part.From[1] + part.To[1]) * .5, (part.From[2] + part.To[2]) * .5];
        part.ScaleX *= x;
        part.ScaleY *= y;
        part.ScaleZ *= z;
    }

    private static bool HasName(ShapeElement part, string text) =>
        part.Name?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    internal static ShapeElementFace? Material(IEnumerable<ShapeElement> parts) => Parts(parts)
        .SelectMany(p => p.FacesResolved ?? [])
        .FirstOrDefault(f => f is { Enabled: true, Uv.Length: 4, Texture.Length: > 0 } &&
            !f.Texture.EndsWith("seraph", StringComparison.OrdinalIgnoreCase) &&
            !f.Texture.EndsWith("null", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<ShapeElement> Parts(IEnumerable<ShapeElement> roots)
    {
        foreach (var root in roots)
        {
            yield return root;
            if (root.Children == null) continue;
            foreach (var child in Parts(root.Children)) yield return child;
        }
    }
}

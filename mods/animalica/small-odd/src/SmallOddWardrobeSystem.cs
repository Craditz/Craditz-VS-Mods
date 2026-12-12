using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.SmallOdd;

public sealed partial class SmallOddWardrobeSystem : ModSystem
{
    private const string Clothes = "entity/humanoid/seraph/clothing/";
    private bool subscribed;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override double ExecuteOrder() => 0.37;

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
        ref Shape body, ref string[] hidden, ref Shape? garment, ref CompositeShape? source)
    {
        var model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        bool bird = model is "feralpack:chicken-hen" or "feralpack:chicken-rooster";
        bool fish = model == "feralfish:feralfish";
        if ((!bird && !fish && model is not ("feralraccoon:feralraccoon" or "feralpack:hare-male" or "feralpack:hare-female")) ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location ||
            body.GetElementByName("LowerTorso") is not { } front ||
            body.GetElementByName("UpperTorso") is not { } rear) return;

        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        var hips = bird ? front : rear;
        var neck = bird ? rear : fish ? front : body.GetElementByName("Neck");
        if (neck == null) return;

        if (fish && path == "item/bag/quiver-attached")
        {
            FitFishQuiver(garment, roots, rear);
            return;
        }
        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, fish ? rear : front, glider);
            return;
        }
        if (slot is not ItemSlotCharacter dress) return;
        if (fish && FitFish(garment, roots, body, front, rear, dress.Type, path, item.Path)) return;
        if (!path.StartsWith(Clothes, StringComparison.Ordinal)) return;

        switch (dress.Type)
        {
            case EnumCharacterDressType.Neck:
                FitNeck(garment, roots, neck, bird, fish, item.Path.Contains("torc"), item.Path.Contains("scarf"));
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf"):
                FitNeck(garment, roots, neck, bird, fish, false, true);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape") || item.Path.Contains("cloak"):
                FitCape(garment, roots, front, rear, bird, item.Path == "clothes-shoulder-hooded-cape");
                break;
            case EnumCharacterDressType.UpperBody:
            case EnumCharacterDressType.UpperBodyOver:
                FitTop(roots, bird);
                break;
            case EnumCharacterDressType.LowerBody when item.Path.Contains("pant") ||
                item.Path.Contains("trouser") || item.Path.Contains("leggings"):
                FitPants(garment, roots, hips, bird, fish);
                break;
            case EnumCharacterDressType.Waist:
                FitWaist(garment, roots, hips, bird, item.Path);
                break;
            case EnumCharacterDressType.Foot when !fish && (item.Path.Contains("boot") ||
                item.Path.Contains("shoe") || item.Path.Contains("sandal") || item.Path.Contains("slipper")):
                FitFeet(garment, roots, body, bird, item.Path.Contains("sandal"), false);
                break;
            case EnumCharacterDressType.Hand when !fish && !bird && item.Path.Contains("glove"):
                FitFeet(garment, roots, body, false, false, true);
                break;
            case EnumCharacterDressType.Hand when bird && item.Path.Contains("glove"):
                FitWingBands(garment, roots, body, false);
                break;
            case EnumCharacterDressType.Arm when item.Path is "clothes-arm-bronze-bracelet" or
                "clothes-arm-copper-bracelet" or "clothes-arm-silver-bracelet":
                if (bird) FitWingBands(garment, roots, body, true);
                else if (!fish) FitBracelet(garment, roots, body);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitPin(garment, roots, bird ? neck : front);
                break;
        }
    }

    private static void FitTop(ShapeElement[] roots, bool bird)
    {
        var front = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        var rear = roots.FirstOrDefault(part => part.StepParentName == "UpperTorso");
        if (front == null || rear == null || Face(rear, BlockFacing.UP) is not { } opening ||
            Face(rear, BlockFacing.EAST) is not { } cloth || opening.Texture != cloth.Texture ||
            Face(front, BlockFacing.UP) is not { } back) return;
        front.FacesResolved![BlockFacing.UP.Index] = Surface(cloth, cloth.Uv.ToArray(), 270);
        if (bird) return;
        front.FacesResolved[BlockFacing.WEST.Index] = Surface(opening, opening.Uv.ToArray(), 270);
        rear.FacesResolved![BlockFacing.UP.Index] = back;
    }

    private static void FitCape(Shape garment, ShapeElement[] roots, ShapeElement front,
        ShapeElement rear, bool bird, bool hooded)
    {
        var source = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (source == null || (Face(source, BlockFacing.EAST) ?? Material([source])) is not { } fabric) return;
        float start = fabric.Uv[1];
        float finish = hooded ? 20.5f : fabric.Uv[3];
        if (finish <= start) return;
        var hem = Surface(fabric, [fabric.Uv[0] + .4f, start + .4f, fabric.Uv[0] + .8f, start + .8f], 0);
        var parts = new List<ShapeElement>(roots.Where(part => part.StepParentName is not ("LowerTorso" or "UpperTorso")));
        var sections = bird ? new[] { front } : [front, rear];
        for (int i = 0; i < sections.Length; i++)
        {
            var segment = sections[i];
            var s = Size(segment);
            double begin = i == 0 ? s[0] * .19 : -.16;
            double end = s[0] * (bird ? .76 : i == 0 ? 1.02 : .93);
            double margin = bird ? .12 : .21;
            float v0 = start + (finish - start) * i / sections.Length;
            float v1 = start + (finish - start) * (i + 1) / sections.Length;
            var top = Box("SmallCapeTop" + i, segment.Name, [begin, s[1] + .12, -margin],
                [end, s[1] + .23, s[2] + margin], hem);
            top.FacesResolved![BlockFacing.UP.Index] = Surface(fabric, [fabric.Uv[0], v0, fabric.Uv[2], v1], 270);
            parts.Add(top);
            for (int side = 0; side < 2; side++)
            {
                double z = side == 0 ? -margin : s[2] + margin - .11;
                var drape = Box($"SmallCapeSide{i}-{side}", segment.Name, [begin, s[1] * (bird ? .65 : .47), z],
                    [end, s[1] + .17, z + .11], hem);
                var facing = side == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH;
                var sideFabric = Face(source, facing) ?? fabric;
                var uv = hooded ? side == 0 ? new[] { 0f, 22f, 3.5f, 30.5f } : [21f, 22f, 24f, 27.5f]
                                : sideFabric.Uv.ToArray();
                float u0 = uv[0];
                float length = uv[2] - u0;
                uv[0] = u0 + length * i / sections.Length;
                uv[2] = u0 + length * (i + 1) / sections.Length;
                drape.FacesResolved![facing.Index] = Surface(sideFabric, uv, side == 0 ? 90 : 270);
                parts.Add(drape);
            }
        }
        garment.Elements = parts.ToArray();
        garment.Animations = [];
    }

    private static void FitNeck(Shape garment, ShapeElement[] roots, ShapeElement neck,
        bool upright, bool fish, bool torc, bool scarf)
    {
        var original = Walk(roots).ToArray();
        var pendant = original.FirstOrDefault(part => part.Name == "breasts") ??
                      original.FirstOrDefault(part => Named(part, "pendant"));
        if (!torc && !scarf && pendant == null) return;
        var chain = original.FirstOrDefault(part => Named(part, "chain") || Named(part, "cube19"));
        var material = (chain == null ? null : Material([chain])) ?? Material(roots);
        if (material == null) return;

        var s = Size(neck);
        double length = upright ? s[1] : s[0];
        double depth = upright ? s[0] : s[1];
        double center = length * (upright ? scarf ? .34 : .61 : fish ? scarf ? .48 : .29 : scarf ? .56 : .32);
        double width = Math.Clamp(length * (scarf ? .24 : .061), scarf ? .32 : .11, scarf ? .88 : .29);
        double inner = scarf ? .10 : .065;
        double outer = inner + (scarf ? .11 : .08);
        double a = center - width / 2;
        double b = center + width / 2;
        ShapeElement Band(string name, double u0, double z0, double u1, double z1) =>
            upright ? Box(name, neck.Name, [u0, a, z0], [u1, b, z1], material)
                    : Box(name, neck.Name, [a, u0, z0], [b, u1, z1], material);
        var parts = new List<ShapeElement>
        {
            Band("SmallCollarOuter", depth + inner, -outer, depth + outer, s[2] + outer),
            Band("SmallCollarLeft", -inner, -outer, depth + inner, -inner),
            Band("SmallCollarRight", -inner, s[2] + inner, depth + inner, s[2] + outer),
        };
        if (torc)
        {
            parts.Add(Band("SmallTorcLeft", -outer, -outer, -inner, s[2] * .42));
            parts.Add(Band("SmallTorcRight", -outer, s[2] * .58, -inner, s[2] + outer));
        }
        else
            parts.Add(Band("SmallCollarThroat", -outer, -outer, -inner, s[2] + outer));

        if (scarf)
        {
            var from = upright ? new[] { -outer - .12, a - width * .64, s[2] * .63 }
                               : [a, -outer - width * .6, s[2] * .66];
            var to = upright ? new[] { -inner, b, s[2] * .92 }
                             : [b + width * .45, -inner, s[2] * .96];
            var fold = Box("SmallScarfFold", neck.Name, from, to, material);
            fold.RotationZ = 10;
            parts.Add(fold);
        }
        else if (pendant != null)
        {
            var ornament = pendant.Children?.FirstOrDefault(part => part.Name == "gem-MID" || Named(part, "pendant"));
            double scale = Math.Clamp(s[2] * .19, .31, .58);
            var mount = Mount(ornament ?? pendant, "SmallPendant", neck.Name, scale, 0, fish ? 90 : 8);
            var bounds = Bounds.Of(mount);
            if (bounds.Found)
            {
                if (fish)
                {
                    // A short charm on the side of the band stays clear of the mouth and ground.
                    Move(mount, center - (bounds.Min[0] + bounds.Max[0]) / 2,
                        s[1] * .32 - (bounds.Min[1] + bounds.Max[1]) / 2, s[2] + outer - bounds.Min[2]);
                }
                else
                {
                    double bottom = upright ? a - .19 : -outer - .14;
                    double x = upright ? -outer - .04 : a - .06;
                    Move(mount, x - bounds.Max[0], bottom - bounds.Max[1],
                        s[2] / 2 - (bounds.Min[2] + bounds.Max[2]) / 2);
                }
                parts.Add(mount);
            }
        }
        garment.Elements = parts.ToArray();
        garment.Animations = [];
    }

    private static void FitPants(Shape garment, ShapeElement[] roots, ShapeElement hips, bool bird, bool fish)
    {
        var panel = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (panel == null || Material([panel]) is not { } fabric) return;
        var s = Size(hips);
        double start = s[0] * (bird ? .44 : fish ? .39 : .14);
        double end = s[0] * (fish ? .91 : 1) + .10;
        var seat = Box("SmallTrouserSeat", hips.Name, [start, -.10, -.13],
            [end, s[1] + .12, s[2] + .13], Face(panel, BlockFacing.NORTH) ?? fabric);
        CopyFaces(panel, seat);
        var flap = Face(panel, BlockFacing.NORTH) ?? fabric;
        seat.FacesResolved![BlockFacing.UP.Index] = Surface(flap, flap.Uv.ToArray(), 270);
        garment.Elements = fish ? [seat] : [seat, .. roots.Where(part => part != panel)];
    }

    private static void FitWaist(Shape garment, ShapeElement[] roots, ShapeElement hips, bool bird, string item)
    {
        var original = Walk(roots).ToArray();
        var tails = original.Where(part => part.Name is "sash-small" or "sash-big").ToArray();
        bool sash = tails.Length == 2;
        bool belt = item.EndsWith("-belt", StringComparison.Ordinal) && !item.Contains("tool-belt") && !item.Contains("jambiya");
        if ((!sash && !belt) || Material(roots) is not { } fabric) return;
        var s = Size(hips);
        double center = s[0] * (bird ? .66 : .29);
        double width = Math.Clamp(s[0] * (sash ? .20 : .094), .24, .92);
        double clearance = sash ? .22 : .18;
        double edge = clearance + .10;
        double a = center - width / 2;
        double b = center + width / 2;
        ShapeElement Band(string name, double y0, double z0, double y1, double z1, ShapeElementFace cloth) =>
            Box(name, hips.Name, [a, y0, z0], [b, y1, z1], cloth);
        var parts = new List<ShapeElement>
        {
            Band("SmallWaistBack", s[1] + clearance, -edge, s[1] + edge, s[2] + edge, fabric),
            Band("SmallWaistBelly", -edge, -edge, -clearance, s[2] + edge, fabric),
            Band("SmallWaistLeft", -clearance, -edge, s[1] + clearance, -clearance, fabric),
            Band("SmallWaistRight", -clearance, s[2] + clearance, s[1] + clearance, s[2] + edge, fabric),
        };
        if (sash)
        {
            for (int i = 0; i < tails.Length; i++)
            {
                var tail = Mount(tails[i], "SmallSashTail" + i, hips.Name, 1, 21 + i * 8, 0);
                var bounds = Bounds.Of(tail);
                if (!bounds.Found) continue;
                double scale = Math.Min(.56, s[1] * (.25 + .07 * i) / Math.Max(.01, bounds.Max[1] - bounds.Min[1]));
                SetScale(tail, scale);
                Move(tail, a + width * (.4 + i * .25) - (bounds.Min[0] + bounds.Max[0]) * scale / 2,
                    s[1] * (.70 - .06 * i) - bounds.Max[1] * scale, -edge - bounds.Max[2] * scale);
                parts.Add(tail);
            }
        }
        else if (original.FirstOrDefault(part => Named(part, "buckle") || Named(part, "front-top")) is { } buckle &&
            Material([buckle]) is { } metal)
            parts.Add(Band("SmallWaistClasp", s[1] + edge, s[2] * .38, s[1] + edge + .09, s[2] * .62, metal));
        garment.Elements = parts.ToArray();
        garment.Animations = [];
    }

    private static void FitFeet(Shape garment, ShapeElement[] roots, Shape body, bool bird, bool open, bool glove)
    {
        string limb = glove ? "LowerArm" : "LowerFoot";
        var additions = new List<ShapeElement>();
        foreach (var sleeve in roots.Where(part => part.StepParentName?.StartsWith(limb, StringComparison.Ordinal) == true))
        {
            if (body.GetElementByName(sleeve.StepParentName) is not { } leg || Material([sleeve]) is not { } fabric)
                continue;
            var toes = bird ? leg.Children?.FirstOrDefault(part => Named(part, "toes")) : null;
            var target = toes ?? leg;
            var s = Size(target);
            double ground = toes == null ? -.05 : -.06;
            double foot = Math.Clamp(s[1] * .22, .16, .86);
            if (!glove)
                additions.Add(Box("SmallSole" + leg.Name, target.Name, [-.13, ground - .08, -.09],
                    [s[0] + .09, ground + .10, s[2] + .09], fabric));
            var cover = open
                ? Box("SmallSandalStrap" + leg.Name, target.Name, [s[0] * .36, ground, -.12],
                    [s[0] * .65, ground + foot, s[2] + .12], fabric)
                : Box("SmallPawCover" + leg.Name, target.Name, [-.14, ground, -.10],
                    [s[0] + .11, ground + foot, s[2] + .10], fabric);
            CopyFaces(sleeve, cover);
            additions.Add(cover);
        }
        if (additions.Count > 0) garment.Elements = [.. roots, .. additions];
    }

    private static void FitPin(Shape garment, ShapeElement[] roots, ShapeElement front)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not ("LowerTorso" or "UpperTorso")) return;
        var piece = Walk(roots).FirstOrDefault(part => Named(part, "breasts")) ?? roots[0];
        var s = Size(front);
        var pin = Mount(piece, "SmallShoulderPin", front.Name, .38, 0, 0);
        var b = Bounds.Of(pin);
        if (!b.Found) return;
        Move(pin, -.10 - b.Max[0], s[1] * .66 - (b.Min[1] + b.Max[1]) / 2,
            s[2] * .30 - (b.Min[2] + b.Max[2]) / 2);
        garment.Elements = [pin];
    }

    private static void FitBracelet(Shape garment, ShapeElement[] roots, Shape body)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not { } anchor ||
            !anchor.StartsWith("LowerArm", StringComparison.Ordinal) ||
            body.GetElementByName(anchor) is not { } limb || Material(roots) is not { } metal) return;
        var s = Size(limb);
        double y = s[1] * .33;
        const double edge = .095;
        const double inside = .032;
        garment.Elements =
        [
            Box("SmallCuffLeft", anchor, [-edge, y, -edge], [-inside, y + .19, s[2] + edge], metal),
            Box("SmallCuffRight", anchor, [s[0] + inside, y, -edge], [s[0] + edge, y + .19, s[2] + edge], metal),
            Box("SmallCuffFront", anchor, [-inside, y, -edge], [s[0] + inside, y + .19, -inside], metal),
            Box("SmallCuffBack", anchor, [-inside, y, s[2] + inside], [s[0] + inside, y + .19, s[2] + edge], metal),
        ];
    }

    private static void FitWingBands(Shape garment, ShapeElement[] roots, Shape body, bool bracelet)
    {
        if (Material(roots) is not { } cloth) return;
        var fitted = new List<ShapeElement>();
        foreach (var side in new[] { "L", "R" })
        {
            if (bracelet && !roots.Any(part => part.StepParentName?.EndsWith(side, StringComparison.Ordinal) == true))
                continue;
            var wing = body.GetElementByName("LowerArm" + side);
            if (wing == null || Size(wing)[0] < .3) wing = body.GetElementByName("UpperArm" + side);
            if (wing == null) continue;
            var s = Size(wing);
            double begin = s[0] * (bracelet ? .51 : .54);
            var strip = Box("SmallWingBand" + side, wing.Name, [begin, s[1] * .17, -.065],
                [begin + s[0] * (bracelet ? .12 : .30), s[1] * .74, s[2] + .065], cloth);
            fitted.Add(strip);
        }
        if (fitted.Count > 0) garment.Elements = fitted.ToArray();
    }

    private static void FitPack(Shape garment, ShapeElement[] roots, ShapeElement back, bool glider)
    {
        if (roots.Length != 1) return;
        var mount = Mount(roots[0], "SmallStowedPack", back.Name, 1, glider ? -90 : 90, 0);
        if (!glider) mount.RotationX = -90;
        var bounds = Bounds.Of(mount);
        if (!bounds.Found) return;
        var s = Size(back);
        double scale = Math.Min(1, s[0] * (glider ? 1.22 : .90) / Math.Max(.01, bounds.Max[0] - bounds.Min[0]));
        scale = Math.Min(scale, s[2] * .87 / Math.Max(.01, bounds.Max[2] - bounds.Min[2]));
        SetScale(mount, scale);
        Move(mount, s[0] * .52 - (bounds.Min[0] + bounds.Max[0]) * scale / 2,
            s[1] - .04 - bounds.Min[1] * scale, s[2] / 2 - (bounds.Min[2] + bounds.Max[2]) * scale / 2);
        garment.Elements = [mount];
    }
}

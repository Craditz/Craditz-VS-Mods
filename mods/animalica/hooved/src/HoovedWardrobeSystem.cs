using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Hooved;

public sealed class HoovedWardrobeSystem : ModSystem
{
    private const string Clothing = "entity/humanoid/seraph/clothing/";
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
        string model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel") ?? "";
        if (!IsHooved(model) || garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location ||
            body.GetElementByName("LowerTorso") is not { } lower ||
            body.GetElementByName("UpperTorso") is not { } upper ||
            body.GetElementByName("Neck") is not { } neck) return;

        var chest = body.GetElementByName("Chest");
        // Some caprine rigs put the centre above the hind legs on a separate `rear` element.
        var rump = chest == null ? body.GetElementByName("rear") : null;
        var hips = chest == null ? rump ?? upper : lower;
        var shoulder = chest ?? lower;
        var back = chest != null || rump != null ? upper : lower;
        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            if (path != "item/bag/glider-backpack" || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, path == "item/bag/glider-backpack", chest == null && rump == null);
            return;
        }
        if (slot is not ItemSlotCharacter dress || !path.StartsWith(Clothing, StringComparison.Ordinal)) return;

        switch (dress.Type)
        {
            case EnumCharacterDressType.Neck:
                FitNeck(garment, roots, neck, item.Path.Contains("torc"), item.Path.Contains("scarf"));
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf"):
                FitNeck(garment, roots, neck, false, true);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape") || item.Path.Contains("cloak"):
                FitCape(garment, roots, shoulder, back, hips, item.Path == "clothes-shoulder-hooded-cape");
                break;
            case EnumCharacterDressType.Waist:
                FitWaist(garment, roots, hips, item.Path);
                break;
            case EnumCharacterDressType.LowerBody:
                FitTrousers(garment, roots, hips, item.Path);
                break;
            case EnumCharacterDressType.UpperBody:
            case EnumCharacterDressType.UpperBodyOver:
                FitTop(garment, roots, shoulder, dress.Type == EnumCharacterDressType.UpperBodyOver);
                break;
            case EnumCharacterDressType.Foot:
                FitHooves(garment, roots, body, false, item.Path.Contains("sandal"), item.Path.Contains("boot"));
                break;
            case EnumCharacterDressType.Hand when item.Path.Contains("glove"):
                FitHooves(garment, roots, body, true, false, true);
                break;
            case EnumCharacterDressType.Arm when item.Path is "clothes-arm-bronze-bracelet" or
                "clothes-arm-copper-bracelet" or "clothes-arm-silver-bracelet" or "clothes-arm-bronze-armlet":
                FitArmJewelry(garment, roots, body);
                break;
            case EnumCharacterDressType.Emblem:
                FitEmblem(garment, roots, shoulder);
                break;
        }
    }

    private static bool IsHooved(string code) => code == "feraldeer:feraldeer-caribou" ||
        code.StartsWith("feralpack:deer-", StringComparison.Ordinal) ||
        code.StartsWith("feralpack:gazelle-", StringComparison.Ordinal) ||
        code.StartsWith("feralpack:goat-", StringComparison.Ordinal) ||
        code.StartsWith("feralpack:pig-", StringComparison.Ordinal) ||
        code.StartsWith("feralpack:sheep-", StringComparison.Ordinal);

    private static void FitNeck(Shape garment, ShapeElement[] roots, ShapeElement neck, bool torc, bool scarf)
    {
        var parts = Walk(roots).ToArray();
        var pendant = parts.FirstOrDefault(part => Named(part, "breasts") || Named(part, "pendant"));
        if (!scarf && !torc && pendant == null) return;
        var chain = parts.FirstOrDefault(part => Named(part, "chain") || Named(part, "cube19"));
        var material = (chain == null ? null : Material([chain])) ?? Material(roots);
        if (material == null) return;

        var size = Size(neck);
        var tip = neck.Children?.FirstOrDefault(part => Named(part, "neck2") || part.Name == "Head");
        var tipOrigin = tip?.From;
        bool up = tipOrigin == null || tipOrigin[1] / size[1] >= Math.Abs(tipOrigin[0]) / size[0];
        double length = up ? size[1] : size[0];
        double span = up ? size[0] : size[1];
        double around = size[2];
        var fringe = neck.Children?.FirstOrDefault(part => part.Name == "NeckFringeA");
        // The brisket and the lower fringe need room below the band on short-necked animals.
        double center = length * (up ? scarf ? .39 : .69 : scarf ? .53 : .30);
        double width = Math.Clamp(length * (scarf ? .24 : .049), scarf ? .65 : .15, scarf ? 1.60 : .38);
        double clearance = scarf ? .20 : .11;
        double thickness = scarf ? .19 : .125;
        double surface = -clearance - thickness;
        double start = center - width / 2;
        double end = center + width / 2;
        ShapeElement Band(string name, double low, double high, double left, double right) =>
            up ? Box(name, neck.Name, [low, start, left], [high, end, right], material)
               : Box(name, neck.Name, [start, low, left], [end, high, right], material);

        var output = new List<ShapeElement>
        {
            Band("HoovedCollarOuter", span + clearance, span - surface, surface, around - surface),
            Band("HoovedCollarLeft", -clearance, span + clearance, surface, -clearance),
            Band("HoovedCollarRight", -clearance, span + clearance, around + clearance, around - surface),
        };
        if (torc)
        {
            output.Add(Band("HoovedTorcLeft", surface, -clearance, surface, around * .40));
            output.Add(Band("HoovedTorcRight", surface, -clearance, around * .60, around - surface));
        }
        else
        {
            double throatSurface = fringe == null ? surface : Math.Min(surface, fringe.From![1] - .17);
            output.Add(Band("HoovedCollarThroat", throatSurface, throatSurface + thickness, surface, around - surface));
            if (throatSurface < surface)
            {
                output.Add(Band("HoovedCollarLeftEnd", throatSurface, -clearance, surface, -clearance));
                output.Add(Band("HoovedCollarRightEnd", throatSurface, -clearance, around + clearance, around - surface));
            }
        }

        if (scarf)
        {
            var tail = up
                ? Box("HoovedScarfFold", neck.Name, [surface - .17, start - width * .75, around * .68],
                    [surface + .12, end, around * .92], material, 10)
                : Box("HoovedScarfFold", neck.Name, [start, surface - width * .68, around * .68],
                    [end, surface + .15, around * .92], material, -13);
            output.Add(tail);
        }
        else if (pendant != null)
        {
            double scale = Math.Clamp(around * .18, .40, .78);
            // Place the ornament in front of its band where the original mesh faces outward.
            double underside = fringe == null ? surface : Math.Min(surface, fringe.From![1] - .17);
            var point = up ? new[] { surface - .14, start - scale * 1.58, around / 2 - scale }
                           : new[] { center - scale * .35, underside - scale * 1.65, around / 2 - scale };
            output.Add(Mount(pendant, "HoovedPendant", neck.Name, point, scale, 0));
        }
        garment.Elements = output.ToArray();
        garment.Animations = [];
    }

    private static void FitWaist(Shape garment, ShapeElement[] roots, ShapeElement hips, string item)
    {
        var parts = Walk(roots).ToArray();
        var tails = parts.Where(part => part.Name is "sash-small" or "sash-big").ToArray();
        bool sash = tails.Length == 2;
        bool belt = (item.EndsWith("-belt", StringComparison.Ordinal) || item.Contains("-belt-")) &&
                    !item.Contains("tool-belt") && !item.Contains("jambiya");
        if ((!sash && !belt) || Material(roots) is not { } material) return;
        var size = Size(hips);
        double start = size[0] * .14;
        double width = Math.Clamp(size[0] * (sash ? .25 : .10), .36, 1.8);
        var fleece = FindFleece(hips);
        double pad = sash ? .43 : .33;
        double outer = pad + (sash ? .12 : .09);
        double leftEdge = Math.Min(0, fleece?.Min[2] ?? 0);
        double rightEdge = Math.Max(size[2], fleece?.Max[2] ?? 0);
        double top = Math.Max(size[1], fleece?.Max[1] ?? 0);
        var output = new List<ShapeElement>
        {
            Box("HoovedWaistBack", hips.Name, [start, top + pad, leftEdge - outer],
                [start + width, top + outer, rightEdge + outer], material),
            Box("HoovedWaistBelly", hips.Name, [start, -outer, leftEdge - outer],
                [start + width, -pad, rightEdge + outer], material),
            Box("HoovedWaistLeft", hips.Name, [start, -pad, leftEdge - outer],
                [start + width, top + pad, leftEdge - pad], material),
            Box("HoovedWaistRight", hips.Name, [start, -pad, rightEdge + pad],
                [start + width, top + pad, rightEdge + outer], material),
        };
        if (sash)
        {
            for (int i = 0; i < tails.Length; i++)
            {
                var tail = Mount(tails[i], "HoovedSashTail" + i, hips.Name, [0, 0, 0], 1, 12 + i * 13);
                var bounds = new VisibleBounds();
                bounds.Add(tail, Mat4f.Create());
                if (!bounds.Found) continue;
                var low = bounds.Min;
                var high = bounds.Max;
                SetScale(tail, Math.Min(.8, size[1] * (.30 + i * .08) / Math.Max(.01, high[1] - low[1])));
                Move(tail, start + width * (.35 + .24 * i) - (low[0] + high[0]) * tail.ScaleX / 2,
                    size[1] * (.76 - .05 * i) - high[1] * tail.ScaleY, leftEdge - outer + .06 - high[2] * tail.ScaleZ);
                output.Add(tail);
            }
        }
        else
        {
            var buckle = parts.FirstOrDefault(part => Named(part, "buckle") || Named(part, "front-top"));
            if (buckle != null && Material([buckle]) is { } clasp)
                output.Add(Box("HoovedWaistClasp", hips.Name, [start - .07, top + outer, size[2] * .36],
                    [start + width + .07, top + outer + .14, size[2] * .62], clasp));
        }
        garment.Elements = output.ToArray();
        garment.Animations = [];
    }

    private static void FitTrousers(Shape garment, ShapeElement[] roots, ShapeElement hips, string item)
    {
        if (!item.Contains("pant") && !item.Contains("trouser") && !item.Contains("leggings")) return;
        var source = roots.FirstOrDefault(part => part.StepParentName is "LowerTorso" or "UpperTorso");
        if (source == null || Material([source]) is not { } material) return;
        var size = Size(hips);
        const double ease = .17;
        var flank = Face(source, BlockFacing.NORTH) ?? material;
        var seat = Box("HoovedTrouserSeat", hips.Name, [size[0] * .14, -ease, -ease],
            [size[0] + ease, size[1] + ease, size[2] + ease], flank);
        CopyFaces(source, seat);
        seat.FacesResolved![BlockFacing.UP.Index] = Cloth(flank, flank.Uv.ToArray(), 270);
        garment.Elements = [seat, .. roots.Where(part => part != source)];
    }

    private static void FitTop(Shape garment, ShapeElement[] roots, ShapeElement shoulder, bool coat)
    {
        var front = roots.FirstOrDefault(part => part.StepParentName == shoulder.Name);
        var upper = roots.FirstOrDefault(part => part.StepParentName == "UpperTorso");
        var lower = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (upper == null || lower == null || Material([upper]) is not { } material) return;
        var neckline = Face(upper, BlockFacing.UP);
        var flank = Face(upper, BlockFacing.EAST) ?? material;
        var backFabric = Face(lower, BlockFacing.UP) ?? flank;
        double ease = coat ? .20 : .10;
        var additions = new List<ShapeElement>();
        if (front == null)
        {
            var size = Size(shoulder);
            front = Box("HoovedShirtYoke", shoulder.Name, [size[0] * .20, .04, -ease],
                [size[0] + .15, size[1] + ease, size[2] + ease], material);
            front.FacesResolved![BlockFacing.NORTH.Index] = Face(upper, BlockFacing.NORTH) ?? flank;
            front.FacesResolved[BlockFacing.SOUTH.Index] = Face(upper, BlockFacing.SOUTH) ?? flank;
            additions.Add(front);
        }
        upper.FacesResolved![BlockFacing.UP.Index] = backFabric;
        front.FacesResolved![BlockFacing.UP.Index] = Cloth(flank, flank.Uv.ToArray(), 270);
        if (neckline != null)
            front.FacesResolved[BlockFacing.WEST.Index] = Cloth(neckline, neckline.Uv.ToArray(), 270);
        AddRidgeCover(additions, shoulder, flank, ease);
        if (additions.Count != 0) garment.Elements = [.. roots, .. additions];
    }

    private static void FitCape(Shape garment, ShapeElement[] roots, ShapeElement shoulder,
        ShapeElement back, ShapeElement hips, bool hooded)
    {
        var frontSource = roots.FirstOrDefault(part => part.StepParentName == "UpperTorso");
        var rearSource = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (frontSource == null || rearSource == null) return;
        var cloth = Face(rearSource, BlockFacing.EAST) ?? Material([rearSource]);
        if (cloth == null) return;
        var left = Face(rearSource, BlockFacing.NORTH) ?? cloth;
        var right = Face(rearSource, BlockFacing.SOUTH) ?? cloth;
        var sections = new[] { shoulder, back, hips }.Distinct().ToArray();
        var output = new List<ShapeElement>(roots.Where(part => part != frontSource && part != rearSource));
        float atlasLength = hooded ? 20.5f - cloth.Uv[1] : cloth.Uv[3] - cloth.Uv[1] - .15f;
        if (atlasLength <= 0) return;
        var edge = Cloth(cloth, [cloth.Uv[0] + .5f, cloth.Uv[1] + .5f, cloth.Uv[0] + 1, cloth.Uv[1] + 1], 0);

        for (int i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            var size = Size(section);
            var fleece = FindFleece(section);
            double start = i == 0 ? size[0] * .24 : -.13;
            double top = Math.Max(size[1], fleece?.Max[1] ?? 0);
            double leftEdge = Math.Min(0, fleece?.Min[2] ?? 0) - .32;
            double rightEdge = Math.Max(size[2], fleece?.Max[2] ?? 0) + .32;
            float v0 = cloth.Uv[1] + atlasLength * i / sections.Length;
            float v1 = cloth.Uv[1] + atlasLength * (i + 1) / sections.Length;
            var spine = Box("HoovedCapeSpine" + i, section.Name, [start, top + .25, leftEdge],
                [size[0] + .16, top + .37, rightEdge], edge);
            spine.FacesResolved![BlockFacing.UP.Index] = Cloth(cloth, [cloth.Uv[0], v0, cloth.Uv[2], v1], 270);
            output.Add(spine);
            for (int side = 0; side < 2; side++)
            {
                double z = side == 0 ? leftEdge : rightEdge - .12;
                var drape = Box("HoovedCapeDrape" + i + side, section.Name, [start, size[1] * .38, z],
                    [size[0] + .16, top + .28, z + .12], edge);
                var fabric = side == 0 ? left : right;
                var uv = hooded ? side == 0 ? new[] { 0f, 22, 3.5f, 30.5f } : [21f, 22, 24, 27.5f]
                                : fabric.Uv.ToArray();
                var startU = uv[0];
                var span = uv[2] - startU;
                uv[0] = startU + span * i / sections.Length;
                uv[2] = startU + span * (i + 1) / sections.Length;
                drape.FacesResolved![(side == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH).Index] =
                    Cloth(fabric, uv, side == 0 ? 90 : 270);
                output.Add(drape);
            }
        }
        AddRidgeCover(output, shoulder,
            Cloth(cloth, [cloth.Uv[0], cloth.Uv[1], cloth.Uv[2], cloth.Uv[1] + atlasLength / sections.Length], 270), .30);
        garment.Elements = output.ToArray();
        garment.Animations = [];
    }

    private static void AddRidgeCover(List<ShapeElement> output, ShapeElement shoulder, ShapeElementFace cloth,
        double clearance)
    {
        var ridge = shoulder.Children?.FirstOrDefault(part => part.Name is "Hump" or "HumpFront");
        if (ridge == null) return;
        var size = Size(ridge);
        output.Add(Box("HoovedShoulderRidge", ridge.Name, [-clearance, -.04, -clearance],
            [size[0] + clearance, size[1] + clearance, size[2] + clearance], cloth));
    }

    private static void FitHooves(Shape garment, ShapeElement[] roots, Shape body, bool glove, bool open, bool cuff)
    {
        string anchor = glove ? "LowerArm" : "LowerFoot";
        var additions = new List<ShapeElement>();
        foreach (var root in roots.Where(part => part.StepParentName?.StartsWith(anchor, StringComparison.Ordinal) == true))
        {
            if (body.GetElementByName(root.StepParentName) is not { } leg ||
                Material([root]) is not { } fabric) continue;
            var hoof = Walk(leg.Children ?? []).FirstOrDefault(part => Named(part, "hoof"));
            if (hoof == null) continue;
            var bounds = new VisibleBounds();
            bounds.Add(hoof, Mat4f.Create(), false);
            if (!bounds.Found) continue;
            var lo = bounds.Min;
            var hi = bounds.Max;
            if (!glove)
            {
                var sole = Box("HoovedSole" + hoof.Name, hoof.Name, [lo[0] - .10, lo[1] - .085, lo[2] - .09],
                    [hi[0] + .10, lo[1] + .12, hi[2] + .09], fabric);
                additions.Add(sole);
            }
            var cover = open
                ? Box("HoovedSandalStrap" + hoof.Name, hoof.Name,
                    [lo[0] + (hi[0] - lo[0]) * .52, lo[1] + .08, lo[2] - .13],
                    [lo[0] + (hi[0] - lo[0]) * .72, hi[1] + .10, hi[2] + .13], fabric)
                : Box("HoovedToe" + hoof.Name, hoof.Name, [lo[0] - .095, lo[1] + .04, lo[2] - .09],
                    [hi[0] + .09, hi[1] + .12, hi[2] + .09], fabric);
            CopyFaces(root, cover);
            additions.Add(cover);
            if (cuff && leg.Children?.FirstOrDefault(part => Named(part, "pastern") || Named(part, "armlow")) is { } link)
            {
                var size = Size(link);
                var sleeve = Box("HoovedAnkleCuff" + link.Name, link.Name, [-.11, -.06, -.10],
                    [size[0] + .11, size[1] - .03, size[2] + .10], fabric);
                CopyFaces(root, sleeve);
                additions.Add(sleeve);
            }
        }
        if (additions.Count > 0) garment.Elements = [.. roots, .. additions];
    }

    private static void FitArmJewelry(Shape garment, ShapeElement[] roots, Shape body)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not { } anchor ||
            (!anchor.StartsWith("UpperArm") && !anchor.StartsWith("LowerArm")) ||
            body.GetElementByName(anchor) is not { } leg || Material(roots) is not { } metal) return;
        var size = Size(leg);
        double y = size[1] * .42;
        double width = Math.Clamp(size[1] * .075, .18, .55);
        garment.Elements =
        [
            Box("HoovedCuffFront", leg.Name, [-.18, y, -.18], [-.06, y + width, size[2] + .18], metal),
            Box("HoovedCuffBack", leg.Name, [size[0] + .06, y, -.18], [size[0] + .18, y + width, size[2] + .18], metal),
            Box("HoovedCuffLeft", leg.Name, [-.06, y, -.18], [size[0] + .06, y + width, -.06], metal),
            Box("HoovedCuffRight", leg.Name, [-.06, y, size[2] + .06], [size[0] + .06, y + width, size[2] + .18], metal),
        ];
    }

    private static void FitEmblem(Shape garment, ShapeElement[] roots, ShapeElement chest)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not ("LowerTorso" or "UpperTorso")) return;
        var pin = Walk(roots).FirstOrDefault(part => Named(part, "breasts")) ?? roots[0];
        var size = Size(chest);
        garment.Elements = [Mount(pin, "HoovedShoulderPin", chest.Name, [size[0] * .35, size[1] * .72, -.19], .62, 0, 90)];
    }

    private static void FitPack(Shape garment, ShapeElement[] roots, ShapeElement back, bool glider, bool frontSection)
    {
        if (roots.Length != 1) return;
        var mount = Mount(roots[0], "HoovedStowedPack", back.Name, [0, 0, 0], 1, glider ? -90 : 90);
        if (!glider) mount.RotationX = -90;
        var bounds = new VisibleBounds();
        bounds.Add(mount, Mat4f.Create());
        if (!bounds.Found) return;
        var size = Size(back);
        var lo = bounds.Min;
        var hi = bounds.Max;
        double scale = Math.Min(1, size[0] * (glider ? 1.38 : .97) / Math.Max(.01, hi[0] - lo[0]));
        scale = Math.Min(scale, size[2] * .92 / Math.Max(.01, hi[2] - lo[2]));
        SetScale(mount, scale);
        double coatTop = FindFleece(back)?.Max[1] ?? size[1];
        Move(mount, size[0] * (frontSection ? .81 : .53) - (lo[0] + hi[0]) * scale / 2,
            Math.Max(coatTop, size[1]) - .05 - lo[1] * scale,
            size[2] / 2 - (lo[2] + hi[2]) * scale / 2);
        garment.Elements = [mount];
    }

    private static void SetScale(ShapeElement part, double scale) =>
        part.ScaleX = part.ScaleY = part.ScaleZ = scale;

    private static VisibleBounds? FindFleece(ShapeElement torso)
    {
        var outerCoat = torso.Children?.FirstOrDefault(part => Named(part, "hair"));
        if (outerCoat == null) return null;
        var bounds = new VisibleBounds();
        bounds.Add(outerCoat, Mat4f.Create());
        return bounds.Found ? bounds : null;
    }

    private static ShapeElement Box(string name, string? bone, double[] from, double[] to,
        ShapeElementFace material, double tilt = 0)
    {
        var result = new ShapeElement
        {
            Name = name, StepParentName = bone, From = from, To = to, RotationOrigin = from.ToArray(), RotationZ = tilt,
        };
        Array.Fill(result.FacesResolved!, material);
        return result;
    }

    private static ShapeElement Mount(ShapeElement original, string name, string? bone, double[] point,
        double scale, double pitch, double yaw = 0)
    {
        var local = original.Clone();
        local.StepParentName = null;
        Move(local, -local.From![0], -local.From[1], -local.From[2]);
        return new ShapeElement
        {
            Name = name, StepParentName = bone, From = point, To = point.ToArray(), RotationOrigin = point.ToArray(),
            RotationZ = pitch, RotationY = yaw, ScaleX = scale, ScaleY = scale, ScaleZ = scale, Children = [local],
        };
    }

    private static void Move(ShapeElement part, double x, double y, double z)
    {
        double[] offset = [x, y, z];
        for (int axis = 0; axis < 3; axis++)
        {
            part.From![axis] += offset[axis];
            part.To![axis] += offset[axis];
            if (part.RotationOrigin != null) part.RotationOrigin[axis] += offset[axis];
        }
    }

    private static double[] Size(ShapeElement part) =>
        [part.To![0] - part.From![0], part.To[1] - part.From[1], part.To[2] - part.From[2]];

    private static ShapeElementFace? Face(ShapeElement part, BlockFacing facing) =>
        part.FacesResolved?[facing.Index] is { Enabled: true, Uv.Length: 4 } face && IsMaterial(face) ? face : null;

    private static ShapeElementFace Cloth(ShapeElementFace source, float[] uv, float rotation) => new()
    {
        Texture = source.Texture, Uv = uv, Rotation = rotation,
        Glow = source.Glow, ReflectiveMode = source.ReflectiveMode,
    };

    private static void CopyFaces(ShapeElement source, ShapeElement result)
    {
        foreach (var facing in BlockFacing.ALLFACES)
            if (Face(source, facing) is { } face) result.FacesResolved![facing.Index] = face;
    }

    private static bool Named(ShapeElement part, string name) =>
        part.Name?.Contains(name, StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsMaterial(ShapeElementFace face) => face.Texture is { Length: > 0 } texture &&
        !texture.EndsWith("seraph", StringComparison.OrdinalIgnoreCase) &&
        !texture.EndsWith("null", StringComparison.OrdinalIgnoreCase);

    private static ShapeElementFace? Material(IEnumerable<ShapeElement> roots) => Walk(roots)
        .SelectMany(part => part.FacesResolved ?? [])
        .FirstOrDefault(face => face is { Enabled: true, Uv.Length: 4 } && IsMaterial(face));

    private static IEnumerable<ShapeElement> Walk(IEnumerable<ShapeElement> roots)
    {
        foreach (var root in roots)
        {
            yield return root;
            if (root.Children == null) continue;
            foreach (var child in Walk(root.Children)) yield return child;
        }
    }

    private sealed class VisibleBounds
    {
        public double[] Min { get; } = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        public double[] Max { get; } = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        public bool Found => double.IsFinite(Min[0]);

        public void Add(ShapeElement part, float[] parent, bool transform = true)
        {
            var matrix = Mat4f.Create();
            if (transform) Mat4f.Mul(matrix, parent, part.GetLocalTransformMatrix(0));
            var size = Size(part);
            if (size.Any(length => length > 0) && part.FacesResolved?.Any(face => face is { Enabled: true } &&
                !string.IsNullOrEmpty(face.Texture) && !face.Texture.EndsWith("null", StringComparison.Ordinal)) == true)
            {
                for (int point = 0; point < 8; point++)
                {
                    double x = (point & 1) == 0 ? 0 : size[0];
                    double y = (point & 2) == 0 ? 0 : size[1];
                    double z = (point & 4) == 0 ? 0 : size[2];
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double value = matrix[axis] * x + matrix[4 + axis] * y +
                            matrix[8 + axis] * z + matrix[12 + axis] * 16;
                        Min[axis] = Math.Min(Min[axis], value);
                        Max[axis] = Math.Max(Max[axis], value);
                    }
                }
            }
            if (part.Children == null) return;
            foreach (var child in part.Children) Add(child, matrix);
        }
    }
}

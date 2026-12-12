using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Bears;

public sealed class BearWardrobeSystem : ModSystem
{
    private const string Clothing = "entity/humanoid/seraph/clothing/";
    private const string PlateBody = "entity/humanoid/seraph/armor/plate/body";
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
        string? model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (model?.StartsWith("feralbear:", StringComparison.Ordinal) != true ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location ||
            body.GetElementByName("UpperTorso") is not { } chest ||
            body.GetElementByName("LowerTorso") is not { } back ||
            body.GetElementByName("abdomen") is not { } hips ||
            body.GetElementByName("Neck") is not { } neck) return;

        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, glider);
            return;
        }
        if (path == "item/bag/quiver-attached")
        {
            FitQuiver(garment, roots, back);
            return;
        }
        if (slot is not ItemSlotCharacter dress) return;
        if (path == PlateBody && dress.Type == EnumCharacterDressType.ArmorBody)
        {
            FitPlateBack(roots);
            return;
        }
        if (!path.StartsWith(Clothing, StringComparison.Ordinal)) return;

        switch (dress.Type)
        {
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf"):
                FitNeck(garment, roots, neck, false, true);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape") || item.Path.Contains("cloak"):
                FitCape(garment, roots, chest, back, hips, item.Path == "clothes-shoulder-hooded-cape");
                break;
            case EnumCharacterDressType.UpperBody:
            case EnumCharacterDressType.UpperBodyOver:
                FitTop(roots);
                break;
            case EnumCharacterDressType.LowerBody when item.Path.Contains("pant") ||
                item.Path.Contains("trouser") || item.Path.Contains("leggings"):
                FitTrousers(garment, roots, hips);
                break;
            case EnumCharacterDressType.Waist:
                FitWaist(garment, roots, hips, item.Path);
                break;
            case EnumCharacterDressType.Neck:
                FitNeck(garment, roots, neck, item.Path.Contains("torc"), item.Path.Contains("scarf"));
                break;
            case EnumCharacterDressType.Foot when item.Path.Contains("boot") || item.Path.Contains("shoe") ||
                item.Path.Contains("sandal") || item.Path.Contains("slipper"):
                FitPaws(garment, roots, body, false, item.Path.Contains("sandal"));
                break;
            case EnumCharacterDressType.Hand when item.Path.Contains("glove"):
                FitPaws(garment, roots, body, true, false);
                break;
            case EnumCharacterDressType.Arm when item.Path is "clothes-arm-bronze-bracelet" or
                "clothes-arm-copper-bracelet" or "clothes-arm-silver-bracelet" or "clothes-arm-bronze-armlet":
                FitCuff(garment, roots, body);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitPin(garment, roots, chest);
                break;
        }
    }

    private static void FitTop(ShapeElement[] roots)
    {
        var front = roots.FirstOrDefault(part => part.StepParentName == "UpperTorso");
        var middle = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (front == null || middle == null ||
            Face(front, BlockFacing.UP) is not { } neckline ||
            Face(front, BlockFacing.EAST) is not { } cloth ||
            Face(middle, BlockFacing.UP) is not { } back || neckline.Texture != cloth.Texture) return;

        // The bears face positive Z. The top of the Seraph panel contains the neck cutout.
        front.FacesResolved![BlockFacing.UP.Index] = Surface(cloth, cloth.Uv.ToArray(), 90);
        front.FacesResolved[BlockFacing.SOUTH.Index] = Surface(neckline, neckline.Uv.ToArray(), 180);
        middle.FacesResolved![BlockFacing.UP.Index] = Surface(back, back.Uv.ToArray(), 180);
    }

    private static void FitPlateBack(ShapeElement[] roots)
    {
        var shoulder = roots.FirstOrDefault(part => part.Name == "ArmorUpperTorso");
        var back = roots.FirstOrDefault(part => part.Name == "ArmorLowerTorso");
        if (shoulder == null || back == null ||
            Face(back, BlockFacing.UP) is not { } opening ||
            Face(back, BlockFacing.NORTH) is not { } plate || opening.Texture != plate.Texture) return;

        // Preserve the platework on the shoulders and use the reverse plate across the spine.
        back.FacesResolved![BlockFacing.UP.Index] = Surface(plate, plate.Uv.ToArray(), 180);
        shoulder.FacesResolved![BlockFacing.SOUTH.Index] = Surface(opening, opening.Uv.ToArray(), 180);
    }

    private static void FitCape(Shape garment, ShapeElement[] roots, ShapeElement chest,
        ShapeElement back, ShapeElement hips, bool hooded)
    {
        var front = roots.FirstOrDefault(part => part.StepParentName == "UpperTorso");
        var rear = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (front == null || rear == null || (Face(rear, BlockFacing.EAST) ?? Material([rear])) is not { } cloth) return;
        var left = Face(rear, BlockFacing.WEST) ?? cloth;
        var right = Face(rear, BlockFacing.EAST) ?? cloth;
        var sections = new[] { chest, back, hips };
        var output = new List<ShapeElement>(roots.Where(part => part != front && part != rear));
        float firstV = cloth.Uv[1];
        float length = (hooded ? 20.5f : cloth.Uv[3] - .15f) - firstV;
        if (length <= 0) return;
        var hem = Surface(cloth, [cloth.Uv[0] + .5f, firstV + .5f, cloth.Uv[0] + .9f, firstV + .9f], 0);

        for (int i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            var size = Size(section);
            double z0 = -.14;
            double z1 = size[2] * (i == 0 ? .68 : i == 1 ? 1 : .79) + .15;
            double seam = i == 1 ? Math.Clamp((Size(hips)[0] - size[0]) * .38, 0, .55) : 0;
            double edge = .25 + seam;
            float v0 = firstV + length * i / 3;
            float v1 = firstV + length * (i + 1) / 3;
            var top = Box("BearCapeTop" + i, section.Name, [-edge, size[1] + .25, z0],
                [size[0] + edge, size[1] + .36, z1], hem);
            top.FacesResolved![BlockFacing.UP.Index] = Surface(cloth, [cloth.Uv[0], v0, cloth.Uv[2], v1], 180);
            output.Add(top);
            for (int side = 0; side < 2; side++)
            {
                double x = side == 0 ? -edge : size[0] + edge - .11;
                var panel = Box($"BearCapeSide{i}-{side}", section.Name, [x, size[1] * .48, z0 - seam],
                    [x + .11, size[1] + .26, z1 + seam], hem);
                var fabric = side == 0 ? left : right;
                var uv = hooded ? side == 0 ? new[] { 0f, 22f, 3.5f, 30.5f } : [21f, 22f, 24f, 27.5f]
                                : fabric.Uv.ToArray();
                float start = uv[0];
                float span = uv[2] - start;
                uv[0] = start + span * i / 3;
                uv[2] = start + span * (i + 1) / 3;
                panel.FacesResolved![(side == 0 ? BlockFacing.WEST : BlockFacing.EAST).Index] =
                    Surface(fabric, uv, side == 0 ? 90 : 270);
                output.Add(panel);
            }
        }
        garment.Elements = output.ToArray();
        garment.Animations = [];
    }

    private static void FitNeck(Shape garment, ShapeElement[] roots, ShapeElement neck, bool torc, bool scarf)
    {
        var pieces = Walk(roots).ToArray();
        var pendant = pieces.FirstOrDefault(part => Named(part, "breasts") || Named(part, "pendant"));
        if (!scarf && !torc && pendant == null) return;
        var chain = pieces.FirstOrDefault(part => Named(part, "chain") || Named(part, "cube19"));
        var fabric = (chain == null ? null : Material([chain])) ?? Material(roots);
        if (fabric == null) return;

        var s = Size(neck);
        double center = s[2] * (scarf ? .47 : .70);
        double width = Math.Clamp(s[2] * (scarf ? .21 : .045), scarf ? .62 : .15, scarf ? 1.8 : .41);
        double inside = scarf ? .21 : .14;
        double outside = inside + (scarf ? .19 : .13);
        double start = center - width / 2;
        double end = center + width / 2;
        ShapeElement Band(string name, double x0, double y0, double x1, double y1) =>
            Box(name, neck.Name, [x0, y0, start], [x1, y1, end], fabric);
        var parts = new List<ShapeElement>
        {
            Band("BearCollarTop", -outside, s[1] + inside, s[0] + outside, s[1] + outside),
            Band("BearCollarLeft", -outside, -inside, -inside, s[1] + inside),
            Band("BearCollarRight", s[0] + inside, -inside, s[0] + outside, s[1] + inside),
        };
        if (torc)
        {
            parts.Add(Band("BearTorcLeft", -outside, -outside, s[0] * .41, -inside));
            parts.Add(Band("BearTorcRight", s[0] * .59, -outside, s[0] + outside, -inside));
        }
        else
            parts.Add(Band("BearCollarThroat", -outside, -outside, s[0] + outside, -inside));

        if (scarf)
        {
            var endFold = Box("BearScarfFold", neck.Name, [s[0] * .15, -outside - width * .52, start - width * .40],
                [s[0] * .37, -inside, end + width * .18], fabric);
            endFold.RotationX = 12;
            parts.Add(endFold);
        }
        else if (pendant != null)
        {
            // The Seraph chain inside the ornament group reaches down a standing chest.
            // Reuse the ornament itself when the shape contains it as a separate part.
            var ornament = pendant.Children?.FirstOrDefault(part =>
                part.Name == "gem-MID" || part.Name?.StartsWith("pendant", StringComparison.OrdinalIgnoreCase) == true);
            double scale = Math.Clamp(s[0] * .113, .45, .82);
            var mount = Mount(ornament ?? pendant, "BearPendant", neck.Name, scale, 0, 82);
            var bounds = Bounds.Of(mount);
            if (bounds.Found)
            {
                double drop = Math.Clamp(s[1] * .13, .35, .92);
                double pin = Math.Clamp(s[0] * .031, .13, .26);
                parts.Add(Box("BearPendantLink", neck.Name,
                    [s[0] / 2 - pin / 2, -outside - drop, center - pin / 2],
                    [s[0] / 2 + pin / 2, -inside, end + pin / 2], fabric));
                Move(mount, s[0] / 2 - (bounds.Min[0] + bounds.Max[0]) / 2,
                    -outside - drop - bounds.Max[1] + .06, end + .025 - bounds.Min[2]);
                parts.Add(mount);
            }
        }
        garment.Elements = parts.ToArray();
        garment.Animations = [];
    }

    private static void FitTrousers(Shape garment, ShapeElement[] roots, ShapeElement hips)
    {
        var rearPanel = roots.FirstOrDefault(part => part.StepParentName == "LowerTorso");
        if (rearPanel == null || Material([rearPanel]) is not { } cloth) return;
        var s = Size(hips);
        double lip = Math.Clamp(s[0] * .026, .12, .29);
        var side = Face(rearPanel, BlockFacing.EAST) ?? Face(rearPanel, BlockFacing.NORTH) ?? cloth;
        var seat = Box("BearTrouserSeat", hips.Name, [-lip, -lip, -lip], [s[0] + lip, s[1] + lip, s[2] * .69], side);
        CopyFaces(rearPanel, seat);
        seat.FacesResolved![BlockFacing.UP.Index] = Surface(side, side.Uv.ToArray(), 180);
        garment.Elements = [seat, .. roots.Where(part => part != rearPanel)];
    }

    private static void FitWaist(Shape garment, ShapeElement[] roots, ShapeElement hips, string item)
    {
        var pieces = Walk(roots).ToArray();
        var tails = pieces.Where(part => part.Name is "sash-small" or "sash-big").ToArray();
        bool sash = tails.Length == 2;
        bool belt = item.EndsWith("-belt", StringComparison.Ordinal) && !item.Contains("tool-belt") &&
            !item.Contains("jambiya");
        if ((!sash && !belt) || Material(roots) is not { } cloth) return;
        var s = Size(hips);
        double width = Math.Clamp(s[2] * (sash ? .18 : .08), .33, 1.55);
        double d0 = Math.Clamp(s[0] * (sash ? .045 : .036), .29, .54);
        double d1 = d0 + (sash ? .16 : .12);
        double start = s[2] * .65 - width / 2;
        double end = start + width;
        ShapeElement Band(string name, double x0, double y0, double x1, double y1, ShapeElementFace material) =>
            Box(name, hips.Name, [x0, y0, start], [x1, y1, end], material);
        var parts = new List<ShapeElement>
        {
            Band("BearWaistBack", -d1, s[1] + d0, s[0] + d1, s[1] + d1, cloth),
            Band("BearWaistBelly", -d1, -d1, s[0] + d1, -d0, cloth),
            Band("BearWaistLeft", -d1, -d0, -d0, s[1] + d0, cloth),
            Band("BearWaistRight", s[0] + d0, -d0, s[0] + d1, s[1] + d0, cloth),
        };
        if (sash)
        {
            for (int i = 0; i < tails.Length; i++)
            {
                var tail = Mount(tails[i], "BearSashTail" + i, hips.Name, 1, 0, 90);
                tail.RotationX = 11 + 8 * i;
                var b = Bounds.Of(tail);
                if (!b.Found) continue;
                double scale = Math.Min(.78, s[1] * (.27 + i * .08) / Math.Max(.01, b.Max[1] - b.Min[1]));
                SetScale(tail, scale);
                Move(tail, s[0] + d1 - b.Min[0] * scale, s[1] * (.77 - .05 * i) - b.Max[1] * scale,
                    start + width * (.38 + .22 * i) - (b.Max[2] + b.Min[2]) * scale / 2);
                parts.Add(tail);
            }
        }
        else if (pieces.FirstOrDefault(part => Named(part, "buckle") || Named(part, "front-top")) is { } buckle &&
                 Material([buckle]) is { } metal)
            parts.Add(Band("BearBuckle", s[0] * .38, s[1] + d1, s[0] * .62, s[1] + d1 + .16, metal));
        garment.Elements = parts.ToArray();
        garment.Animations = [];
    }

    private static void FitPaws(Shape garment, ShapeElement[] roots, Shape body, bool glove, bool open)
    {
        string slot = glove ? "LowerArm" : "LowerFoot";
        var parts = new List<ShapeElement>();
        foreach (var sleeve in roots.Where(part => part.StepParentName?.StartsWith(slot, StringComparison.Ordinal) == true))
        {
            if (body.GetElementByName(sleeve.StepParentName) is not { } leg ||
                Material([sleeve]) is not { } material ||
                leg.Children?.FirstOrDefault(part => part.Name is "L front foot" or "R front paw" or
                    "L back paw" or "R back paw") is not { } paw) continue;
            var s = Size(paw);
            double ease = Math.Clamp(s[0] * .045, .10, .22);
            if (!glove)
                parts.Add(Box("BearSole" + paw.Name, paw.Name, [-ease, -ease, -.10],
                    [s[0] + ease, .10, s[2] + ease], material));
            var cover = open
                ? Box("BearSandalStrap" + paw.Name, paw.Name, [-ease, .06, s[2] * .48],
                    [s[0] + ease, s[1] + .12, s[2] * .68], material)
                : Box("BearPawCover" + paw.Name, paw.Name, [-ease, .02, -.09],
                    [s[0] + ease, s[1] + ease, s[2] + .06], material);
            CopyFaces(sleeve, cover);
            parts.Add(cover);
            if (open || paw.Children == null) continue;

            // The toes extend past the paw cuboid and move on separate joints.
            // Cover their roots and leave the separate claw meshes visible.
            var toeMaterial = Face(cover, BlockFacing.UP) ?? material;
            foreach (var toe in paw.Children.Where(part => part.Name?.StartsWith("toe ", StringComparison.Ordinal) == true))
            {
                var t = Size(toe);
                double seam = Math.Clamp(t[0] * .04, .035, .07);
                parts.Add(Box("BearToeCover " + toe.Name, toe.Name, [-seam, -seam, 0],
                    [t[0] + seam, t[1] + seam, t[2] - .035], toeMaterial));
            }
        }
        if (parts.Count > 0) garment.Elements = [.. roots, .. parts];
    }

    private static void FitCuff(Shape garment, ShapeElement[] roots, Shape body)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not { } anchor ||
            (!anchor.StartsWith("UpperArm", StringComparison.Ordinal) && !anchor.StartsWith("LowerArm", StringComparison.Ordinal)) ||
            body.GetElementByName(anchor) is not { } leg || Material(roots) is not { } metal) return;
        var s = Size(leg);
        double y = s[1] * .34;
        double top = y + Math.Clamp(s[1] * .062, .17, .65);
        garment.Elements =
        [
            Box("BearCuffLeft", anchor, [-.18, y, -.18], [-.04, top, s[2] + .18], metal),
            Box("BearCuffRight", anchor, [s[0] + .04, y, -.18], [s[0] + .18, top, s[2] + .18], metal),
            Box("BearCuffFront", anchor, [-.04, y, s[2] + .04], [s[0] + .04, top, s[2] + .18], metal),
            Box("BearCuffBack", anchor, [-.04, y, -.18], [s[0] + .04, top, -.04], metal),
        ];
    }

    private static void FitPin(Shape garment, ShapeElement[] roots, ShapeElement chest)
    {
        if (roots.Length != 1 || roots[0].StepParentName is not ("LowerTorso" or "UpperTorso")) return;
        var piece = Walk(roots).FirstOrDefault(part => Named(part, "breasts")) ?? roots[0];
        var s = Size(chest);
        var pin = Mount(piece, "BearShoulderPin", chest.Name, Math.Clamp(s[0] * .069, .5, .87), 0, 90);
        var b = Bounds.Of(pin);
        if (!b.Found) return;
        Move(pin, s[0] * .79 - (b.Min[0] + b.Max[0]) / 2, s[1] * .72 - (b.Min[1] + b.Max[1]) / 2,
            s[2] + .13 - b.Min[2]);
        garment.Elements = [pin];
    }

    private static void FitPack(Shape garment, ShapeElement[] roots, ShapeElement back, bool glider)
    {
        if (roots.Length != 1) return;
        var mount = Mount(roots[0], "BearStowedPack", back.Name, 1, 0, 0);
        mount.RotationX = glider ? 90 : -90;
        var b = Bounds.Of(mount);
        if (!b.Found) return;
        var s = Size(back);
        double scale = Math.Min(1, s[0] * .76 / Math.Max(.01, b.Max[0] - b.Min[0]));
        scale = Math.Min(scale, s[2] * (glider ? 1.21 : .90) / Math.Max(.01, b.Max[2] - b.Min[2]));
        SetScale(mount, scale);
        Move(mount, s[0] / 2 - (b.Min[0] + b.Max[0]) * scale / 2,
            s[1] - .04 - b.Min[1] * scale, s[2] * .58 - (b.Min[2] + b.Max[2]) * scale / 2);
        garment.Elements = [mount];
    }

    private static void FitQuiver(Shape garment, ShapeElement[] roots, ShapeElement back)
    {
        if (roots.Length != 1) return;
        var mount = Mount(roots[0], "BearQuiver", back.Name, 1, 0, 90);
        mount.RotationX = -24;
        var bounds = Bounds.Of(mount);
        if (!bounds.Found) return;
        var s = Size(back);
        double scale = Math.Min(.92, s[2] * .82 / Math.Max(.01, bounds.Max[2] - bounds.Min[2]));
        scale = Math.Min(scale, s[1] * .55 / Math.Max(.01, bounds.Max[1] - bounds.Min[1]));
        SetScale(mount, scale);
        Move(mount, s[0] + .06 - bounds.Min[0] * scale,
            s[1] * .75 - (bounds.Min[1] + bounds.Max[1]) * scale / 2,
            s[2] * .58 - (bounds.Min[2] + bounds.Max[2]) * scale / 2);
        garment.Elements = [mount];
    }

    private static ShapeElement Box(string name, string? bone, double[] from, double[] to, ShapeElementFace material)
    {
        var part = new ShapeElement { Name = name, StepParentName = bone, From = from, To = to,
            RotationOrigin = from.ToArray() };
        Array.Fill(part.FacesResolved!, material);
        return part;
    }

    private static ShapeElement Mount(ShapeElement original, string name, string? bone, double scale,
        double roll, double yaw)
    {
        var local = original.Clone();
        local.StepParentName = null;
        Move(local, -local.From![0], -local.From[1], -local.From[2]);
        return new ShapeElement
        {
            Name = name, StepParentName = bone, From = [0, 0, 0], To = [0, 0, 0], RotationOrigin = [0, 0, 0],
            RotationZ = roll, RotationY = yaw, ScaleX = scale, ScaleY = scale, ScaleZ = scale, Children = [local],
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

    private static void SetScale(ShapeElement part, double scale) => part.ScaleX = part.ScaleY = part.ScaleZ = scale;

    private static double[] Size(ShapeElement part) =>
        [part.To![0] - part.From![0], part.To[1] - part.From[1], part.To[2] - part.From[2]];

    private static bool Named(ShapeElement part, string name) =>
        part.Name?.Contains(name, StringComparison.OrdinalIgnoreCase) == true;

    private static bool Visible(ShapeElementFace face) => face.Texture is { Length: > 0 } texture &&
        !texture.EndsWith("null", StringComparison.OrdinalIgnoreCase);

    private static bool Fabric(ShapeElementFace face) => Visible(face) &&
        !face.Texture!.EndsWith("seraph", StringComparison.OrdinalIgnoreCase);

    private static ShapeElementFace? Face(ShapeElement part, BlockFacing direction) =>
        part.FacesResolved?[direction.Index] is { Enabled: true, Uv.Length: 4 } face && Fabric(face) ? face : null;

    private static ShapeElementFace Surface(ShapeElementFace face, float[] uv, float rotation) => new()
    {
        Texture = face.Texture, Uv = uv, Rotation = rotation, Enabled = face.Enabled,
        Glow = face.Glow, ReflectiveMode = face.ReflectiveMode,
    };

    private static void CopyFaces(ShapeElement source, ShapeElement result)
    {
        foreach (var facing in BlockFacing.ALLFACES)
            if (Face(source, facing) is { } face) result.FacesResolved![facing.Index] = face;
    }

    private static ShapeElementFace? Material(IEnumerable<ShapeElement> parts) => Walk(parts)
        .SelectMany(part => part.FacesResolved ?? [])
        .FirstOrDefault(face => face is { Enabled: true, Uv.Length: 4 } && Fabric(face));

    private static IEnumerable<ShapeElement> Walk(IEnumerable<ShapeElement> roots)
    {
        foreach (var part in roots)
        {
            yield return part;
            if (part.Children == null) continue;
            foreach (var child in Walk(part.Children)) yield return child;
        }
    }

    private sealed class Bounds
    {
        public double[] Min { get; } = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        public double[] Max { get; } = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        public bool Found => double.IsFinite(Min[0]);

        public static Bounds Of(ShapeElement root)
        {
            var bounds = new Bounds();
            bounds.Include(root, Mat4f.Create());
            return bounds;
        }

        private void Include(ShapeElement part, float[] parent)
        {
            var matrix = Mat4f.Create();
            Mat4f.Mul(matrix, parent, part.GetLocalTransformMatrix(0));
            if (part.FacesResolved?.Any(face => face is { Enabled: true } && Visible(face)) == true)
            {
                var size = Size(part);
                for (int corner = 0; corner < 8; corner++)
                {
                    double x = (corner & 1) == 0 ? 0 : size[0];
                    double y = (corner & 2) == 0 ? 0 : size[1];
                    double z = (corner & 4) == 0 ? 0 : size[2];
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
            foreach (var child in part.Children) Include(child, matrix);
        }
    }
}

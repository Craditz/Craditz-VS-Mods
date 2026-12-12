using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Compatibility;

public sealed partial class CompatWardrobeSystem : ModSystem
{
    private const string Clothes = "entity/humanoid/seraph/clothing/";

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override double ExecuteOrder() => 0.37;
    public override void StartClientSide(ICoreClientAPI api) => WearablesTesselatorBehavior.BeforeWearableShapeAttached += Fit;
    public override void Dispose()
    {
        WearablesTesselatorBehavior.BeforeWearableShapeAttached -= Fit;
        base.Dispose();
    }

    private static void Fit(WearablesTesselatorBehavior renderer, IInventory inventory, ItemSlot slot,
        ref Shape body, ref string[] hidden, ref Shape? garment, ref CompositeShape? source)
    {
        var code = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (code is null || !Models.Contains(code) || garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } asset) return;
        string model = code["feralpack:".Length..];
        var lower = GetSolid(body, "LowerTorso");
        var upper = GetSolid(body, "UpperTorso");
        bool ray = model == "feverstone-stingray";
        bool fish = ray || model is "feverstone-bullshark" or "feverstone-hammerhead";
        bool griffon = model == "feverstone-griffon";
        bool bird = IsBird(model);
        bool drake = model == "draconis-cuprocaudus-test";
        bool horse = model is "feverstone-donkey" or "feverstone-quarter" or "feverstone-shire";
        bool snail = model is "critter-snail" or "critter-helix-snail";
        bool crab = model == "critter-crab";
        bool tortoise = model == "hieronymus-new-world-giant-tortoises";
        var torso = lower ?? upper ?? (ray ? GetSolid(body, "Cube5", "Head") : GetSolid(body, "FrontBody", "Chest"));
        if (torso == null) return;
        var back = horse ? GetSolid(body, "MidBody", "back") ?? torso :
            (tortoise || snail) ? upper ?? torso : torso;
        string path = asset.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];

        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            // The Ferus bag models already use their own calibrated mount.
            if (model == "equus-ferus" && !glider) return;
            if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, glider, inventory.GetSlotId(slot),
                    fish && !ray ? .31 : griffon ? .58 : .52,
                    fish || bird || griffon || snail ? .52 : .81,
                    tortoise ? .22 : .12);
            return;
        }

        if (path == "item/bag/quiver-attached")
        {
            FitFlankItem(garment, roots, back, true, inventory.GetSlotId(slot));
            return;
        }

        var head = GetSolid(body, "Head", "HeadStorage", "Headframe", "DraconisCuprocaudus_UpperJaw");
        if (path.StartsWith("entity/humanoid/seraph/armor/", StringComparison.Ordinal))
        {
            if (item.Path.StartsWith("armor-head-", StringComparison.Ordinal) && (fish || drake || griffon || bird || snail || crab))
                FitHeadwear(garment, roots, head ?? torso, true, fish || snail || crab);
            else if (item.Path.StartsWith("armor-legs-", StringComparison.Ordinal) && fish)
                FitLimbBands(garment, roots, body, Fins(ray, false), "CompatFinArmor", .53, .73, .21);
            else if (item.Path.StartsWith("armor-body-", StringComparison.Ordinal) && (fish || snail || crab))
                FitBackPlate(garment, roots, back);
            return;
        }

        if (slot is not ItemSlotCharacter dress || !path.StartsWith(Clothes, StringComparison.Ordinal)) return;
        switch (dress.Type)
        {
            case EnumCharacterDressType.UpperBody when HasCanidStyleTorso(model):
            case EnumCharacterDressType.UpperBodyOver when HasCanidStyleTorso(model):
                FitShirtNeckline(roots);
                break;
            case EnumCharacterDressType.Neck:
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf", StringComparison.Ordinal):
                var neck = GetSolid(body, "Neck", "NeckMid", "Neckbase");
                if (neck != null) FitCollar(garment, roots, neck, item.Path);
                else if (fish && !ray && upper != null) FitCollar(garment, roots, upper, item.Path, 0);
                else if (bird) FitCollar(garment, roots, upper ?? head ?? torso, item.Path, 1);
                else FitCollar(garment, roots, torso, item.Path, 0);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape", StringComparison.Ordinal) ||
                                                       item.Path.Contains("cloak", StringComparison.Ordinal):
                var rear = model == "equus-ferus" ? GetSolid(body, "Hind") :
                    horse ? back != torso ? back : null :
                    bird || fish || drake || griffon || tortoise || snail ? null : upper != torso ? upper : null;
                var capeBack = tortoise || snail ? back : torso;
                FitCape(garment, roots, capeBack, rear, fish || bird || griffon || drake ? .14 : 0,
                    fish || griffon || tortoise || snail ? .86 : 1, fish || ray || griffon ? .27 : .57);
                break;
            case EnumCharacterDressType.Waist when item.Path.Contains("sash", StringComparison.Ordinal) ||
                                                    item.Path.Contains("belt", StringComparison.Ordinal):
                FitBand(garment, roots, bird || fish || horse ? back : upper ?? torso, "CompatWaistBand", 0, .56, .77, .14);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitFlankItem(garment, roots, torso, false, 0);
                break;
            case EnumCharacterDressType.Head when fish || bird || drake || griffon || crab || snail:
                FitHeadwear(garment, roots, head ?? (snail ? back : torso), false, fish || snail || crab);
                break;
            case EnumCharacterDressType.Hand when bird || fish || crab:
            case EnumCharacterDressType.Arm when item.Path.EndsWith("-bracelet", StringComparison.Ordinal):
                bool bracelet = dress.Type == EnumCharacterDressType.Arm;
                string[] arms = fish ? Fins(ray, true) : bird || griffon ? ["UpperArmL", "UpperArmR"] : ["LowerArmL", "LowerArmR"];
                FitLimbBands(garment, roots, body, bracelet ? arms.Take(1) : arms,
                    bracelet ? "CompatBracelet" : "CompatGlove", .18, bracelet ? .32 : .45, .14);
                break;
            case EnumCharacterDressType.Foot when bird || fish || horse || tortoise || crab || model == "wolftaming-corgi":
                bool sandal = item.Path.Contains("sandal", StringComparison.Ordinal);
                FitLimbBands(garment, roots, body, fish ? Fins(ray, false) : Feet(body, model),
                    "CompatFootwear", fish ? .56 : .07, fish ? .76 : sandal ? .40 : .72, sandal ? .11 : .17);
                break;
        }
    }

    private static bool HasCanidStyleTorso(string model) => model.StartsWith("cats-", StringComparison.Ordinal) ||
        model.StartsWith("wolftaming-", StringComparison.Ordinal) || model.StartsWith("jimothy-", StringComparison.Ordinal) ||
        model is "feralfox-foxsocks" or "feverstone-direwolf" or "feverstone-direwolf-pup";

    private static void FitShirtNeckline(ShapeElement[] roots)
    {
        var front = SourcePart(roots, "LowerTorso");
        var rear = SourcePart(roots, "UpperTorso");
        if (front == null || rear == null || Face(rear, BlockFacing.UP) is not { } opening ||
            Face(rear, BlockFacing.EAST) is not { } cloth || opening.Texture != cloth.Texture ||
            Face(front, BlockFacing.UP) is not { } back) return;
        front.FacesResolved![BlockFacing.UP.Index] = Surface(cloth, cloth.Uv.ToArray(), 270);
        front.FacesResolved[BlockFacing.WEST.Index] = Surface(opening, opening.Uv.ToArray(), 270);
        rear.FacesResolved![BlockFacing.UP.Index] = back;
    }

    private static ShapeElement? GetSolid(Shape body, params string[] names)
    {
        foreach (string name in names)
        {
            if (body.GetElementByName(name) is { } part && Size(part).All(size => size > .05)) return part;
        }
        return null;
    }

    private static ShapeElement? SourcePart(ShapeElement[] roots, string name) =>
        roots.FirstOrDefault(part => part.StepParentName == name && Material([part]) != null);

    private static void ApplyFit(Shape garment, ShapeElement[] fitted)
    {
        if (fitted.Length == 0) return;
        if (garment.Animations is { Length: > 0 } animations)
        {
            var originalNames = Walk(garment.Elements).Select(part => part.Name).ToHashSet(StringComparer.Ordinal);
            var fittedNames = Walk(fitted).Select(part => part.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var clip in animations)
            foreach (var frame in clip.KeyFrames ?? [])
            foreach (var name in frame.Elements?.Keys.AsEnumerable() ?? [])
            {
                if (originalNames.Contains(name) && !fittedNames.Contains(name)) return;
            }
        }
        garment.Elements = fitted;
    }

    private static double Extent(Bounds bounds, int axis) => Math.Max(.01, bounds.Max[axis] - bounds.Min[axis]);
    private static double Center(Bounds bounds, int axis) => (bounds.Min[axis] + bounds.Max[axis]) / 2;

    private static void FitPack(Shape garment, ShapeElement[] roots, ShapeElement torso, bool glider, int slot,
        double at = .54, double length = .81, double clearance = .16)
    {
        if (roots.Length != 1) return;
        var local = roots[0];
        if (!glider)
        {
            local = local.Clone();
            local.RotationX = local.RotationY = local.RotationZ = 0;
        }
        var pack = Mount(local, "CompatStowedPack" + slot, torso.Name, 1, glider ? 90 : -90, 0);
        if (!glider) pack.RotationX = -90;
        var bounds = Bounds.Of(pack);
        if (!bounds.Found) return;
        var size = Size(torso);
        double scale = Math.Min(1, size[0] * (glider ? length * 1.25 : length) / Extent(bounds, 0));
        scale = Math.Min(scale, size[2] * .84 / Extent(bounds, 2));
        SetScale(pack, scale);
        Move(pack, size[0] * at - Center(bounds, 0) * scale,
            size[1] + clearance - bounds.Min[1] * scale, size[2] * .5 - Center(bounds, 2) * scale);
        ApplyFit(garment, [pack]);
    }

    private static ShapeElement Band(string name, ShapeElement support, ShapeElement source, ShapeElementFace fabric,
        int axis, double start, double end, double padding)
    {
        var dims = Size(support);
        padding = Math.Min(padding, dims.Min() * .23);
        double[] from = [-padding, -padding, -padding];
        var to = dims.Select(dimension => dimension + padding).ToArray();
        from[axis] += dims[axis] * start;
        to[axis] -= dims[axis] * (1 - end);
        var band = Box(name, support.Name, from, to, fabric);
        CopyFaces(source, band);
        return band;
    }

    private static void FitBand(Shape garment, ShapeElement[] roots, ShapeElement support, string name,
        int axis, double start, double end, double padding)
    {
        if (Material(roots) is { } fabric) ApplyFit(garment, [Band(name, support, roots[0], fabric, axis, start, end, padding)]);
    }

    private static void FitCollar(Shape garment, ShapeElement[] roots, ShapeElement support, string clothing,
        int? fitAxis = null)
    {
        if (Material(roots) is not { } fabric) return;
        var size = Size(support);
        bool scarf = clothing.Contains("scarf", StringComparison.Ordinal);
        int axis = fitAxis ?? (size[0] > size[1] * 1.15 ? 0 : 1);
        double center = axis == 0 ? .36 : .62;
        var parts = new List<ShapeElement> { Band(scarf ? "CompatScarf" : "CompatCollar", support, roots[0], fabric,
            axis, center - (scarf ? .20 : .08), center + (scarf ? .16 : .08), scarf ? .27 : .13) };
        var detail = Walk(roots).FirstOrDefault(part => (Named(part, "pendant") || Named(part, "gear") ||
            Named(part, "gem") || Named(part, "charm")) && Material([part]) != null);
        if (!scarf && detail != null)
        {
            var ornament = Mount(detail, "CompatPendant", support.Name, 1, 0, 0);
            var bounds = Bounds.Of(ornament);
            if (bounds.Found)
            {
                double scale = Math.Min(.95, size[2] * .46 / Extent(bounds, 2));
                SetScale(ornament, scale);
                Move(ornament, axis == 1 ? -.17 - bounds.Max[0] * scale : size[0] * center - Center(bounds, 0) * scale,
                    size[1] * (axis == 1 ? .43 : .28) - Center(bounds, 1) * scale,
                    axis == 1 ? size[2] * .5 - Center(bounds, 2) * scale : size[2] + .15 - bounds.Min[2] * scale);
                parts.Add(ornament);
            }
        }
        ApplyFit(garment, parts.ToArray());
    }

    private static void FitCape(Shape garment, ShapeElement[] roots, ShapeElement front, ShapeElement? rear,
        double start = 0, double end = 1, double drape = .56)
    {
        var source = SourcePart(roots, "LowerTorso") ?? roots[0];
        if ((Face(source, BlockFacing.EAST) ?? Material([source]) ?? Material(roots)) is not { } fabric) return;
        var parts = new List<ShapeElement>();
        CapePanel(parts, source, fabric, front, "CompatCapeShoulder", start, end, drape, 0, rear == null ? 1 : .52f);
        if (rear != null)
            CapePanel(parts, source, fabric, rear, "CompatCapeBack", 0, 1, drape, .52f, 1);

        foreach (var tile in Walk(roots))
        {
            if (tile.Name is not { } name) continue;
            bool back = name.EndsWith("BackTile", StringComparison.OrdinalIgnoreCase);
            if (!back && !name.EndsWith("FrontTile", StringComparison.OrdinalIgnoreCase)) continue;
            var bone = back ? rear ?? front : front;
            var size = Size(bone);
            double x = size[0] * (back ? .92 : .10);
            var hem = Box(name, bone.Name, [x - .04, size[1] * .68, -.14],
                [x + .04, size[1] + .25, size[2] + .14], Material([tile]) ?? fabric);
            hem.RotationOrigin = [x, size[1] + .25, size[2] * .5];
            CopyFaces(tile, hem);
            parts.Add(hem);
        }
        ApplyFit(garment, parts.ToArray());
    }

    private static void CapePanel(List<ShapeElement> parts, ShapeElement source, ShapeElementFace fabric,
        ShapeElement bone, string name, double start, double end, double drape, float uvStart, float uvEnd)
    {
        var size = Size(bone);
        double x0 = size[0] * start;
        double x1 = size[0] * end;
        double padding = Math.Min(.22, size[1] * .18);
        var cap = Box(name, bone.Name, [x0, size[1] + padding, -padding],
            [x1, size[1] + padding * 1.7, size[2] + padding], Crop(fabric, uvStart, uvEnd, 270));
        parts.Add(cap);
        if (drape <= 0) return;
        for (int side = 0; side < 2; side++)
        {
            double z = side == 0 ? -padding : size[2] + padding * .5;
            var face = Face(source, side == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH) ?? fabric;
            parts.Add(Box(name + side, bone.Name, [x0, size[1] * (1 - drape), z],
                [x1, size[1] + padding * 1.7, z + padding * .5], Crop(face, uvStart, uvEnd, 0)));
        }
    }

    private static ShapeElementFace Crop(ShapeElementFace face, float start, float stop, float rotation)
    {
        var uv = face.Uv.ToArray();
        float height = uv[3] - uv[1];
        uv[3] = uv[1] + height * stop;
        uv[1] += height * start;
        return Surface(face, uv, (face.Rotation + rotation) % 360);
    }
}

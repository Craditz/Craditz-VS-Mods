using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.FotSA;

public sealed partial class CompatWardrobeSystem : ModSystem
{
    private const string Clothes = "entity/humanoid/seraph/clothing/";
    private const string Armor = "entity/humanoid/seraph/armor/";

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override double ExecuteOrder() => .37;
    public override void StartClientSide(ICoreClientAPI api) =>
        WearablesTesselatorBehavior.BeforeWearableShapeAttached += Fit;
    public override void Dispose()
    {
        WearablesTesselatorBehavior.BeforeWearableShapeAttached -= Fit;
        base.Dispose();
    }

    private static void Fit(WearablesTesselatorBehavior renderer, IInventory inventory, ItemSlot slot,
        ref Shape body, ref string[] hidden, ref Shape? garment, ref CompositeShape? source)
    {
        var code = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (code is null || !Models.TryGetValue(code, out string? module) ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } asset) return;
        string path = asset.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];

        bool canidRig = module is "caninae" or "pantherinae" or "machairodontinae" or "felinae";
        bool hoofed = module is "bovinae" or "capreolinae" or "cervinae" or "rhinocerotidae" or "moschidae";
        bool steppeBison = code.StartsWith("feralpack:bovinae-bospriscus-", StringComparison.Ordinal);
        bool adultHoofed = module == "moschidae" || steppeBison;
        bool bird = module is "casuariidae" or "dinornithidae" or "spheniscidae";
        bool penguin = module == "spheniscidae";
        bool ocean = module is "iniidae" or "sirenia";
        bool shell = module is "chelonioidea" or "meiolaniidae";
        var lower = GetSolid(body, "LowerTorso");
        var upper = GetSolid(body, "UpperTorso");
        var front = (hoofed ? GetSolid(body, "Chest") ?? upper : lower) ?? upper;
        if (front == null) return;
        var rear = canidRig ? upper : hoofed ? lower : null;
        var back = penguin ? GetSolid(body, "Body2") ?? front :
            module == "elephantidae" || hoofed ? upper ?? front :
            module == "meiolaniidae" ? upper ?? front : front;
        var shellTop = shell ? ShellBounds(back, module == "chelonioidea") : null;
        var penguinBack = penguin ? Bounds.OfChildren(back, part => part.Name == "Back2") : null;
        var packSurface = penguinBack is { Found: true } ? penguinBack : shellTop;
        var neck = GetSolid(body, "Neck", "NeckBase", "Neckbase");
        var head = GetSolid(body, "Head");

        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, glider, inventory.GetSlotId(slot), module == "iniidae" ? .30 : .53,
                    bird || ocean || shell ? .56 : .82, surface: packSurface, upright: penguin);
            return;
        }
        if (path == "item/bag/quiver-attached")
        {
            FitFlankItem(garment, roots, back, true, inventory.GetSlotId(slot));
            return;
        }
        if (path.StartsWith(Armor, StringComparison.Ordinal))
        {
            if (item.Path.StartsWith("armor-head-", StringComparison.Ordinal) && head != null &&
                (module == "elephantidae" || bird || ocean || shell))
                FitHeadwear(garment, roots, head, true, true);
            else if (item.Path.StartsWith("armor-body-", StringComparison.Ordinal) && (shell || ocean))
                FitBackPlate(garment, roots, back, shellTop);
            else if (item.Path.StartsWith("armor-legs-", StringComparison.Ordinal) && (bird || ocean || shell))
                FitLimbBands(garment, roots, body, WearableLimbBones(body, module), "FotSALimbArmor", .17, .66, .18);
            return;
        }
        if (slot is not ItemSlotCharacter dress || !path.StartsWith(Clothes, StringComparison.Ordinal)) return;
        switch (dress.Type)
        {
            case EnumCharacterDressType.UpperBody when canidRig:
            case EnumCharacterDressType.UpperBodyOver when canidRig:
                FitShirtNeckline(roots);
                break;
            case EnumCharacterDressType.Neck:
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf", StringComparison.Ordinal):
                if (neck != null) FitCollar(garment, roots, neck, item.Path, bird ? 1 : null,
                    module == "elephantidae" ? .43 : null);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape", StringComparison.Ordinal) ||
                                                       item.Path.Contains("cloak", StringComparison.Ordinal):
                if (code is "feralpack:casuariidae-novaehollandiae" or "feralpack:casuariidae-novaehollandiaediemenensis")
                    break;
                if (shell && FitCapeToShell(garment, roots, body, module == "chelonioidea")) break;
                FitCape(garment, roots, shell || penguin || module == "elephantidae" ? back : front,
                    rear != front ? rear : null,
                    bird || ocean || shell ? .14 : 0, module == "iniidae" ? .65 : ocean ? .84 : 1,
                    ocean || shell ? .22 : .55, packSurface, penguin,
                    middle: adultHoofed && upper != front && upper != rear ? upper : null,
                    crest: steppeBison ? GetSolid(body, "Hump") : null);
                break;
            case EnumCharacterDressType.Waist when item.Path.Contains("sash", StringComparison.Ordinal) ||
                                                    item.Path.Contains("belt", StringComparison.Ordinal):
                FitBand(garment, roots, rear ?? back, "FotSAWaistBand", 0, .56, .77, .14);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitFlankItem(garment, roots, front, false, 0);
                break;
            case EnumCharacterDressType.Arm when item.Path.Contains("bracelet", StringComparison.Ordinal):
                FitLimbBands(garment, roots, body, WristBones(module), "FotSAWristlet", .12, .33, .12);
                break;
            case EnumCharacterDressType.Head when head != null && (bird || ocean || shell):
                FitHeadwear(garment, roots, head, false, true);
                break;
            case EnumCharacterDressType.Foot when adultHoofed && item.Path.EndsWith("-boots", StringComparison.Ordinal):
                FitLimbBands(garment, roots, body, ["L LegLow", "R LegLow"], "FotSAHoofBoots", .10, .86, .13);
                break;
            case EnumCharacterDressType.Foot when bird || ocean || shell:
                FitLimbBands(garment, roots, body, WearableLimbBones(body, module), "FotSAFootwear",
                    .12, bird && !penguin ? .82 : .49, .1);
                break;
            case EnumCharacterDressType.Hand when ocean || shell || penguin:
                FitLimbBands(garment, roots, body, WristBones(module), "FotSAGloves", .26, .65, .12);
                break;
        }
    }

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
        double at = .54, double length = .81, double clearance = .10, Bounds? surface = null, bool upright = false)
    {
        if (roots.Length != 1) return;
        var local = roots[0];
        if (!glider)
        {
            local = local.Clone();
            local.RotationX = local.RotationY = local.RotationZ = 0;
        }
        var pack = Mount(local, "CompatStowedPack" + slot, torso.Name, 1,
            upright ? 0 : glider ? 90 : -90, upright ? 90 : 0);
        if (!glider && !upright) pack.RotationX = -90;
        var bounds = Bounds.Of(pack);
        var offset = surface?.Min ?? [0, 0, 0];
        var size = surface?.Size ?? Size(torso);
        if (!bounds.Found || Size(local).All(axis => axis < .05))
        {
            if (!glider && surface != null) FitCompactBag(garment, local, torso, offset, size, upright, slot, at);
            return;
        }
        int extentAxis = upright ? 1 : 0;
        double scale = Math.Min(1, size[extentAxis] * (glider ? length * 1.25 : length) / Extent(bounds, extentAxis));
        scale = Math.Min(scale, size[2] * .84 / Extent(bounds, 2));
        SetScale(pack, scale);
        Move(pack, offset[0] + (upright ? size[0] + clearance - bounds.Min[0] * scale :
                size[0] * at - Center(bounds, 0) * scale),
            offset[1] + (upright ? size[1] * .58 - Center(bounds, 1) * scale :
                size[1] + clearance - bounds.Min[1] * scale),
            offset[2] + size[2] * .5 - Center(bounds, 2) * scale);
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
        int? fitAxis = null, double? placement = null)
    {
        if (Material(roots) is not { } fabric) return;
        var size = Size(support);
        bool scarf = clothing.Contains("scarf", StringComparison.Ordinal);
        int axis = fitAxis ?? (size[0] > size[1] * 1.15 ? 0 : 1);
        double center = placement ?? (axis == 0 ? .36 : .62);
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
        double start = 0, double end = 1, double drape = .56, Bounds? surface = null, bool upright = false,
        ShapeElement? middle = null, ShapeElement? crest = null)
    {
        var source = SourcePart(roots, "LowerTorso") ?? roots[0];
        if ((Face(source, BlockFacing.EAST) ?? Material([source]) ?? Material(roots)) is not { } fabric) return;
        var parts = new List<ShapeElement>();
        CapePanel(parts, source, fabric, front, "CompatCapeShoulder", start, end, drape, 0,
            middle != null ? .34f : rear == null ? 1 : .52f,
            surface, upright);
        if (middle != null)
            CapePanel(parts, source, fabric, middle, "FotSACapeMidBack", 0, 1, drape, .34f, .68f);
        if (rear != null)
            CapePanel(parts, source, fabric, rear, "CompatCapeBack", 0, 1, drape, middle != null ? .68f : .52f, 1);
        if (crest != null)
            CapePanel(parts, source, fabric, crest, "FotSACapeWithers", 0, 1, .38, .05f, .33f);

        // The hood remains attached to the original head and keeps its vanilla silhouette.
        parts.AddRange(roots.Where(part => part.StepParentName == "Head"));
        foreach (var tile in Walk(roots))
        {
            if (tile.Name is not { } name) continue;
            bool back = name.EndsWith("BackTile", StringComparison.OrdinalIgnoreCase);
            if (!back && !name.EndsWith("FrontTile", StringComparison.OrdinalIgnoreCase)) continue;
            var bone = back ? rear ?? front : front;
            var size = surface?.Size ?? Size(bone);
            var offset = surface?.Min ?? [0, 0, 0];
            double x = offset[0] + size[0] * (upright ? 1.07 : back ? .92 : .10);
            double y = offset[1] + size[1] * (upright ? .18 : .68);
            var hem = Box(name, bone.Name, [x - .04, y, offset[2] - .14],
                [x + .04, offset[1] + size[1] + .25, offset[2] + size[2] + .14], Material([tile]) ?? fabric);
            hem.RotationOrigin = [x, offset[1] + size[1] + .25, offset[2] + size[2] * .5];
            CopyFaces(tile, hem);
            parts.Add(hem);
        }
        ApplyFit(garment, parts.ToArray());
    }

    private static void CapePanel(List<ShapeElement> parts, ShapeElement source, ShapeElementFace fabric,
        ShapeElement bone, string name, double start, double end, double drape, float uvStart, float uvEnd,
        Bounds? surface = null, bool upright = false)
    {
        var size = surface?.Size ?? Size(bone);
        var offset = surface?.Min ?? [0, 0, 0];
        double x0 = offset[0] + size[0] * start;
        double x1 = offset[0] + size[0] * end;
        double padding = Math.Min(.22, size[1] * .18);
        if (upright)
        {
            double rear = offset[0] + size[0] + padding * .70;
            parts.Add(Box(name, bone.Name, [rear, offset[1] + size[1] * .08, offset[2] + size[2] * .12],
                [rear + padding, offset[1] + size[1] * .96, offset[2] + size[2] * .88], Crop(fabric, uvStart, uvEnd, 0)));
            return;
        }
        var cap = Box(name, bone.Name, [x0, offset[1] + size[1] + padding, offset[2] - padding],
            [x1, offset[1] + size[1] + padding * 1.7, offset[2] + size[2] + padding], Crop(fabric, uvStart, uvEnd, 270));
        parts.Add(cap);
        if (drape <= 0) return;
        for (int side = 0; side < 2; side++)
        {
            double z = offset[2] + (side == 0 ? -padding : size[2] + padding * .5);
            var face = Face(source, side == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH) ?? fabric;
            parts.Add(Box(name + side, bone.Name, [x0, offset[1] + size[1] * (1 - drape), z],
                [x1, offset[1] + size[1] + padding * 1.7, z + padding * .5], Crop(face, uvStart, uvEnd, 0)));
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

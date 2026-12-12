using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Dinosaurs;

public sealed partial class CompatWardrobeSystem : ModSystem
{
    private const string Clothing = "entity/humanoid/seraph/clothing/";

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
        var model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (model is null || !Models.TryGetValue(model, out string? family) ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } asset) return;

        string path = asset.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        var front = GetSolid(body, "UpperTorso");
        var rear = GetSolid(body, "LowerTorso");
        if (front == null || rear == null) return;
        var neck = GetSolid(body, "Neck", "Neck1");
        var back = GetSolid(body, "Body") ?? rear;
        bool spined = family == "stegosauria" || GetSolid(body, "Sail") != null;
        bool armored = family == "ankylosauria";
        bool marine = family == "mosasauridae";
        bool feathered = family == "dromaeosauridae";
        double backRise = RaisedBack(back, family);

        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            int bagSlot = inventory.GetSlotId(slot);
            if (spined && !glider)
                FitSidePack(garment, roots, back, bagSlot, family == "spinosauridae");
            else if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, glider, bagSlot, .53, marine ? .57 : .76,
                    backRise + (marine ? .22 : .16));
            return;
        }
        if (path == "item/bag/quiver-attached")
        {
            FitFlankItem(garment, roots, back, true, inventory.GetSlotId(slot));
            return;
        }
        if (marine && path.StartsWith("entity/humanoid/seraph/armor/", StringComparison.Ordinal))
        {
            if (item.Path.StartsWith("armor-body-", StringComparison.Ordinal))
                FitMarinePlate(garment, roots, back, backRise);
            else if (item.Path.StartsWith("armor-legs-", StringComparison.Ordinal))
                FitFlipperCuffs(garment, roots, body, false, "DinoFlipperPlate");
            return;
        }
        if (slot is not ItemSlotCharacter dress || !path.StartsWith(Clothing, StringComparison.Ordinal)) return;
        switch (dress.Type)
        {
            case EnumCharacterDressType.Neck:
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf", StringComparison.Ordinal):
                if (family == "macronaria") neck = GetSolid(body, "Neck2", "Neck1") ?? neck;
                if (neck != null) FitCollar(garment, roots, neck, item.Path);
                break;
            case EnumCharacterDressType.Shoulder when item.Path.Contains("cape", StringComparison.Ordinal) ||
                                                       item.Path.Contains("cloak", StringComparison.Ordinal):
                FitCape(garment, roots, front, rear != front ? rear : null, .10, marine ? .80 : .95,
                    marine ? .21 : .45, openBack: spined || armored,
                    dorsalClearance: feathered ? 1.25 : 0,
                    center: (armored || spined || family == "macronaria" || backRise > 0) && back != rear ? back : null,
                    centerRise: backRise);
                break;
            case EnumCharacterDressType.Waist when item.Path.Contains("belt", StringComparison.Ordinal) ||
                                                    item.Path.Contains("sash", StringComparison.Ordinal):
                FitBand(garment, roots, rear, "DinosaurWaistBand", 0, .56, .78, .16);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitFlankItem(garment, roots, front, false, 0);
                break;
            case EnumCharacterDressType.Foot when marine:
                FitFlipperCuffs(garment, roots, body, false, "DinoFlipperBoot");
                break;
            case EnumCharacterDressType.Hand when marine:
            case EnumCharacterDressType.Arm when marine && item.Path.Contains("bracelet", StringComparison.Ordinal):
                FitFlipperCuffs(garment, roots, body, true, "DinoFlipperCuff");
                break;
        }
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
        double start = 0, double end = 1, double drape = .56, bool openBack = false,
        double dorsalClearance = 0, ShapeElement? center = null, double centerRise = 0)
    {
        var source = SourcePart(roots, "LowerTorso") ?? roots[0];
        if ((Face(source, BlockFacing.EAST) ?? Material([source]) ?? Material(roots)) is not { } fabric) return;
        var parts = new List<ShapeElement>();
        CapePanel(parts, source, fabric, front, "CompatCapeShoulder", start, end, drape, 0,
            center != null ? .34f : rear == null ? 1 : .52f, openBack, dorsalClearance);
        if (center != null)
            CapePanel(parts, source, fabric, center, "DinoCapeCenter", 0, 1, drape, .34f, .68f,
                openBack, dorsalClearance + centerRise);
        if (rear != null)
            CapePanel(parts, source, fabric, rear, "CompatCapeBack", 0, 1, drape,
                center != null ? .68f : .52f, 1, openBack, dorsalClearance);

        var headRoots = roots.Where(part => part.StepParentName == "Head").ToArray();
        parts.AddRange(headRoots);
        var retainedHeadParts = Walk(headRoots).Select(part => part.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var tile in Walk(roots))
        {
            if (tile.Name is not { } name || retainedHeadParts.Contains(name)) continue;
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
        ShapeElement bone, string name, double start, double end, double drape, float uvStart, float uvEnd,
        bool openBack, double dorsalClearance)
    {
        var size = Size(bone);
        double x0 = size[0] * start;
        double x1 = size[0] * end;
        double padding = openBack ? Math.Clamp(size[2] * .040, .25, 1.25) : Math.Min(.22, size[1] * .18);
        double top = size[1] + dorsalClearance;
        var topCloth = Crop(fabric, uvStart, uvEnd, 270);
        if (openBack)
        {
            parts.Add(Box(name + "LeftFold", bone.Name, [x0, top, -padding],
                [x1, top + padding * .7, size[2] * .18], topCloth));
            parts.Add(Box(name + "RightFold", bone.Name, [x0, top, size[2] * .82],
                [x1, top + padding * .7, size[2] + padding], topCloth));
        }
        else
        {
            parts.Add(Box(name, bone.Name, [x0, top + padding, -padding],
                [x1, top + padding * 1.7, size[2] + padding], topCloth));
        }
        if (drape <= 0) return;
        for (int side = 0; side < 2; side++)
        {
            double z = side == 0 ? -padding : size[2] + padding * .5;
            var face = Face(source, side == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH) ?? fabric;
            parts.Add(Box(name + side, bone.Name, [x0, size[1] * (1 - drape), z],
                [x1, top + padding * 1.7, z + padding * .5], Crop(face, uvStart, uvEnd, 0)));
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
    private static void FitFlankItem(Shape garment, ShapeElement[] roots, ShapeElement flank, bool quiver, int slot)
    {
        if (roots.Length != 1) return;
        var item = Mount(roots[0], quiver ? "CompatFlankQuiver" + slot : "CompatBrooch", flank.Name, 1,
            quiver ? 75 : 0, 0);
        var bounds = Bounds.Of(item);
        if (!bounds.Found) return;
        var size = Size(flank);
        double scale = Math.Min(.92, size[0] * (quiver ? .66 : .20) / Extent(bounds, 0));
        scale = Math.Min(scale, size[1] * (quiver ? .62 : .38) / Extent(bounds, 1));
        SetScale(item, scale);
        Move(item, size[0] * (quiver ? .66 : .25) - Center(bounds, 0) * scale,
            size[1] * .70 - Center(bounds, 1) * scale, size[2] + .10 - bounds.Min[2] * scale);
        ApplyFit(garment, [item]);
    }
}

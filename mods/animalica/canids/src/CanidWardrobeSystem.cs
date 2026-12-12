using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using static Animalica.Canids.FoxWardrobeSystem;

namespace Animalica.Canids;

public sealed class CanidWardrobeSystem : ModSystem
{
    private const string StockClothes = "entity/humanoid/seraph/clothing/";
    private const string StockArmor = "entity/humanoid/seraph/armor/";
    private static readonly Anatomy Wolf = new("Chest", "LowerTorso", "UpperTorso", "UpperTorso", true);
    private static readonly Anatomy Hyena = new("LowerTorso", "UpperTorso", "LowerTorso", "UpperTorso", false);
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
        var anatomy = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel") switch
        {
            "feralwolf:feralwolf" => Wolf,
            "feralhyena:spottedhyena" => Hyena,
            _ => null,
        };
        if (anatomy == null || garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location)
            return;

        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/quiver-attached" or "item/bag/glider-backpack")
        {
            if (path != "item/bag/glider-backpack" || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, body, anatomy, path);
            return;
        }
        if (slot is not ItemSlotCharacter dress) return;
        if (path.StartsWith(StockArmor, StringComparison.Ordinal))
        {
            if (dress.Type is EnumCharacterDressType.ArmorBody or EnumCharacterDressType.ArmorLegs)
                FitArmor(garment, roots, dress.Type, item.Path);
            PlacePatterns(garment, roots, body, anatomy);
            return;
        }
        if (!path.StartsWith(StockClothes, StringComparison.Ordinal)) return;

        switch (dress.Type)
        {
            case EnumCharacterDressType.LowerBody:
                FitLowerBody(garment, roots, item.Path);
                break;
            case EnumCharacterDressType.Waist:
                if (item.Path.EndsWith("-sash"))
                    FitClothSash(garment, roots);
                else if (item.Path.Contains("chain") || (item.Path.EndsWith("-belt") &&
                    !path.Contains("tool-belt") && !path.Contains("jambiya")))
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
                FitCanidTop(garment, roots, body, anatomy, dress.Type, path, item.Path);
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
                if (item.Path.Contains("boot") || item.Path.Contains("shoe") || item.Path.Contains("sandals") ||
                    item.Path.Contains("slippers"))
                    FitCanidPaws(garment, roots, body, anatomy, false, item.Path.Contains("sandals"));
                break;
            case EnumCharacterDressType.Hand:
                if (item.Path.Contains("glove"))
                    FitCanidPaws(garment, roots, body, anatomy, true, false);
                break;
        }
        PlacePatterns(garment, roots, body, anatomy);
    }

    private static void FitCanidTop(Shape garment, ShapeElement[] roots, Shape body, Anatomy anatomy,
        EnumCharacterDressType type, string path, string item)
    {
        if (FitScarfOrApron(garment, roots, type, path)) return;
        TrimTops(roots, type);
        bool cape = type == EnumCharacterDressType.Shoulder && (item.Contains("cape") || item.Contains("poncho"));
        if (cape) FitCape(garment, roots, item == "clothes-shoulder-hooded-cape", anatomy.StockShoulder);
        if (!anatomy.ArticulatedPaws || body.GetElementByName(anatomy.Chest) is not { } chest) return;
        var upper = roots.FirstOrDefault(part => part.StepParentName == anatomy.StockShoulder &&
            part.Name?.EndsWith("TorsoOrigin", StringComparison.OrdinalIgnoreCase) == true);
        if (upper?.FacesResolved is not { } fabric || Material([upper]) is not { } edge) return;

        // The wolf's front extends through another animated body piece beyond the
        // standard shoulder anchor. Only the coat panel follows that additional joint.
        double[] size = Size(chest);
        double padding = type == EnumCharacterDressType.UpperBody ? .14 : .23;
        var panel = Box("CanidChestPanel", chest.Name,
            [.60, cape ? size[1] * .41 : -.08, -padding],
            [size[0] + .04, size[1] + padding, size[2] + padding], edge);
        panel.FacesResolved![BlockFacing.NORTH.Index] = fabric[BlockFacing.NORTH.Index];
        panel.FacesResolved[BlockFacing.SOUTH.Index] = fabric[BlockFacing.SOUTH.Index];
        panel.FacesResolved[BlockFacing.WEST.Index] = fabric[BlockFacing.WEST.Index];
        panel.FacesResolved[BlockFacing.EAST.Index] = null!;
        int up = BlockFacing.UP.Index;
        panel.FacesResolved[up] = fabric[up];
        if (cape && garment.Elements.Length > roots.Length && fabric[up] is { Uv.Length: 4 } roof)
        {
            // The wolf has three dorsal panels. Continue the same cloth strip through
            // the extra chest joint rather than repeating the shoulder decoration.
            float[] uv = roof.Uv;
            float seam = (uv[1] + uv[3]) / 2;
            panel.FacesResolved[up] = CapeFabric(roof, [uv[0], uv[1], uv[2], seam], roof.Rotation);
            fabric[up] = CapeFabric(roof, [uv[0], seam, uv[2], uv[3]], roof.Rotation);
        }
        garment.Elements = [.. garment.Elements, panel];
    }

    private static void PlacePatterns(Shape garment, ShapeElement[] nativeRoots, Shape body, Anatomy anatomy)
    {
        for (int i = 0; i < garment.Elements.Length; i++)
        {
            var piece = garment.Elements[i];
            if (nativeRoots.Contains(piece) || piece.Name?.StartsWith("Fox", StringComparison.Ordinal) != true)
                continue;
            string? name = piece.StepParentName switch
            {
                "LowerTorso" => anatomy.Chest,
                "UpperTorso" => anatomy.Hips,
                _ => piece.StepParentName,
            };
            double[]? reference = piece.StepParentName switch
            {
                "LowerTorso" => [4, 4, 4],
                "UpperTorso" => [5, 3.5, 3.5],
                "Neck" => [4, 3, 3],
                "UpperArmL" or "UpperArmR" => [1.5, 3, 1.5],
                "LowerArmL" or "LowerArmR" => [1, 3.5, 1],
                _ => null,
            };
            if (name == null || reference == null || body.GetElementByName(name) is not { } bone) continue;
            double[] size = Size(bone);
            var scale = new[] { size[0] / reference[0], size[1] / reference[1], size[2] / reference[2] };
            if (piece.Children is { Length: > 0 })
            {
                // PML has already sized the original pendant, pin, or knot geometry.
                // Move the hanging point into place using the new body's dimensions.
                double[] from = piece.From!;
                Move(piece, from[0] * (scale[0] - 1), from[1] * (scale[1] - 1), from[2] * (scale[2] - 1));
                piece.StepParentName = name;
                continue;
            }

            piece.StepParentName = null;
            garment.Elements[i] = new ShapeElement
            {
                Name = "Canid" + piece.Name[3..], StepParentName = name,
                From = [0, 0, 0], To = [0, 0, 0], RotationOrigin = [0, 0, 0],
                ScaleX = scale[0], ScaleY = scale[1], ScaleZ = scale[2], Children = [piece],
            };
        }
    }

    private static void FitCanidPaws(Shape garment, ShapeElement[] roots, Shape body, Anatomy anatomy, bool glove, bool open)
    {
        var parts = new List<ShapeElement>();
        string limb = glove ? "LowerArm" : "LowerFoot";
        foreach (var root in roots.Where(part => part.StepParentName?.StartsWith(limb, StringComparison.Ordinal) == true))
        {
            string side = root.StepParentName!.EndsWith("L", StringComparison.Ordinal) ? "L" : "R";
            string pawName = anatomy.ArticulatedPaws ? side + (glove ? " Front Paw" : " Hind Paw") : root.StepParentName;
            if (body.GetElementByName(pawName) is not { } paw || Material([root]) is not { } fabric) continue;
            double[] size = Size(paw);
            ScaleAtCenter(root, 1, glove ? .69 : open ? .90 : .86, 1);
            double toeHeight = anatomy.ArticulatedPaws ? size[1] + .10 : Math.Min(size[1] * .21, 1.20);
            if (!glove)
            {
                var sole = Box("CanidSole" + side, paw.Name, [-.15, -.08, -.11],
                    [size[0] + .09, .14, size[2] + .11], fabric);
                parts.Add(sole);
            }
            if (open)
            {
                if (anatomy.ArticulatedPaws)
                    parts.Add(Box("CanidSandalStrap" + side, paw.Name, [size[0] * .23, size[1] + .015, -.11],
                        [size[0] * .48, size[1] + .13, size[2] + .11], fabric));
                continue;
            }

            var toe = Box("CanidPawCover" + side, paw.Name, [-.19, .01, -.13],
                [size[0] + .10, toeHeight, size[2] + .13], fabric);
            for (int face = 0; face < 6; face++)
                if (root.FacesResolved?[face] is { Enabled: true, Uv.Length: 4 } material)
                    toe.FacesResolved![face] = material;
            parts.Add(toe);
        }
        if (parts.Count > 0) garment.Elements = [.. roots, .. parts];
    }

    private static void FitPack(Shape garment, ShapeElement[] roots, Shape body, Anatomy anatomy, string path)
    {
        if (roots.Length != 1 || body.GetElementByName(anatomy.Back) is not { } back) return;
        bool quiver = path == "item/bag/quiver-attached";
        bool glider = path == "item/bag/glider-backpack";
        var mount = Mount(roots[0], "CanidStowedPack", anatomy.Back, [0, 0, 0], [1, 1, 1],
            quiver ? -103 : glider ? -90 : 90);
        if (!quiver && !glider) mount.RotationX = -90;
        var bounds = new VisibleBounds();
        bounds.Add(mount, Mat4f.Create());
        if (!bounds.Found) return;
        double[] size = Size(back);
        var min = bounds.Min;
        var max = bounds.Max;
        double scale = Math.Min(1, size[0] * (glider ? 1.45 : quiver ? .92 : 1.06) / Math.Max(.01, max[0] - min[0]));
        scale = Math.Min(scale, size[2] * .94 / Math.Max(.01, max[2] - min[2]));
        mount.ScaleX = mount.ScaleY = mount.ScaleZ = scale;
        double x = size[0] * .52 - (min[0] + max[0]) * scale / 2;
        double y = quiver ? size[1] * .72 - (min[1] + max[1]) * scale / 2 : size[1] - .07 - min[1] * scale;
        double z = quiver ? size[2] + .08 - min[2] * scale : size[2] / 2 - (min[2] + max[2]) * scale / 2;
        Move(mount, x, y, z);
        garment.Elements = [mount];
    }

    private static double[] Size(ShapeElement part) =>
        [part.To![0] - part.From![0], part.To[1] - part.From[1], part.To[2] - part.From[2]];

    private sealed class VisibleBounds
    {
        public double[] Min { get; } = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        public double[] Max { get; } = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        public bool Found => double.IsFinite(Min[0]);

        public void Add(ShapeElement part, float[] parent)
        {
            var matrix = Mat4f.Create();
            Mat4f.Mul(matrix, parent, part.GetLocalTransformMatrix(0));
            if (part.FacesResolved?.Any(face => face is { Enabled: true } &&
                !string.IsNullOrEmpty(face.Texture) && !face.Texture.EndsWith("null", StringComparison.Ordinal)) == true)
            {
                double[] size = Size(part);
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

    private sealed record Anatomy(string Chest, string Hips, string StockShoulder, string Back, bool ArticulatedPaws);
}

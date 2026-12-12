using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Enemies;

public sealed partial class EnemyWardrobeSystem : ModSystem
{
    private const string ClothingPath = "entity/humanoid/seraph/clothing/";
    private enum Rig { Drifter, Shiver, Bowtorn, Locust }

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override double ExecuteOrder() => 0.37;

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
        string? model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (model is null || !model.StartsWith("feralenemies:", StringComparison.Ordinal) ||
            garment?.Elements is not { Length: > 0 } roots ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } item ||
            source?.Base is not { Domain: "game" } location ||
            body.GetElementByName("LowerTorso") is not { } lower ||
            body.GetElementByName("UpperTorso") is not { } upper) return;

        Rig? kind = model["feralenemies:".Length..].Split('-', 2)[0] switch
        {
            "feraldrifter" => Rig.Drifter,
            "feralshiver" => Rig.Shiver,
            "feralbowtorn" => Rig.Bowtorn,
            "ferallocust" => Rig.Locust,
            _ => null,
        };
        if (kind is not { } rig) return;

        var chest = rig switch
        {
            Rig.Bowtorn => body.GetElementByName("Chest") ?? upper,
            Rig.Shiver => upper,
            _ => lower,
        };
        var waist = rig is Rig.Drifter ? upper : lower;
        var back = rig switch
        {
            Rig.Locust when Solid(upper) => upper,
            Rig.Shiver or Rig.Bowtorn => waist,
            _ => chest,
        };
        bool horizontal = rig is Rig.Shiver or Rig.Locust;
        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];

        if (path is "item/bag/backpack-normal-attached" or "item/bag/backpack-sturdy-attached" or
            "item/bag/hunterbackpack-attached" or "item/bag/glider-backpack")
        {
            bool glider = path == "item/bag/glider-backpack";
            if (!glider || renderer.PlayerEntity.Attributes.GetInt("unfoldStep") == 0)
                FitPack(garment, roots, back, horizontal, glider, inventory.GetSlotId(slot));
            return;
        }

        if (path == "item/bag/quiver-attached")
        {
            FitAccessory(garment, roots, rig == Rig.Locust ? back : waist, horizontal, true);
            return;
        }

        if (path.StartsWith("entity/humanoid/seraph/armor/", StringComparison.Ordinal))
        {
            bool doubleHead = model.EndsWith("-double-headed", StringComparison.Ordinal);
            if (item.Path.StartsWith("armor-head-", StringComparison.Ordinal) && (rig != Rig.Drifter || doubleHead))
                FitHatOrHelmet(garment, roots, body, chest, true, rig, model);
            else if (item.Path.StartsWith("armor-body-", StringComparison.Ordinal) && rig == Rig.Locust)
                FitLocustArmor(garment, roots, chest, back);
            else if (item.Path.StartsWith("armor-legs-", StringComparison.Ordinal) && rig == Rig.Locust)
                FitCuffs(garment, roots, body, LocustFeet, "EnemyLegArmor", .09, .70, .18);
            return;
        }

        if (slot is not ItemSlotCharacter dress || !path.StartsWith(ClothingPath, StringComparison.Ordinal)) return;
        switch (dress.Type)
        {
            case EnumCharacterDressType.UpperBody when rig != Rig.Drifter:
            case EnumCharacterDressType.UpperBodyOver when rig != Rig.Drifter:
                FitShirt(garment, roots, body, chest, waist, rig, dress.Type == EnumCharacterDressType.UpperBodyOver);
                break;
            case EnumCharacterDressType.Neck:
            case EnumCharacterDressType.Shoulder when item.Path.Contains("scarf", StringComparison.Ordinal):
                var neck = body.GetElementByName("Neck");
                if (Solid(neck)) ApplyFit(garment, FitNeck(roots, neck!, rig == Rig.Shiver, item.Path,
                    foldedTail: rig == Rig.Shiver));
                else if (rig == Rig.Locust) ApplyFit(garment, FitNeck(roots, chest, true, item.Path));
                else if (rig is Rig.Drifter or Rig.Shiver) FitSplitNeck(garment, roots, body, item.Path, rig);
                break;
            case EnumCharacterDressType.Shoulder when rig != Rig.Drifter && (item.Path.Contains("cape", StringComparison.Ordinal) ||
                                                       item.Path.Contains("cloak", StringComparison.Ordinal)):
                FitCape(garment, roots, body, chest, rig == Rig.Locust ? back : waist, rig);
                break;
            case EnumCharacterDressType.Waist when rig != Rig.Drifter:
                FitWaist(garment, roots, waist, horizontal, item.Path);
                break;
            case EnumCharacterDressType.Head when rig is Rig.Shiver or Rig.Locust ||
                                                  model.EndsWith("-double-headed", StringComparison.Ordinal):
                FitHatOrHelmet(garment, roots, body, chest, false, rig, model);
                break;
            case EnumCharacterDressType.Emblem when item.Path.EndsWith("-pin", StringComparison.Ordinal):
                FitAccessory(garment, roots, chest, horizontal, false);
                break;
            case EnumCharacterDressType.Hand when rig is Rig.Shiver or Rig.Locust:
            case EnumCharacterDressType.Arm when (rig is Rig.Shiver or Rig.Locust) && item.Path.EndsWith("-bracelet", StringComparison.Ordinal):
                bool bracelet = dress.Type == EnumCharacterDressType.Arm;
                string[] supports = rig == Rig.Locust ? ["UpperFootL", "UpperFootR"] : ["LowerArmL", "LowerArmR"];
                FitCuffs(garment, roots, body, bracelet ? supports.Take(1) : supports,
                    bracelet ? "EnemyBracelet" : "EnemyGlove", .18, bracelet ? .29 : .47, .13);
                break;
            case EnumCharacterDressType.Foot when rig is Rig.Shiver or Rig.Locust || model.EndsWith("-gearfoot", StringComparison.Ordinal):
                string[] feet = rig switch
                {
                    Rig.Shiver => ["L Toes", "R Toes"],
                    Rig.Locust => LocustFeet,
                    _ => ["L Foot", "R Foot"],
                };
                bool sandal = item.Path.Contains("sandal", StringComparison.Ordinal);
                FitCuffs(garment, roots, body, feet, "EnemyFootwear", .18, sandal ? .38 : .73, sandal ? .09 : .16);
                break;
            case EnumCharacterDressType.LowerBody when rig == Rig.Locust &&
                (item.Path.Contains("pant", StringComparison.Ordinal) || item.Path.Contains("trouser", StringComparison.Ordinal)):
                FitCuffs(garment, roots, body, ["leg 2 L", "leg 2 R", "leg 3 L", "leg 3 R"],
                    "EnemyTrousers", .24, .78, .15);
                break;
        }
    }

    private static bool Solid(ShapeElement? bone) => bone != null && Size(bone).All(dimension => dimension > .05);

    private static ShapeElement Shell(string name, ShapeElement bone, ShapeElement material,
        ShapeElementFace fallback, double padding, int axis = -1, double start = 0, double end = 1)
    {
        var size = Size(bone);
        double[] from = [-padding, -padding, -padding];
        var to = size.Select(dimension => dimension + padding).ToArray();
        if (axis >= 0)
        {
            from[axis] += size[axis] * start;
            to[axis] -= size[axis] * (1 - end);
        }
        var shell = Box(name, bone.Name, from, to, fallback);
        CopyFaces(material, shell);
        return shell;
    }

    private static ShapeElement? SourcePart(ShapeElement[] roots, params string[] parents) =>
        roots.FirstOrDefault(part => parents.Contains(part.StepParentName) && Material([part]) != null);

    private static void ApplyFit(Shape garment, ShapeElement[] fitted)
    {
        if (fitted.Length == 0) return;
        if (garment.Animations is { Length: > 0 } animations)
        {
            var originalNames = Walk(garment.Elements).Select(part => part.Name).ToHashSet(StringComparer.Ordinal);
            var fittedNames = Walk(fitted).Select(part => part.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var clip in animations)
            foreach (var frame in clip.KeyFrames ?? [])
            foreach (string name in frame.Elements?.Keys.AsEnumerable() ?? [])
            {
                if (originalNames.Contains(name) && !fittedNames.Contains(name)) return;
            }
        }
        garment.Elements = fitted;
    }

    private static void AddAnimatedHems(List<ShapeElement> fitted, ShapeElement[] originals, ShapeElement front,
        ShapeElement back, double length)
    {
        foreach (var tile in Walk(originals))
        {
            if (tile.Name is not { } name) continue;
            bool rear = name.EndsWith("BackTile", StringComparison.OrdinalIgnoreCase);
            if ((!rear && !name.EndsWith("FrontTile", StringComparison.OrdinalIgnoreCase)) ||
                Material([tile]) is not { } material) continue;
            var support = rear ? back : front;
            var size = Size(support);
            double edge = rear ? size[0] + .10 : -.11;
            var hem = Box(name, support.Name, [edge - .08, -length, -.08], [edge + .08, .05, size[2] + .08], material);
            hem.RotationOrigin = [edge, .05, size[2] * .5];
            CopyFaces(tile, hem);
            fitted.Add(hem);
        }
    }

    private static void FitShirt(Shape garment, ShapeElement[] roots, Shape body, ShapeElement chest,
        ShapeElement waist, Rig rig, bool over)
    {
        var front = SourcePart(roots, "LowerTorso", "UpperTorso", "Chest");
        if (front == null || Material([front]) is not { } cloth) return;
        var hips = SourcePart(roots, "UpperTorso", "LowerTorso") ?? front;
        double padding = over ? .22 : .10;
        string layer = over ? "EnemyCoat" : "EnemyShirt";
        var pieces = new List<ShapeElement>();
        pieces.Add(Shell(layer + "Shoulders", chest, front, cloth, padding));
        if (chest != waist && Solid(waist))
            pieces.Add(Shell(layer + "Waist", waist, hips, Material([hips]) ?? cloth, padding, rig == Rig.Shiver ? 0 : 1,
                rig == Rig.Shiver ? 0 : .38));
        if (rig == Rig.Bowtorn && body.GetElementByName("UpperTorso") is { } mid && mid != waist && mid != chest)
            pieces.Add(Shell(layer + "Midsection", mid, hips, Material([hips]) ?? cloth, padding));

        foreach (var root in roots)
        {
            if (root.StepParentName is not ("UpperArmL" or "UpperArmR" or "LowerArmL" or "LowerArmR")) continue;
            var limb = body.GetElementByName(root.StepParentName);
            if (!Solid(limb) || Material([root]) is not { } sleeve) continue;
            var dims = Size(limb!);
            int axis = Array.IndexOf(dims, dims.Max());
            double length = root.StepParentName.StartsWith("Lower", StringComparison.Ordinal) && rig != Rig.Drifter ? .64 : 1;
            pieces.Add(Shell(layer + root.StepParentName, limb!, root, sleeve, padding, axis, 0, length));
        }
        AddAnimatedHems(pieces, roots, chest, waist, over ? 1.5 : .92);
        ApplyFit(garment, pieces.ToArray());
    }

    private static ShapeElement[] FitNeck(ShapeElement[] roots, ShapeElement neck, bool horizontal, string item,
        bool keepCharm = true, bool foldedTail = false)
    {
        if (Material(roots) is not { } fabric) return [];
        bool scarf = item.Contains("scarf", StringComparison.Ordinal);
        int axis = horizontal ? 0 : 1;
        var band = Shell(scarf ? "EnemyScarf" : "EnemyNeckBand", neck, roots[0], fabric, scarf ? .20 : .09,
            axis, .37, scarf ? .68 : .49);
        var pieces = new List<ShapeElement> { band };
        if (scarf && foldedTail)
        {
            var size = Size(neck);
            pieces.Add(Box("EnemyScarfFold", neck.Name, [size[0] * .37, -.28, size[2] + .16],
                [size[0] * .66, size[1] * .42, size[2] + .30], fabric));
        }
        if (keepCharm && !scarf)
        {
            var ornament = Walk(roots).FirstOrDefault(part => (Named(part, "charm") || Named(part, "gem") ||
                Named(part, "pendant") || Named(part, "gear")) && Material([part]) != null);
            if (ornament != null)
            {
                var mount = Mount(ornament, "EnemyNeckOrnament", neck.Name, 1, 0, 0);
                var bounds = Bounds.Of(mount);
                if (bounds.Found)
                {
                    var size = Size(neck);
                    double scale = Math.Min(1, size[2] * .39 / Extent(bounds, 2));
                    SetScale(mount, scale);
                    if (horizontal)
                        Move(mount, size[0] * .42 - Center(bounds, 0) * scale, size[1] * .4 - Center(bounds, 1) * scale,
                            size[2] + .12 - bounds.Min[2] * scale);
                    else
                        Move(mount, -.11 - bounds.Max[0] * scale, size[1] * .32 - Center(bounds, 1) * scale,
                            size[2] * .5 - Center(bounds, 2) * scale);
                    pieces.Add(mount);
                }
            }
        }
        return pieces.ToArray();
    }

    private static void FitCape(Shape garment, ShapeElement[] roots, Shape body, ShapeElement chest, ShapeElement back, Rig rig)
    {
        if (Material(roots) is not { } fabric) return;
        var parts = new List<ShapeElement>();
        var cloth = SourcePart(roots, "LowerTorso", "UpperTorso") ?? roots[0];
        bool dorsal = rig is Rig.Shiver or Rig.Locust;
        float start = rig == Rig.Shiver ? .18f : rig == Rig.Locust ? .26f : 0;
        bool divided = chest != back && Solid(back);
        bool threeSections = rig == Rig.Bowtorn;
        AddCapePanel(parts, "EnemyCapeMantle", chest, cloth, fabric, dorsal, start, 0,
            threeSections ? .34f : divided ? .52f : 1);
        if (threeSections && body.GetElementByName("UpperTorso") is { } mid && mid != back && mid != chest)
            AddCapePanel(parts, "EnemyCapeMidsection", mid, cloth, fabric, false, 0, .34f, .69f);
        if (chest != back && Solid(back))
            AddCapePanel(parts, "EnemyCapeBack", back, cloth, fabric, dorsal, 0, threeSections ? .69f : .52f, 1);
        AddAnimatedHems(parts, roots, chest, back, dorsal ? 1.08 : 1.62);
        ApplyFit(garment, parts.ToArray());
    }

    private static void AddCapePanel(List<ShapeElement> parts, string name, ShapeElement bone, ShapeElement cloth,
        ShapeElementFace fabric, bool dorsal, float start, float uvStart, float uvEnd)
    {
        var size = Size(bone);
        int up = dorsal ? 1 : 0;
        int across = dorsal ? 0 : 1;
        double[] from = [-.14, -.09, -.32];
        double[] to = [size[0] + .14, size[1] + .12, size[2] + .32];
        from[up] = size[up] + .28;
        to[up] = size[up] + .45;
        from[across] += size[across] * start;
        var panel = Box(name, bone.Name, from, to, SliceCapeFace(fabric, uvStart, uvEnd, 0));
        var side = Face(cloth, BlockFacing.SOUTH) ?? fabric;
        var face = Face(cloth, BlockFacing.EAST) ?? fabric;
        panel.FacesResolved![BlockFacing.UP.Index] = SliceCapeFace(dorsal ? face : side, uvStart, uvEnd, dorsal ? 270 : 0);
        panel.FacesResolved[BlockFacing.EAST.Index] = SliceCapeFace(face, uvStart, uvEnd, 0);
        parts.Add(panel);
        if (!dorsal) return;

        for (int flank = 0; flank < 2; flank++)
        {
            double z = flank == 0 ? -.34 : size[2] + .17;
            var facing = flank == 0 ? BlockFacing.NORTH : BlockFacing.SOUTH;
            var drapeFace = SliceCapeFace(Face(cloth, facing) ?? side, uvStart, uvEnd, 0);
            var drape = Box(name + "Flank" + flank, bone.Name, [from[0], size[1] * .31, z],
                [size[0] + .14, size[1] + .44, z + .17], drapeFace);
            parts.Add(drape);
        }
    }

    private static ShapeElementFace SliceCapeFace(ShapeElementFace face, float start, float end, float rotation)
    {
        var uv = face.Uv.ToArray();
        float range = uv[3] - uv[1];
        uv[3] = uv[1] + range * end;
        uv[1] += range * start;
        return Surface(face, uv, (face.Rotation + rotation) % 360);
    }

    private static void FitWaist(Shape garment, ShapeElement[] roots, ShapeElement waist, bool horizontal, string item)
    {
        if (Material(roots) is not { } fabric) return;
        bool sash = item.Contains("sash", StringComparison.Ordinal);
        var band = Shell("EnemyWaistBand", waist, roots[0], fabric, .22, horizontal ? 0 : 1, .46, sash ? .83 : .64);
        ApplyFit(garment, [band]);
    }

    private static double Extent(Bounds bounds, int axis) => Math.Max(.01, bounds.Max[axis] - bounds.Min[axis]);
    private static double Center(Bounds bounds, int axis) => (bounds.Min[axis] + bounds.Max[axis]) * .5;

    private static void FitPack(Shape garment, ShapeElement[] roots, ShapeElement back, bool horizontal, bool glider,
        int slotIndex)
    {
        if (roots.Length != 1 || !Solid(back)) return;
        var local = roots[0];
        if (!glider)
        {
            local = local.Clone();
            local.RotationX = local.RotationY = local.RotationZ = 0;
        }
        double roll = horizontal ? (glider ? 90 : -90) : 0;
        var pack = Mount(local, "EnemyStowedPack" + slotIndex, back.Name, 1, roll, horizontal || glider ? 0 : 90);
        if (horizontal && !glider) pack.RotationX = -90;
        var bounds = Bounds.Of(pack);
        if (!bounds.Found) return;
        var size = Size(back);
        int longitudinal = horizontal ? 0 : 1;
        double scale = Math.Min(1, size[longitudinal] * (glider ? 1.1 : .83) / Extent(bounds, longitudinal));
        scale = Math.Min(scale, size[2] * .87 / Extent(bounds, 2));
        SetScale(pack, scale);
        Move(pack, horizontal ? size[0] * .50 - Center(bounds, 0) * scale : size[0] + .55 - bounds.Min[0] * scale,
            horizontal ? size[1] + .55 - bounds.Min[1] * scale : size[1] * .52 - Center(bounds, 1) * scale,
            size[2] * .5 - Center(bounds, 2) * scale);
        ApplyFit(garment, [pack]);
    }
}

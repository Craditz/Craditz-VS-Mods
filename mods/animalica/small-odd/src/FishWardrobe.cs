using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.SmallOdd;

public sealed partial class SmallOddWardrobeSystem
{
    private static bool FitFish(Shape garment, ShapeElement[] roots, Shape body, ShapeElement front, ShapeElement rear,
        EnumCharacterDressType type, string path, string item)
    {
        const string plate = "entity/humanoid/seraph/armor/plate/";
        if (path.StartsWith(plate, StringComparison.Ordinal))
        {
            if (type == EnumCharacterDressType.ArmorBody)
                return FitFishPanels(garment, roots, front, rear, true, true);
            if (type == EnumCharacterDressType.ArmorLegs)
                return FitFinBands(garment, roots, body, false, false);
            if (type == EnumCharacterDressType.ArmorHead && body.GetElementByName("Head") is { } helmet)
                return FitFishCap(garment, roots, helmet);
            return false;
        }
        if (!path.StartsWith(Clothes, StringComparison.Ordinal)) return false;

        switch (type)
        {
            case EnumCharacterDressType.UpperBody:
            case EnumCharacterDressType.UpperBodyOver:
                return FitFishPanels(garment, roots, front, rear, type == EnumCharacterDressType.UpperBodyOver, false);
            case EnumCharacterDressType.Shoulder when item.Contains("cape") || item.Contains("cloak"):
                return FitFishCape(garment, roots, body, front, rear, item == "clothes-shoulder-hooded-cape");
            case EnumCharacterDressType.Hand when item.Contains("glove"):
                return FitFinBands(garment, roots, body, true, false);
            case EnumCharacterDressType.Foot when item.Contains("boot") || item.Contains("shoe") ||
                item.Contains("sandal") || item.Contains("slipper"):
                return FitFinBands(garment, roots, body, false, item.Contains("sandal"));
            case EnumCharacterDressType.Arm when item is "clothes-arm-bronze-bracelet" or
                "clothes-arm-copper-bracelet" or "clothes-arm-silver-bracelet":
                return FitFinBands(garment, roots, body, true, true);
            case EnumCharacterDressType.Head when body.GetElementByName("Head") is { } head:
                if (item == "clothes-head-hunter-cape" || item.Contains("hood"))
                    return FitFishCap(garment, roots, head);
                if (item == "clothes-head-straw-hat" || item.Contains("fillet"))
                    return FitFishHat(garment, roots, head);
                return false;
            case EnumCharacterDressType.Face when item == "clothes-face-hunter-mask" && body.GetElementByName("Head") is { } face:
                if (Material(roots) is not { } fabric) return false;
                var s = Size(face);
                garment.Elements = [Box("FishMuzzleWrap", face.Name, [-.075, s[1] * .18, s[2] * .16],
                    [.11, s[1] * .41, s[2] * .84], fabric)];
                return true;
            default:
                return false;
        }
    }

    private static bool FitFishPanels(Shape garment, ShapeElement[] roots, ShapeElement front,
        ShapeElement rear, bool outer, bool armor)
    {
        var fromFront = roots.FirstOrDefault(part => part.StepParentName == front.Name);
        var fromRear = roots.FirstOrDefault(part => part.StepParentName == rear.Name);
        if (fromFront == null || fromRear == null || Material([fromFront]) == null || Material([fromRear]) == null)
            return false;
        var parts = new List<ShapeElement>(4);
        double clearance = armor ? .23 : outer ? .20 : .12;
        AddFishSides(parts, "FishVestFront", front, fromFront, .21, .99, .18, .93, clearance);
        AddFishSides(parts, "FishVestRear", rear, fromRear, 0, armor ? .91 : .58, .16, .91, clearance);
        garment.Elements = parts.ToArray();
        garment.Animations = [];
        return true;
    }

    private static bool FitFishCape(Shape garment, ShapeElement[] roots, Shape body,
        ShapeElement front, ShapeElement rear, bool hooded)
    {
        var source = roots.FirstOrDefault(part => part.StepParentName == front.Name);
        if (source == null || (Face(source, BlockFacing.EAST) ?? Material([source])) is not { } cloth) return false;
        var parts = new List<ShapeElement>();
        AddFishSides(parts, "FishCapeFlank", front, source, .24, .99, .39, .98, .31, hooded);
        AddFishSides(parts, "FishCapeRear", rear, source, 0, .82, .39, .98, .26, hooded);
        float join = hooded ? 11.5f : (cloth.Uv[1] + cloth.Uv[3]) / 2;
        if (body.GetElementByName("Hump") is { } ridge)
        {
            AddFishSides(parts, "FishCapeRidge", ridge, source, .02, .97, .02, 1.05, .10, hooded);
            AddDorsalPanels(parts, ridge, cloth, cloth.Uv[1], join);
        }
        AddDorsalPanels(parts, rear, cloth, join, hooded ? 20.5f : cloth.Uv[3]);
        garment.Elements = parts.ToArray();
        garment.Animations = [];
        return true;
    }

    private static void AddDorsalPanels(List<ShapeElement> parts, ShapeElement bone, ShapeElementFace cloth,
        float start, float end)
    {
        if (end <= start) return;
        var s = Size(bone);
        float split = (cloth.Uv[0] + cloth.Uv[2]) / 2;
        for (int side = 0; side < 2; side++)
        {
            // Two continuous strips leave a central opening for the dorsal fin.
            double z0 = side == 0 ? -.06 : s[2] * .60;
            double z1 = side == 0 ? s[2] * .40 : s[2] + .06;
            var panel = Box("FishCapeDorsal" + bone.Name + side, bone.Name, [.04, s[1] + .035, z0],
                [s[0] * .94, s[1] + .105, z1], cloth);
            panel.FacesResolved![BlockFacing.UP.Index] = Surface(cloth,
                [side == 0 ? cloth.Uv[0] : split, start, side == 0 ? split : cloth.Uv[2], end], 270);
            parts.Add(panel);
        }
    }

    private static void AddFishSides(List<ShapeElement> output, string name, ShapeElement body, ShapeElement source,
        double start, double end, double low, double high, double clearance, bool hooded = false)
    {
        var s = Size(body);
        foreach (var facing in new[] { BlockFacing.NORTH, BlockFacing.SOUTH })
        {
            var fabric = Face(source, facing) ?? Material([source]);
            if (fabric == null) continue;
            bool left = facing == BlockFacing.NORTH;
            double z = left ? -clearance : s[2] + clearance - .08;
            var panel = Box(name + (left ? "L" : "R"), body.Name,
                [s[0] * start, s[1] * low, z], [s[0] * end, s[1] * high, z + .08], fabric);
            if (hooded)
            {
                var uv = left ? new[] { 0f, 22, 3.5f, 30.5f } : [21f, 22, 24, 27.5f];
                float seam = (uv[2] + uv[0]) / 2;
                if (name == "FishCapeFlank") uv[2] = seam;
                else uv[0] = seam;
                panel.FacesResolved![facing.Index] = Surface(fabric, uv, left ? 90 : 270);
            }
            else
                panel.FacesResolved![facing.Index] = Surface(fabric, fabric.Uv.ToArray(), left ? 90 : 270);
            output.Add(panel);
        }
    }

    private static bool FitFinBands(Shape garment, ShapeElement[] roots, Shape body, bool fore, bool open)
    {
        if (Material(roots) is not { } fabric) return false;
        var parts = new List<ShapeElement>(2);
        // The limbs in the fish rig are flat, articulated fins. The nominal feet are empty anchors.
        foreach (var side in new[] { "L", "R" })
        {
            if (fore && open && !roots.Any(part => part.StepParentName?.EndsWith(side, StringComparison.Ordinal) == true))
                continue;
            if (body.GetElementByName((fore ? "UpperArm" : "LowerArm") + side) is not { } fin) continue;
            var s = Size(fin);
            double start = s[0] * (open ? .37 : .14);
            double end = s[0] * (open ? .55 : .70);
            var cuff = Box("FishFinBand" + side, fin.Name, [start, s[1] * .08, -.075],
                [end, s[1] * .82, .075], fabric);
            parts.Add(cuff);
        }
        if (parts.Count == 0) return false;
        garment.Elements = parts.ToArray();
        garment.Animations = [];
        return true;
    }

    private static bool FitFishCap(Shape garment, ShapeElement[] roots, ShapeElement head)
    {
        var tilting = roots.FirstOrDefault(part => part.StepParentName == "Head");
        if (tilting == null || Material([tilting]) is not { } fabric) return false;
        var s = Size(head);
        var cap = Box("FishBrowCap", head.Name, [s[0] * .26, s[1] + .04, -.12],
            [s[0] * .94, s[1] + .31, s[2] + .12], fabric);
        CopyFaces(tilting, cap);
        var left = Box("FishBrowLeft", head.Name, [s[0] * .66, s[1] * .72, -.10],
            [s[0] * .99, s[1] + .08, .04], fabric);
        var right = Box("FishBrowRight", head.Name, [s[0] * .66, s[1] * .72, s[2] - .04],
            [s[0] * .99, s[1] + .08, s[2] + .10], fabric);
        garment.Elements = [cap, left, right];
        return true;
    }

    private static bool FitFishHat(Shape garment, ShapeElement[] roots, ShapeElement head)
    {
        if (roots.Length != 1 || roots[0].StepParentName != "Head") return false;
        var mount = Mount(roots[0], "FishHat", head.Name, 1, -14, 0);
        var bounds = Bounds.Of(mount);
        if (!bounds.Found) return false;
        var s = Size(head);
        double scale = Math.Min(.8, s[0] * .82 / Math.Max(.01, bounds.Max[0] - bounds.Min[0]));
        scale = Math.Min(scale, s[2] * 1.08 / Math.Max(.01, bounds.Max[2] - bounds.Min[2]));
        SetScale(mount, scale);
        Move(mount, s[0] * .57 - (bounds.Min[0] + bounds.Max[0]) * scale / 2,
            s[1] - .14 - bounds.Min[1] * scale, s[2] / 2 - (bounds.Min[2] + bounds.Max[2]) * scale / 2);
        garment.Elements = [mount];
        return true;
    }

    private static void FitFishQuiver(Shape garment, ShapeElement[] roots, ShapeElement rear)
    {
        if (roots.Length != 1) return;
        var mount = Mount(roots[0], "FishQuiver", rear.Name, 1, -92, 0);
        var bounds = Bounds.Of(mount);
        if (!bounds.Found) return;
        var s = Size(rear);
        double scale = Math.Min(.73, s[0] * .84 / Math.Max(.01, bounds.Max[0] - bounds.Min[0]));
        scale = Math.Min(scale, s[1] * .77 / Math.Max(.01, bounds.Max[1] - bounds.Min[1]));
        SetScale(mount, scale);
        Move(mount, s[0] * .50 - (bounds.Min[0] + bounds.Max[0]) * scale / 2,
            s[1] * .61 - (bounds.Min[1] + bounds.Max[1]) * scale / 2,
            -.045 - bounds.Max[2] * scale);
        garment.Elements = [mount];
    }
}

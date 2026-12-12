using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.FotSA;

public sealed partial class CompatWardrobeSystem
{
    private static Bounds? ShellBounds(ShapeElement torso, bool swimmer)
    {
        var bounds = Bounds.OfChildren(torso, part => swimmer ?
            part.Name?.StartsWith("SRidge", StringComparison.Ordinal) == true ||
            part.Name?.StartsWith("RTop", StringComparison.Ordinal) == true ||
            part.Name?.StartsWith("LTop", StringComparison.Ordinal) == true :
            part.Name?.Contains("Shell", StringComparison.Ordinal) == true);
        return bounds.Found && bounds.Size.All(axis => axis > .05) ? bounds : null;
    }

    private static bool FitCapeToShell(Shape garment, ShapeElement[] roots, Shape body, bool swimmer)
    {
        var source = SourcePart(roots, "LowerTorso") ?? roots[0];
        if ((Face(source, BlockFacing.EAST) ?? Material(roots)) is not { } fabric) return false;
        string[] supports = swimmer ?
            ["SRidge2", "SRidge3", "SRidge4", "LTopa2", "LTopa3", "LTopa4", "RTopa2", "RTopa3", "RTopa4"] :
            ["Shell Front", "L Front Shell", "L Back Shell", "R Front Shell", "R Back Shell", "Shell Back Slope"];
        var panels = new List<ShapeElement>();
        for (int i = 0; i < supports.Length; i++)
        {
            if (GetSolid(body, supports[i]) is not { } shell) continue;
            var size = Size(shell);
            int row = i % 3;
            var cloth = Crop(fabric, row / 3f, (row + 1) / 3f, 270);
            panels.Add(Box("FotSAShellCape" + i, shell.Name,
                [0, size[1] + .035, 0], [size[0], size[1] + .09, size[2]], cloth));
        }
        if (panels.Count < 3) return false;
        panels.AddRange(roots.Where(part => part.StepParentName == "Head"));
        foreach (var hem in Walk(roots).Where(part => Named(part, "FrontTile") || Named(part, "BackTile")))
        {
            int index = Named(hem, "FrontTile") ? 0 : panels.Count > 1 ? 1 : 0;
            if (panels[index].StepParentName is not { } bone || GetSolid(body, bone) is not { } tile) continue;
            var size = Size(tile);
            var trim = Box(hem.Name, bone, [0, size[1] + .09, 0], [size[0] * .20, size[1] + .15, size[2]],
                Material([hem]) ?? fabric);
            CopyFaces(hem, trim);
            panels.Add(trim);
        }
        ApplyFit(garment, panels.ToArray());
        return true;
    }

    private static void FitCompactBag(Shape garment, ShapeElement source, ShapeElement support, double[] offset,
        double[] size, bool upright, int slot, double at)
    {
        if (Material([source]) is not { } leather) return;
        double x = offset[0] + size[0] * at;
        double y = offset[1] + size[1];
        double z = offset[2] + size[2] * .5;
        double half = Math.Min(3, size[2] * .27);
        double depth = Math.Min(size[0] * .32, 2.5);
        double height = Math.Min(size[1] * (upright ? .82 : .38), 2.3);
        if (upright)
        {
            x = offset[0] + size[0] + .12;
            y -= size[1] * .85;
        }
        var pack = Box("FotSACompactBag" + slot, support.Name,
            [x - (upright ? 0 : depth), y + .05, z - half],
            [x + depth, y + height, z + half], leather);
        CopyFaces(source, pack);
        var flap = Box("FotSACompactBagFlap" + slot, support.Name,
            [x - (upright ? .02 : depth * .88), y + height, z - half * 1.05],
            [x + depth * 1.03, y + height + .15, z + half * 1.05],
            Face(source, BlockFacing.UP) ?? leather);
        ApplyFit(garment, [pack, flap]);
    }

    private static string[] WristBones(string module)
    {
        if (module == "spheniscidae")
            return ["L Flipper1", "R Flipper1"];
        return ["LowerArmL", "LowerArmR"];
    }

    private static IEnumerable<string> WearableLimbBones(Shape body, string module)
    {
        if (module is "iniidae" or "sirenia")
            return ["LowerArmL", "LowerArmR"];
        if (module is "chelonioidea" or "meiolaniidae")
            return ["LowerFootL", "LowerFootR"];
        if (module == "spheniscidae")
            return ["L thigh", "R thigh"];
        return new[] { ("LLowerleg", "LFoot", "LowerFootL"), ("RLowerleg", "RFoot", "LowerFootR") }
            .Select(foot => GetSolid(body, foot.Item1, foot.Item2, foot.Item3)?.Name)
            .OfType<string>();
    }

    private static void FitLimbBands(Shape garment, ShapeElement[] roots, Shape body, IEnumerable<string> supports,
        string label, double start, double end, double padding)
    {
        if (Material(roots) is not { } cloth) return;
        var parts = new List<ShapeElement>();
        foreach (string name in supports)
        {
            if (GetSolid(body, name) is not { } joint) continue;
            var size = Size(joint);
            int axis = Array.IndexOf(size, size.Max());
            var source = SourcePart(roots, name) ?? roots[0];
            parts.Add(Band(label + parts.Count, joint, source, Material([source]) ?? cloth, axis, start, end, padding));
        }
        ApplyFit(garment, parts.ToArray());
    }

    private static void FitHeadwear(Shape garment, ShapeElement[] roots, ShapeElement head, bool armor, bool shallow)
    {
        var source = SourcePart(roots, "Head") ?? roots[0];
        if ((Material([source]) ?? Material(roots)) is not { } material) return;
        var size = Size(head);
        if (!armor)
        {
            var hat = Mount(source, "CompatHat", head.Name, 1, 0, 0);
            var bounds = Bounds.Of(hat);
            if (!bounds.Found) return;
            double scale = Math.Min(1, Math.Min(size[0] * .88 / Extent(bounds, 0), size[2] * .93 / Extent(bounds, 2)));
            SetScale(hat, scale);
            Move(hat, size[0] * .55 - Center(bounds, 0) * scale, size[1] - .02 - bounds.Min[1] * scale,
                size[2] * .5 - Center(bounds, 2) * scale);
            ApplyFit(garment, [hat]);
            return;
        }
        double height = Math.Min(.24, size[1] * .2);
        double x0 = size[0] * (shallow ? .34 : .24);
        var brow = Box("CompatHelmet", head.Name, [x0, size[1] - .03, size[2] * .08],
            [size[0] * .86, size[1] + height, size[2] * .92], material);
        CopyFaces(source, brow);
        ApplyFit(garment, [brow]);
    }

    private static void FitBackPlate(Shape garment, ShapeElement[] roots, ShapeElement support, Bounds? surface)
    {
        var source = SourcePart(roots, "UpperTorso") ?? roots[0];
        if ((Material([source]) ?? Material(roots)) is not { } material) return;
        var size = surface?.Size ?? Size(support);
        var offset = surface?.Min ?? [0, 0, 0];
        var plate = Box("CompatShellPlate", support.Name,
            [offset[0] + size[0] * .26, offset[1] + size[1] - .05, offset[2] + size[2] * .19],
            [offset[0] + size[0] * .75, offset[1] + size[1] + .22, offset[2] + size[2] * .81], material);
        CopyFaces(source, plate);
        ApplyFit(garment, [plate]);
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

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Compatibility;

public sealed partial class CompatWardrobeSystem
{
    private static bool IsBird(string model) => model is "critter-black-swan" or "critter-call-duck" or "critter-crow" or
        "critter-house-sparrow" or "critter-mallard" or "critter-mute-swan" or "critter-owl" or "critter-pekin-duck" or
        "critter-robin" or "critter-trumpeter-swan" or "critter-waxwing" or "feverstone-cockatrice" or "feverstone-ostrich";

    private static string[] Fins(bool ray, bool front) => ray
        ? front ? ["Lin1", "Rin1"] : ["Lin2", "Rin2"]
        : ["LowerArmL", "LowerArmR"];

    private static string[] Feet(Shape body, string model)
    {
        if (model == "feverstone-shire") return ["BackLeftHoof", "BackRightHoof"];
        if (model is "feverstone-donkey" or "feverstone-quarter") return ["hoofbackL", "hoofbackR"];
        if (model == "wolftaming-corgi") return ["L back feet", "R back feet"];
        if (model == "critter-crab")
        {
            // The small side limbs have no humanoid foot sockets.
            return Walk(body.Elements).Select(element => element.Name).OfType<string>()
                .Where(name => name.Contains("_leg", StringComparison.OrdinalIgnoreCase) && GetSolid(body, name) != null)
                .Take(6).ToArray();
        }
        return [FindToe(body, true) ?? "LowerFootL", FindToe(body, false) ?? "LowerFootR"];
    }

    private static string? FindToe(Shape body, bool left)
    {
        string side = left ? "left" : "right";
        return Walk(body.Elements).Select(part => part.Name).FirstOrDefault(name =>
            name?.EndsWith("toes " + side, StringComparison.OrdinalIgnoreCase) == true && GetSolid(body, name) != null);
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

    private static void FitBackPlate(Shape garment, ShapeElement[] roots, ShapeElement support)
    {
        var source = SourcePart(roots, "UpperTorso") ?? roots[0];
        if ((Material([source]) ?? Material(roots)) is not { } material) return;
        var size = Size(support);
        var plate = Box("CompatShellPlate", support.Name, [size[0] * .28, size[1] - .05, size[2] * .06],
            [size[0] * .80, size[1] + .22, size[2] * .94], material);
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

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Dinosaurs;

public sealed partial class CompatWardrobeSystem
{
    private static double RaisedBack(ShapeElement torso, string family)
    {
        string? surfaceName = family switch
        {
            "hadrosauroidea" => "BodyFT",
            "macronaria" => "Body4",
            "mosasauridae" => "BodyTF",
            _ => null
        };
        if (surfaceName == null || torso.Children is not { } children) return 0;
        var ridge = Array.Find(children, child => child.Name == surfaceName);
        var height = Size(torso)[1];
        return ridge?.From is { } start && ridge.To is { } end && start[1] >= height - .05
            ? Math.Max(0, end[1] - height) : 0;
    }

    private static void FitSidePack(Shape garment, ShapeElement[] roots, ShapeElement torso, int slot, bool tallHips)
    {
        if (roots.Length != 1) return;
        var source = roots[0].Clone();
        source.RotationX = source.RotationY = source.RotationZ = 0;
        var item = Mount(source, "DinoSidePack" + slot, torso.Name, 1, 0, 0);
        var bounds = Bounds.Of(item);
        if (!bounds.Found) return;
        var size = Size(torso);
        double scale = Math.Min(1, Math.Min(size[0] * .51 / Extent(bounds, 0), size[1] * .54 / Extent(bounds, 1)));
        SetScale(item, scale);
        // Spinosaur thighs rise almost to the back and sweep above the middle of the flank.
        double alongTorso = tallHips ? .24 : .58;
        double upFlank = tallHips ? .79 : .63;
        Move(item, size[0] * alongTorso - Center(bounds, 0) * scale, size[1] * upFlank - Center(bounds, 1) * scale,
            size[2] + .17 - bounds.Min[2] * scale);
        ApplyFit(garment, [item]);
    }

    private static void FitFlipperCuffs(Shape garment, ShapeElement[] roots, Shape body, bool fore, string name)
    {
        if (Material(roots) is not { } cloth) return;
        string[] supports = fore ? ["UpperArmL", "UpperArmR"] : ["Back Flip L2", "Back Flip R2"];
        var pieces = new List<ShapeElement>();
        foreach (string support in supports)
        {
            if (GetSolid(body, support) is not { } fin) continue;
            // Even when a flipper is wider across X, it extends away from the body along local Z.
            var cuff = Band(name + pieces.Count, fin, roots[0], cloth, 2, .29, .69, .18);
            foreach (var surface in fin.Children ?? [])
            {
                if (surface.From is not { } lower || surface.To is not { } upper ||
                    surface.RotationX != 0 || surface.RotationZ != 0) continue;
                cuff.From![1] = Math.Min(cuff.From[1], lower[1] - .14);
                cuff.To![1] = Math.Max(cuff.To[1], upper[1] + .14);
            }
            pieces.Add(cuff);
        }
        ApplyFit(garment, pieces.ToArray());
    }

    private static void FitMarinePlate(Shape garment, ShapeElement[] roots, ShapeElement torso, double backRise)
    {
        var original = SourcePart(roots, "UpperTorso") ?? roots[0];
        if ((Material([original]) ?? Material(roots)) is not { } metal) return;
        var size = Size(torso);
        double backY = size[1] + backRise;
        var plate = Box("DinoMarinePlate", torso.Name, [size[0] * .20, backY + .13, size[2] * .18],
            [size[0] * .72, backY + .99, size[2] * .82], metal);
        CopyFaces(original, plate);
        ApplyFit(garment, [plate]);
    }
}

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Enemies;

public sealed partial class EnemyWardrobeSystem
{
    private static void FitAccessory(Shape garment, ShapeElement[] roots, ShapeElement support, bool dorsal,
        bool quiver)
    {
        if (roots.Length != 1 || !Solid(support)) return;
        var item = Mount(roots[0], quiver ? "EnemyFlankQuiver" : "EnemyBrooch", support.Name, 1,
            quiver && dorsal ? 76 : 0, quiver ? -8 : 0);
        var bounds = Bounds.Of(item);
        if (!bounds.Found) return;
        var size = Size(support);
        double scale = quiver ? Math.Min(.92, (dorsal ? size[0] : size[1]) * .85 / Extent(bounds, dorsal ? 0 : 1))
            : Math.Min(1, size[2] * .37 / Extent(bounds, 2));
        SetScale(item, scale);
        if (quiver || dorsal)
            Move(item, size[0] * .55 - Center(bounds, 0) * scale, size[1] * (quiver ? .48 : .72) - Center(bounds, 1) * scale,
                size[2] + .22 - bounds.Min[2] * scale);
        else
            Move(item, -.22 - bounds.Max[0] * scale, size[1] * .69 - Center(bounds, 1) * scale,
                size[2] * .73 - Center(bounds, 2) * scale);
        ApplyFit(garment, [item]);
    }

    private static void FitSplitNeck(Shape garment, ShapeElement[] roots, Shape body, string item, Rig rig)
    {
        string[] names = rig == Rig.Drifter ? ["Neck 1", "Neck 2"] : ["L ThickNeck", "R ThickNeck"];
        var pieces = new List<ShapeElement>();
        foreach (string name in names)
        {
            if (body.GetElementByName(name) is not { } part || !Solid(part)) continue;
            foreach (var piece in FitNeck(roots, part, rig == Rig.Shiver, item, pieces.Count == 0, rig == Rig.Shiver))
            {
                piece.Name += name.Replace(" ", "", StringComparison.Ordinal);
                pieces.Add(piece);
            }
        }
        ApplyFit(garment, pieces.ToArray());
    }

    private static void FitHatOrHelmet(Shape garment, ShapeElement[] roots, Shape body, ShapeElement chest,
        bool armored, Rig rig, string model)
    {
        var original = SourcePart(roots, "Head") ?? roots[0];
        if (Material([original]) is not { } fabric) return;
        bool doubleHead = model.EndsWith("-double-headed", StringComparison.Ordinal);
        var head = body.GetElementByName(doubleHead ? "Head 1" : "Head");
        bool integratedHead = rig == Rig.Locust || !Solid(head);
        if (integratedHead && rig != Rig.Locust) return;
        head = integratedHead ? chest : head!;
        var size = Size(head);
        double x = integratedHead ? .32 : .50;
        if (!armored)
        {
            var cap = Mount(original, "EnemyHeadwear", head.Name, 1, 0, 0);
            var bounds = Bounds.Of(cap);
            if (bounds.Found && Extent(bounds, 0) > .08 && Extent(bounds, 2) > .08)
            {
                double scale = Math.Min(.95, Math.Min(size[0] * .97 / Extent(bounds, 0), size[2] * 1.06 / Extent(bounds, 2)));
                SetScale(cap, scale);
                Move(cap, size[0] * x - Center(bounds, 0) * scale, size[1] - .035 - bounds.Min[1] * scale,
                    size[2] * .5 - Center(bounds, 2) * scale);
                ApplyFit(garment, [cap]);
                return;
            }
        }

        var pieces = new List<ShapeElement>();
        string layer = armored ? "EnemyHelmet" : "EnemyHat";
        AddBrow(pieces, original, fabric, head, x, integratedHead, layer);
        if (armored && (doubleHead || rig == Rig.Shiver))
        {
            var second = body.GetElementByName(doubleHead ? "Head 2" : "R Head1");
            if (Solid(second)) AddBrow(pieces, original, fabric, second!, .5, false, layer);
        }
        ApplyFit(garment, pieces.ToArray());
    }

    private static void AddBrow(List<ShapeElement> pieces, ShapeElement original, ShapeElementFace material,
        ShapeElement head, double center, bool shallow, string prefix)
    {
        var size = Size(head);
        double depth = size[0] * (shallow ? .36 : .42);
        double minX = size[0] * center - depth;
        double maxX = size[0] * center + depth;
        double top = size[1] + .17;
        var plate = Box(prefix + "Brow" + pieces.Count, head.Name, [minX, size[1] + .01, -.08],
            [maxX, top, size[2] + .08], material);
        CopyFaces(original, plate);
        pieces.Add(plate);
        if (shallow) return;
        for (int side = 0; side < 2; side++)
        {
            double z = side == 0 ? -.1 : size[2] + .02;
            var guard = Box(prefix + "Temple" + pieces.Count, head.Name, [minX + depth * .5, size[1] * .73, z],
                [maxX, top, z + .1], material);
            CopyFaces(original, guard);
            pieces.Add(guard);
        }
    }

    private static readonly string[] LocustFeet = ["leg extention 2", "leg extention 4", "leg extention 6",
        "leg extention 16", "leg extention 19", "leg extention 22"];

    private static void FitCuffs(Shape garment, ShapeElement[] roots, Shape body, IEnumerable<string> bones,
        string prefix, double start, double end, double padding)
    {
        if (Material(roots) is not { } material) return;
        var pieces = new List<ShapeElement>();
        foreach (string name in bones)
        {
            if (body.GetElementByName(name) is not { } bone || !Solid(bone)) continue;
            var dimensions = Size(bone);
            int axis = Array.IndexOf(dimensions, dimensions.Max());
            var original = SourcePart(roots, name) ?? roots[0];
            pieces.Add(Shell(prefix + pieces.Count, bone, original, material, padding, axis, start, end));
        }
        ApplyFit(garment, pieces.ToArray());
    }

    private static void FitLocustArmor(Shape garment, ShapeElement[] roots, ShapeElement chest, ShapeElement back)
    {
        var front = SourcePart(roots, "LowerTorso", "UpperTorso");
        if (front == null || Material([front]) is not { } plate) return;
        var pieces = new List<ShapeElement> { Shell("EnemyChassisArmor", chest, front, plate, .18, 0, .33) };
        if (chest != back)
        {
            var rear = SourcePart(roots, "UpperTorso") ?? front;
            pieces.Add(Shell("EnemyShellArmor", back, rear, Material([rear]) ?? plate, .23));
        }
        ApplyFit(garment, pieces.ToArray());
    }
}

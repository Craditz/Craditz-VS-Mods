using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.FotSA;

public sealed partial class CompatWardrobeSystem
{
    private static ShapeElement Box(string name, string? bone, double[] from, double[] to, ShapeElementFace material)
    {
        var part = new ShapeElement { Name = name, StepParentName = bone, From = from, To = to,
            RotationOrigin = from.ToArray() };
        Array.Fill(part.FacesResolved!, material);
        return part;
    }

    private static ShapeElement Mount(ShapeElement original, string name, string? bone, double scale,
        double roll, double yaw)
    {
        var local = original.Clone();
        local.StepParentName = null;
        Move(local, -local.From![0], -local.From[1], -local.From[2]);
        return new ShapeElement
        {
            Name = name, StepParentName = bone, From = [0, 0, 0], To = [0, 0, 0], RotationOrigin = [0, 0, 0],
            RotationZ = roll, RotationY = yaw, ScaleX = scale, ScaleY = scale, ScaleZ = scale, Children = [local],
        };
    }

    private static void Move(ShapeElement part, double x, double y, double z)
    {
        double[] offset = [x, y, z];
        for (int axis = 0; axis < 3; axis++)
        {
            part.From![axis] += offset[axis];
            part.To![axis] += offset[axis];
            if (part.RotationOrigin != null) part.RotationOrigin[axis] += offset[axis];
        }
    }

    private static void SetScale(ShapeElement part, double scale) => part.ScaleX = part.ScaleY = part.ScaleZ = scale;

    private static double[] Size(ShapeElement part) =>
        [part.To![0] - part.From![0], part.To[1] - part.From[1], part.To[2] - part.From[2]];

    private static bool Named(ShapeElement part, string name) =>
        part.Name?.Contains(name, StringComparison.OrdinalIgnoreCase) == true;

    private static bool Visible(ShapeElementFace face) => face.Texture is { Length: > 0 } texture &&
        !texture.EndsWith("null", StringComparison.OrdinalIgnoreCase);

    private static bool Fabric(ShapeElementFace face) => Visible(face) &&
        !face.Texture!.EndsWith("seraph", StringComparison.OrdinalIgnoreCase);

    private static ShapeElementFace? Face(ShapeElement part, BlockFacing direction) =>
        part.FacesResolved?[direction.Index] is { Enabled: true, Uv.Length: 4 } face && Fabric(face) ? face : null;

    private static ShapeElementFace Surface(ShapeElementFace face, float[] uv, float rotation) => new()
    {
        Texture = face.Texture, Uv = uv, Rotation = rotation, Enabled = face.Enabled,
        Glow = face.Glow, ReflectiveMode = face.ReflectiveMode,
    };

    private static void CopyFaces(ShapeElement source, ShapeElement result)
    {
        foreach (var facing in BlockFacing.ALLFACES)
            if (Face(source, facing) is { } face) result.FacesResolved![facing.Index] = face;
    }

    private static ShapeElementFace? Material(IEnumerable<ShapeElement> parts) => Walk(parts)
        .SelectMany(part => part.FacesResolved ?? [])
        .FirstOrDefault(face => face is { Enabled: true, Uv.Length: 4 } && Fabric(face));

    private static IEnumerable<ShapeElement> Walk(IEnumerable<ShapeElement> roots)
    {
        foreach (var part in roots)
        {
            yield return part;
            if (part.Children == null) continue;
            foreach (var child in Walk(part.Children)) yield return child;
        }
    }

    private sealed class Bounds
    {
        public double[] Min { get; } = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];
        public double[] Max { get; } = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
        public bool Found => double.IsFinite(Min[0]);
        public double[] Size => Enumerable.Range(0, 3).Select(axis => Max[axis] - Min[axis]).ToArray();

        public static Bounds Of(ShapeElement root)
        {
            var bounds = new Bounds();
            bounds.Include(root, Mat4f.Create());
            return bounds;
        }

        public static Bounds OfChildren(ShapeElement root, System.Func<ShapeElement, bool> include)
        {
            var bounds = new Bounds();
            foreach (var part in root.Children?.Where(include) ?? [])
                bounds.Include(part, Mat4f.Create(), include);
            return bounds;
        }

        private void Include(ShapeElement part, float[] parent, System.Func<ShapeElement, bool>? include = null)
        {
            var matrix = Mat4f.Create();
            Mat4f.Mul(matrix, parent, part.GetLocalTransformMatrix(0));
            if (part.FacesResolved?.Any(face => face is { Enabled: true } && Visible(face)) == true)
            {
                var size = CompatWardrobeSystem.Size(part);
                for (int corner = 0; corner < 8; corner++)
                {
                    double x = (corner & 1) == 0 ? 0 : size[0];
                    double y = (corner & 2) == 0 ? 0 : size[1];
                    double z = (corner & 4) == 0 ? 0 : size[2];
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
            foreach (var child in part.Children)
                if (include == null || include(child))
                    Include(child, matrix, include);
        }
    }
}

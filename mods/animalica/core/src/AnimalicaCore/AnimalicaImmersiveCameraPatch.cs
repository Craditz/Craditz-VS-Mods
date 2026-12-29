using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace AnimalicaCore;

/// <summary>Keep the animated eye on the player's side of terrain before VS builds its view matrix.</summary>
internal static class AnimalicaImmersiveCameraPatch
{
    private const double Clearance = 0.08;

    internal static void Start(Harmony harmony, ICoreClientAPI api)
    {
        var camera = AccessTools.TypeByName("Vintagestory.Client.NoObf.Camera");
        var method = camera == null ? null : AccessTools.Method(camera, "GetCameraMatrix",
            new[] { typeof(Vec3d), typeof(Vec3d), typeof(double), typeof(double), typeof(AABBIntersectionTest) });
        if (method == null || AccessTools.Field(camera, "CameraMode")?.FieldType != typeof(EnumCameraMode))
        {
            api.Logger.Warning("[AnimalicaCore] Immersive camera clearance unavailable on this client.");
            return;
        }
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(AnimalicaImmersiveCameraPatch), nameof(BeforeView)));
    }

    private static void BeforeView(Vec3d __0, Vec3d __1, AABBIntersectionTest __4, EnumCameraMode ___CameraMode)
    {
        // VS also computes a matrix relative to the origin. Only test the absolute camera pass.
        if (___CameraMode != EnumCameraMode.FirstPerson || !ReferenceEquals(__0, __1)
            || __4.bsTester is not IClientWorldAccessor world || world.Player is not { ImmersiveFpMode: true } player
            || player.WorldData.NoClip || player.Entity is not { Alive: true, MountedOn: null } e
            || !AnimalicaCoreSystem.IsKnownAnimalicaModelCode(e.WatchedAttributes.GetString("skinModel"))) return;

        var eye = e.LocalEyePos;
        var box = e.CollisionBox;
        if (box == null || box.YSize <= 0 || !double.IsFinite(eye.X + eye.Y + eye.Z)) return;
        // Start just inside the actual posture, even when the eyes rise above the standing collider.
        double pad = Math.Min(Clearance, Math.Min(box.XSize, box.YSize) * 0.4);
        double start = Math.Clamp(eye.Y, box.Y1 + pad, box.Y2 - pad);
        double dy = eye.Y - start;
        double span = Math.Max(Math.Abs(eye.X), Math.Max(Math.Abs(dy), Math.Abs(eye.Z)));
        if (span < 0.00001 || span > 8) return;

        // Sweep the near plane through actual collision cuboids, including thin obstacles
        // between the body and the eye. Empty corners of partial blocks remain usable.
        double x = __0.X, y = __0.Y + start, z = __0.Z;
        double limit = 1;
        var pos = new BlockPos(e.Pos.Dimension);
        var blocks = world.BlockAccessor;
        int maxX = (int)Math.Floor(x + Math.Max(0, eye.X) + pad);
        int maxY = (int)Math.Floor(y + Math.Max(0, dy) + pad);
        int maxZ = (int)Math.Floor(z + Math.Max(0, eye.Z) + pad);
        for (int bx = (int)Math.Floor(x + Math.Min(0, eye.X) - pad); bx <= maxX; bx++)
        for (int by = (int)Math.Floor(y + Math.Min(0, dy) - pad) - 1; by <= maxY; by++)
        for (int bz = (int)Math.Floor(z + Math.Min(0, eye.Z) - pad); bz <= maxZ; bz++)
        {
            pos.Set(bx, by, bz);
            var shapes = blocks.GetBlock(pos, BlockLayersAccess.MostSolid).GetCollisionBoxes(blocks, pos);
            if (shapes == null) continue;
            foreach (var shape in shapes)
            {
                double enter = 0, exit = limit;
                if (Clip(x - bx, eye.X, shape.X1 - pad, shape.X2 + pad, ref enter, ref exit)
                    && Clip(y - by, dy, shape.Y1 - pad, shape.Y2 + pad, ref enter, ref exit)
                    && Clip(z - bz, eye.Z, shape.Z1 - pad, shape.Z2 + pad, ref enter, ref exit))
                    limit = enter;
            }
        }
        if (limit < 1) eye.Set(eye.X * limit, start + dy * limit, eye.Z * limit);
    }

    private static bool Clip(double origin, double delta, double min, double max, ref double enter, ref double exit)
    {
        if (Math.Abs(delta) < 1e-9) return origin > min && origin < max;
        double a = (min - origin) / delta, b = (max - origin) / delta;
        enter = Math.Max(enter, Math.Min(a, b));
        exit = Math.Min(exit, Math.Max(a, b));
        return enter < exit;
    }
}

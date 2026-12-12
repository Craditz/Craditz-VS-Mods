using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace AnimalicaRequests;

public sealed class LynxWardrobeSystem : ModSystem
{
    private const string Lynx = "animalicarequests:female-canadian-lynx";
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
        if (renderer.PlayerEntity.WatchedAttributes.GetString("skinModel") != Lynx ||
            body.GetElementByName("uppertorsoextra") == null ||
            slot.Itemstack?.Collectible.Code is not { Domain: "game" } ||
            source?.Base is not { Domain: "game" } asset || garment?.Elements == null) return;

        string path = asset.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (path.EndsWith(".json", StringComparison.Ordinal)) path = path[..^5];
        if (path is not (Clothing + "neck/gear-amulet-gold" or Clothing + "neck/gear-amulet-rusty" or
            Clothing + "neck/gear-amulet-temporal" or Clothing + "shoulder/scarf-simple" or
            Clothing + "emblem/silver-pin")) return;

        int index = Array.FindIndex(garment.Elements, element => element.StepParentName == "UpperTorso");
        if (index < 0) return;
        var torso = garment.Elements[index].Clone();
        if (path == Clothing + "shoulder/scarf-simple")
        {
            if (!FitScarf(torso)) return;
        }
        else if (path == Clothing + "emblem/silver-pin")
        {
            MoveForward(torso, 1.22);
        }
        else
        {
            // Pitch the front chain and gear out over the chest from their existing collar pivot.
            MoveForward(torso, .65);
            torso.RotationZ -= 15;
        }

        var fitted = garment.Clone();
        fitted.Elements[index] = torso;
        garment = fitted;
    }

    private static bool FitScarf(ShapeElement torso)
    {
        var collar = torso.Children ?? [];
        var left = Array.Find(collar, element => element.Name == "LeftofNeck");
        var right = Array.Find(collar, element => element.Name == "RightofNeck");
        if (left == null || right == null) return false;

        foreach (var side in new[] { left, right })
        {
            var panel = Array.Find(side.Children ?? [], element => element.Name is "ChestLeft" or "ChestRight");
            if (panel?.From == null || panel.To == null || side.From == null) return false;
            // Extend the existing collar toward the chest and hinge the hanging cloth at its top edge.
            side.From[0] -= .78;
            panel.RotationOrigin = [panel.From[0], panel.To[1], panel.From[2]];
            panel.RotationZ -= 16;
        }
        return true;
    }

    private static void MoveForward(ShapeElement element, double amount)
    {
        element.From![0] -= amount;
        element.To![0] -= amount;
        if (element.RotationOrigin != null) element.RotationOrigin[0] -= amount;
    }
}

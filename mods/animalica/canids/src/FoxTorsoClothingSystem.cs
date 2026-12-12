using PlayerModelLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Canids;

public sealed class FoxTorsoClothingSystem : ModSystem
{
    private const string SeraphClothing = "entity/humanoid/seraph/clothing/";
    private bool subscribed;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;

    // PlayerModelLib subscribes its clothing adjustment at 0.21.
    public override double ExecuteOrder() => 0.35;

    public override void StartClientSide(ICoreClientAPI api)
    {
        WearablesTesselatorBehavior.BeforeWearableShapeAttached += FitDorsalClothing;
        subscribed = true;
    }

    public override void Dispose()
    {
        if (subscribed) WearablesTesselatorBehavior.BeforeWearableShapeAttached -= FitDorsalClothing;
        base.Dispose();
    }

    private static void FitDorsalClothing(WearablesTesselatorBehavior renderer, IInventory inventory, ItemSlot slot,
        ref Shape entityShape, ref string[] hiddenElements, ref Shape? garment, ref CompositeShape? source)
    {
        string? model = renderer.PlayerEntity.WatchedAttributes.GetString("skinModel");
        if (model is not ("feralfox:feralfox" or "feralwolf:feralwolf" or "feralhyena:spottedhyena") ||
            slot is not ItemSlotCharacter { Type: EnumCharacterDressType.UpperBody or
                EnumCharacterDressType.UpperBodyOver or EnumCharacterDressType.Shoulder } ||
            garment?.Elements == null || source?.Base is not { Domain: "game" } location)
            return;

        string path = location.Path;
        if (path.StartsWith("shapes/", StringComparison.Ordinal)) path = path["shapes/".Length..];
        if (!path.StartsWith(SeraphClothing, StringComparison.Ordinal)) return;

        if (model == "feralwolf:feralwolf")
        {
            // This rig already carries the Seraph upper garment on its front torso.
            var shoulders = FindTorso(garment.Elements, "UpperTorso")?.FacesResolved;
            if (shoulders?[BlockFacing.UP.Index] is { Enabled: true, Uv.Length: 4 } top &&
                shoulders[BlockFacing.EAST.Index] is { Enabled: true, Uv.Length: 4 } fabric &&
                shoulders[BlockFacing.WEST.Index] is { Enabled: true } chest &&
                !string.IsNullOrEmpty(top.Texture) && top.Texture == fabric.Texture &&
                !top.Texture.EndsWith("null", StringComparison.Ordinal))
            {
                shoulders[BlockFacing.UP.Index] = RemapSurface(top, fabric, quarterTurn: true);
                shoulders[BlockFacing.WEST.Index] = RemapSurface(chest, top, quarterTurn: true);
            }
            return;
        }

        // The fox's named torso anchors have the opposite front-to-back order to the Seraph's.
        var rear = FindTorso(garment.Elements, "UpperTorso")?.FacesResolved;
        var front = FindTorso(garment.Elements, "LowerTorso")?.FacesResolved;
        int dorsal = BlockFacing.UP.Index;
        int towardHead = BlockFacing.WEST.Index;
        if (rear?[dorsal] is not { Enabled: true, Uv.Length: 4 } neckline ||
            front?[dorsal] is not { Enabled: true, Uv.Length: 4 } back ||
            rear[BlockFacing.EAST.Index] is not { Enabled: true, Uv.Length: 4 } shoulderFabric ||
            front[towardHead] is not { Enabled: true } neckSurface ||
            string.IsNullOrEmpty(neckline.Texture) || neckline.Texture != back.Texture ||
            neckline.Texture != shoulderFabric.Texture ||
            neckline.Texture.EndsWith("null", StringComparison.Ordinal))
            return;

        // Rotate the Seraph collar material a quarter turn around Z: east becomes up
        // and up becomes west, the face where the fox's neck projects from the chest.
        // Keep the fitted geometry, draw flags, and animated joints of the receiving faces.
        rear[dorsal] = RemapSurface(neckline, back);
        front[dorsal] = RemapSurface(back, shoulderFabric, quarterTurn: true);
        front[towardHead] = RemapSurface(neckSurface, neckline, quarterTurn: true);
    }

    private static ShapeElementFace RemapSurface(ShapeElementFace surface, ShapeElementFace material,
        bool quarterTurn = false) => new()
    {
        Texture = material.Texture,
        Uv = (float[])material.Uv.Clone(),
        Rotation = quarterTurn ? (material.Rotation + 270) % 360 : material.Rotation,
        Enabled = surface.Enabled,
        Glow = surface.Glow,
        ReflectiveMode = surface.ReflectiveMode,
        WindMode = surface.WindMode?.ToArray(),
        WindData = surface.WindData?.ToArray()
    };

    private static ShapeElement? FindTorso(ShapeElement[] elements, string anchor)
    {
        return Array.Find(elements, element => element.StepParentName == anchor &&
            element.Name?.EndsWith(anchor + "Origin", StringComparison.OrdinalIgnoreCase) == true);
    }
}

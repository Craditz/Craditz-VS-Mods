using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace Animalica.Compatibility;

public sealed class CompatUpstreamAssets : ModSystem
{
    // This runs after the game's JSON patches and before PlayerModelLib reads the model registry.
    public override double ExecuteOrder() => .17;

    public override void AssetsFinalize(ICoreAPI api)
    {
        if (!api.ModLoader.IsModEnabled("feverstonewilds") ||
            !GameVersion.IsAtLeastVersion(api.ModLoader.GetMod("feverstonewilds").Info.Version, "3.3.0")) return;

        var config = api.Assets.TryGet(new AssetLocation("feralpack:config/customplayermodels/feverstonewilds-compat.json"));
        if (config == null || config.ToObject<JObject>()["feverstone-griffon"]?["SkinnableParts"] is not JArray parts) return;
        var body = Choices(parts, "feverstone-griffon-body");
        var wings = Choices(parts, "feverstone-griffon-wings");
        if (body == null || wings == null || parts.Root is not JObject registry) return;

        bool changed = false;
        foreach (string variant in new[] { "8", "9" })
        {
            string main = "entity/land/griffon/griffonskin" + variant;
            string wing = main + "Wing";
            if (api.Side == EnumAppSide.Client && (!Exists(api, main) || !Exists(api, wing))) continue;
            changed |= Add(body, variant, main);
            changed |= Add(wings, variant, wing);
        }
        if (changed) config.Data = Encoding.UTF8.GetBytes(registry.ToString(Formatting.None));
    }

    private static JArray? Choices(JArray parts, string code) => parts.OfType<JObject>()
        .FirstOrDefault(part => (string?)part["code"] == code)?["variants"] as JArray;

    private static bool Exists(ICoreAPI api, string path) =>
        api.Assets.Exists(new AssetLocation("feverstonewilds:textures/" + path + ".png"));

    private static bool Add(JArray choices, string code, string path)
    {
        if (choices.OfType<JObject>().Any(variant => (string?)variant["code"] == code)) return false;
        choices.Add(new JObject { ["code"] = code, ["texture"] = "feverstonewilds:" + path });
        return true;
    }
}

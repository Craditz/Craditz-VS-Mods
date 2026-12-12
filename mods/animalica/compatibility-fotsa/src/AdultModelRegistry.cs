using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace Animalica.FotSA;

public sealed class AdultModelRegistry : ModSystem
{
    // Apply after the JSON patches and before Core and PlayerModelLib consume the registries.
    public override double ExecuteOrder() => .055;

    public override void AssetsLoaded(ICoreAPI api)
    {
        var source = api.Assets.Get(new AssetLocation("animalicacompatibility2:config/fotsa-adult-player-models.json"));
        foreach (var group in source.ToObject<JArray>().OfType<JObject>())
        {
            string provider = group.Value<string>("provider")!;
            string minimum = group.Value<string>("minVersion")!;
            if (!api.ModLoader.IsModEnabled(provider) ||
                !GameVersion.IsAtLeastVersion(api.ModLoader.GetMod(provider).Info.Version, minimum)) continue;

            var registry = api.Assets.Get(new AssetLocation(group.Value<string>("registry")!));
            var models = registry.ToObject<JObject>();
            int added = 0;
            foreach (var model in ((JObject)group["models"]!).Properties())
            {
                if (models.ContainsKey(model.Name)) continue;
                models.Add(model.Name, model.Value.DeepClone());
                added++;
            }
            registry.Data = Encoding.UTF8.GetBytes(models.ToString(Formatting.None));
            registry.IsPatched = true;
            api.Logger.Notification("[Animalica FotSA] Enabled {0} adult player models from {1}.", added, provider);
        }
    }
}

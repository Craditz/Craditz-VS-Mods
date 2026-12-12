using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

namespace Animalica.FotSA;

public sealed class UpstreamTextures : ModSystem
{
    public override double ExecuteOrder() => .17;
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;

    public override void AssetsFinalize(ICoreAPI api)
    {
        var map = api.Assets.Get(new AssetLocation("animalicacompatibility2:config/fotsa-upstream-textures.json"))
            .ToObject<Migration>();
        var aliased = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (legacy, current) in map.Textures)
        {
            var target = new AssetLocation(legacy);
            if (!api.Assets.Exists(target) && api.Assets.TryGet(new AssetLocation(current), false) is { } source)
            {
                api.Assets.Add(target, source);
                aliased.Add(legacy);
            }
        }

        int updated = 0;
        foreach (var (shapePath, layout) in map.Layouts)
        {
            if (!aliased.Contains(layout.LegacyTexture) ||
                api.Assets.TryGet(new AssetLocation(shapePath)) is not { } asset) continue;
            var shape = asset.ToObject<JObject>();
            int hits = 0;
            foreach (var element in shape.Descendants().OfType<JObject>())
            {
                if (element["name"]?.Value<string>() is not { } name ||
                    !layout.Elements.TryGetValue(name, out var replacements)) continue;
                foreach (var (direction, change) in replacements)
                {
                    if (element["faces"]?[direction] is not JObject face ||
                        face["texture"]?.Value<string>() != "#skin" ||
                        face["uv"]?.ToObject<double[]>() is not { Length: 4 } uv ||
                        !uv.Append(face["rotation"]?.Value<double>() ?? 0).SequenceEqual(change[0])) continue;
                    face["uv"] = new JArray(change[1].Take(4));
                    face["rotation"] = change[1][4];
                    hits++;
                }
            }
            if (hits != layout.Elements.Values.Sum(faces => faces.Count))
            {
                api.Logger.Warning("[Animalica FotSA] Skipped an adult cattle UV remap because the selector was modified: {0}", shapePath);
                continue;
            }
            asset.Data = Encoding.UTF8.GetBytes(shape.ToString(Formatting.None));
            asset.IsPatched = true;
            updated++;
        }
        if (aliased.Count > 0)
            api.Logger.Notification("[Animalica FotSA] Resolved {0} relocated skin textures and updated {1} adult cattle UV layouts.",
                aliased.Count, updated);
    }

    private sealed class Migration
    {
        public Dictionary<string, string> Textures { get; init; } = new(StringComparer.Ordinal);
        public Dictionary<string, AtlasLayout> Layouts { get; init; } = new(StringComparer.Ordinal);
    }

    private sealed class AtlasLayout
    {
        public string LegacyTexture { get; init; } = "";
        public Dictionary<string, Dictionary<string, double[][]>> Elements { get; init; } = new(StringComparer.Ordinal);
    }
}

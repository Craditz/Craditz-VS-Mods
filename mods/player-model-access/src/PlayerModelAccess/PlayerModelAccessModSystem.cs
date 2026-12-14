using System;
using System.Collections.Generic;
using System.Linq;
using PlayerModelLib;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace PlayerModelAccess;

public sealed class PlayerModelAccessModSystem : ModSystem
{
    private const string ConfigFileName = "PlayerModelAccess.json";
    private const string DefaultModelCode = "seraph";
    private const string EnabledModelsKey = "playermodelaccess:enabledModels";

    private ICoreAPI? api;
    private CustomModelsSystem? modelSystem;
    private PlayerModelAccessConfig config = new();

    public override double ExecuteOrder() => 0.22;

    public override void Start(ICoreAPI api)
    {
        this.api = api;
        if (api.Side == EnumAppSide.Server)
        {
            config = api.LoadModConfig<PlayerModelAccessConfig>(ConfigFileName) ?? new();
        }

        modelSystem = api.ModLoader.GetModSystem<CustomModelsSystem>(true);
        modelSystem.OnCustomModelsLoaded += ApplyModelAccess;

        if (modelSystem.ModelsLoaded)
        {
            ApplyModelAccess();
        }
    }

    public override void StartServerSide(ICoreServerAPI server)
    {
        // The world configuration travels with server identification, before the
        // client builds its first character picker. Refresh it on every world load.
        server.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
        {
            if (modelSystem is null || !modelSystem.ModelsLoaded) return;
            string[] enabled = modelSystem.CustomModels
                .Where(pair => pair.Value.Enabled)
                .Select(pair => pair.Key)
                .ToArray();
            server.World.Config[EnabledModelsKey] = new StringArrayAttribute(enabled);
        });
    }

    public override void Dispose()
    {
        if (modelSystem is not null)
        {
            modelSystem.OnCustomModelsLoaded -= ApplyModelAccess;
        }

        modelSystem = null;
        api = null;
    }

    private void ApplyModelAccess()
    {
        if (api is null || modelSystem is null)
        {
            return;
        }

        if (api.Side == EnumAppSide.Client)
        {
            // Never rewrite a player's singleplayer configuration on remote joins.
            if (api.World.Config?[EnabledModelsKey] is not StringArrayAttribute roster)
            {
                api.Logger.Warning("[playermodelaccess] No server model list received. Keeping PML defaults.");
                return;
            }

            var allowed = new HashSet<string>(roster.value, StringComparer.OrdinalIgnoreCase);
            foreach ((string code, CustomModelData model) in modelSystem.CustomModels)
            {
                model.Enabled = allowed.Contains(code);
            }

            api.Logger.Notification("[playermodelaccess] Applied server model list ({0} enabled).", allowed.Count);
            return;
        }

        HashSet<string> legacyDisabled = new(
            config.DisabledModels
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim()),
            StringComparer.OrdinalIgnoreCase);

        Dictionary<string, ModelAccessEntry> configuredEntries = new(StringComparer.OrdinalIgnoreCase);
        foreach (ModelAccessEntry entry in config.Models)
        {
            if (string.IsNullOrWhiteSpace(entry.InternalName))
            {
                continue;
            }

            string internalName = entry.InternalName.Trim();
            if (!configuredEntries.TryAdd(internalName, entry))
            {
                api.Logger.Warning("[playermodelaccess] Duplicate model entry in config: {0}; keeping the first entry.", internalName);
            }
        }

        int disabledCount = 0;
        int configuredCount = 0;
        List<ModelAccessEntry> generatedEntries = new();
        HashSet<string> availableModels = new(modelSystem.CustomModels.Keys, StringComparer.OrdinalIgnoreCase);

        foreach ((string modelCode, CustomModelData modelData) in modelSystem.CustomModels.OrderBy(entry => entry.Key))
        {
            bool isDefault = IsDefaultModel(modelCode);
            bool hasConfiguredEntry = configuredEntries.TryGetValue(modelCode, out ModelAccessEntry? configuredEntry);
            bool isLegacyDisabled = legacyDisabled.Contains(modelCode);
            bool enabled = hasConfiguredEntry ? configuredEntry!.Enabled : !isLegacyDisabled;

            if (hasConfiguredEntry || isLegacyDisabled)
            {
                configuredCount++;
            }

            modelData.Enabled = enabled;
            if (!enabled)
            {
                disabledCount++;
            }

            generatedEntries.Add(new ModelAccessEntry
            {
                InternalName = modelCode,
                Enabled = enabled
            });

            if (config.DiagnosticLogging) api.Logger.Notification(
                "[playermodelaccess] Model {0}: {1}{2}",
                modelCode,
                isDefault ? enabled ? "default seraph (enabled)" : "default seraph (disabled)" : enabled ? "enabled" : "disabled",
                string.Empty);
        }

        foreach (string configuredCode in configuredEntries.Keys.Concat(legacyDisabled).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!availableModels.Contains(configuredCode))
            {
                generatedEntries.Add(new ModelAccessEntry
                {
                    InternalName = configuredCode,
                    Enabled = configuredEntries.TryGetValue(configuredCode, out var entry) && entry.Enabled
                });
                if (config.DiagnosticLogging)
                    api.Logger.Notification("[playermodelaccess] Retained settings for unavailable model: {0}", configuredCode);
            }
        }

        config.Models = generatedEntries;
        config.DisabledModels.Clear();
        api.StoreModConfig(config, ConfigFileName);

        api.Logger.Notification(
            "[playermodelaccess] Enumerated {0} PML models; disabled {1}; configured entries found {2}. Wrote the model list to ModConfig/{3}. Models remain loaded. PML enablePlayerModel grants remain available.",
            modelSystem.CustomModels.Count,
            disabledCount,
            configuredCount,
            ConfigFileName);
    }

    private static bool IsDefaultModel(string modelCode)
    {
        return string.Equals(modelCode, DefaultModelCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(modelCode, "game:" + DefaultModelCode, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class PlayerModelAccessConfig
{
    public bool DiagnosticLogging { get; set; }
    public List<ModelAccessEntry> Models { get; set; } = new();

    // Kept only so configs from Player Model Access 0.1.0 can be migrated.
    public List<string> DisabledModels { get; set; } = new();
}

public sealed class ModelAccessEntry
{
    public string InternalName { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;
}

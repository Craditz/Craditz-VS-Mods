using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace AnimalicaCore.ConfigKitIntegration;

public sealed class AnimalicaConfigKitSystem : ModSystem
{
    private const string CompanionId = "feralkinshipcompanions";
    private const string GuideDomain = "feralkinshipcompanions-guide";
    private const string GuideCache = "craditzmodsettings-bramble.json";

    private ModSystem? configKit;
    private MethodInfo? registerConfig;
    private EventInfo? openedEvent;
    private Action? onOpened;
    private ICoreClientAPI? brambleClient;
    private long brambleListener;

    // ConfigKit initializes its registry in StartPre at 0.01.
    public override double ExecuteOrder() => 0.02;

    public override void StartPre(ICoreAPI api)
    {
        if (!api.ModLoader.IsModEnabled("configkit") || api.ModLoader.IsModEnabled("configlib")
            || api.ModLoader.IsModEnabled("autoconfiglib")) return;
        configKit = api.ModLoader.GetModSystem("ConfigKit.ConfigKitModSystem");
        Type? type = configKit?.GetType();
        registerConfig = type?.GetMethod("RegisterManagedConfig",
            [typeof(string), typeof(object), typeof(string), typeof(Action), typeof(Action<string>), typeof(Action)]);
        if (registerConfig == null) return;

        Register(api, "animalicacore", "AnimalicaCore.json", new AnimalicaCoreConfig());
        if (api is ICoreClientAPI client)
        {
            RegisterClient(client);
        }
        else if (api is ICoreServerAPI server)
        {
            RegisterServer(server);
        }
    }

    private void RegisterServer(ICoreServerAPI api)
    {
        Register(api, "animalicabodytools", "AnimalicaBodyTools.json", new BodyToolOptions());
        Register(api, "feralkinship", "FeralKinship.json", new FeralTamingOptions());
        Register(api, CompanionId, "FeralKinshipCompanions.json", new CompanionOptions());
        Register(api, "tamablesfotsa", "TamablesFotsa.json", new FotsaOptions());
        Register(api, "tamablescritters", "TamablesCritters.json", new CritterOptions());
        if (Register(api, "playermodelaccess", "PlayerModelAccess.json", new ModelOptions()))
        {
            // Player Model Access writes its discovered models during asset finalization.
            // Refresh before ConfigKit sends its registry so Save cannot restore the initial list.
            api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
            {
                object? config = GetConfig("playermodelaccess");
                config?.GetType().GetMethod("TryReadFromFile", Type.EmptyTypes)?.Invoke(config, null);
            });
        }
        var radio = new RadioServerOptions();
        Register(api, "custommusicradio", "custommusicradio.json", radio,
            changed: () => LiveSettings.UpdateRadioRange(api, radio.MaxListeningRange));
        Register(api, "rustboundexpansion", "rustboundexpansion.json", new CodexOptions());
        Register(api, "buildyourown", "BuildYourOwn.json", new BuildOptions());
    }

    private void RegisterClient(ICoreClientAPI api)
    {
        Register(api, "animalicacore", "AnimalicaFirstPerson.json", new AnimalicaFirstPersonConfig(),
            domain: "animalicacore-firstperson", name: "Animalica Core • First person");

        var abilities = new AbilitiesOptions();
        Register(api, "animalicaabilities", "AnimalicaAbilities.Client.json", abilities,
            saved: () => LiveSettings.UpdateAbilities(api, abilities));

        Register(api, CompanionId, "feralkinshipcompanions-ui.json", new CompanionJournalOptions(),
            domain: "feralkinshipcompanions-journal", name: "Feral Kinship Companions • Journal",
            saved: () => LiveSettings.ReloadJournal(api));

        var radio = new RadioClientOptions();
        Register(api, "custommusicradio", "custommusicradio-client.json", radio,
            domain: "custommusicradio-client", name: "Custom Music Radio • Personal",
            saved: () => LiveSettings.UpdateRadioDownload(api, radio.AcceptServerAudioFiles));

        RegisterBramble(api);
    }

    private bool Register(ICoreAPI api, string modId, string file, object options,
        string? domain = null, string? name = null, Action? saved = null, Action? changed = null)
    {
        if (!api.ModLoader.IsModEnabled(modId) || registerConfig == null || configKit == null) return false;
        domain ??= modId;
        try
        {
            // Skip malformed owner input. A settings screen must not silently replace it.
            JsonObject? current = api.LoadModConfig(file);
            if (current != null && current.Token is not JObject)
            {
                api.Logger.Warning("[AnimalicaCore] ConfigKit: {0} must contain a JSON object.", file);
                return false;
            }

            PreserveLegacySettings(api, file, current?.Token as JObject);
            Action? onSave = saved == null ? null : () => Queue(api, saved, domain);
            Action<string>? onChange = changed == null ? null : _ => Queue(api, changed, domain);
            registerConfig.Invoke(configKit, [domain, options, file, null, onChange, onSave]);

            if (GetConfig(domain) == null) return false;
            if (name != null)
            {
                configKit.GetType().GetMethod("SetConfigDisplayName")?.Invoke(configKit, [domain, name]);
            }
            return true;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or TargetInvocationException)
        {
            api.Logger.Warning("[AnimalicaCore] ConfigKit: Could not register {0}: {1}", domain, exception.GetBaseException().Message);
            return false;
        }
    }

    private object? GetConfig(string domain)
        => configKit?.GetType().GetMethod("GetConfig")?.Invoke(configKit, [domain]);

    private static void PreserveLegacySettings(ICoreAPI api, string file, JObject? current)
    {
        // ConfigKit materializes defaults during managed registration. Keep the same
        // migration precedence as the owning mods before they load their settings.
        if (file == "AnimalicaFirstPerson.json" && current == null)
        {
            var legacy = api.LoadModConfig("AnimalicaFirstPersonSeraphTest.json");
            if (legacy?.Token is JObject) api.StoreModConfig(legacy, file);
        }
        if (file == "FeralKinshipCompanions.json" && current != null
            && current.GetValue("IdleSounds", StringComparison.OrdinalIgnoreCase) is not JValue { Type: JTokenType.Boolean }
            && current.GetValue("EnableSourceIdleTaskSounds", StringComparison.OrdinalIgnoreCase) is JValue { Type: JTokenType.Boolean } idle)
        {
            current["IdleSounds"] = idle.DeepClone();
            api.StoreModConfig(new JsonObject(current), file);
        }
    }

    private static void Queue(ICoreAPI api, Action action, string domain)
    {
        api.Event.EnqueueMainThreadTask(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception) when (exception is TargetInvocationException or MemberAccessException or ArgumentException)
            {
                api.Logger.Warning("[AnimalicaCore] ConfigKit: Live update of {0} failed: {1}", domain, exception.GetBaseException().Message);
            }
        }, "animalicacore-configkit-" + domain);
    }

    private void RegisterBramble(ICoreClientAPI api)
    {
        var bramble = LiveSettings.Bramble.TryCreate(api);
        if (bramble == null || configKit == null) return;
        var options = new BrambleOptions();
        string current = options.HintMode;
        bool requested = false;
        bool pending = false;
        object? previousState = null;
        if (!Register(api, CompanionId, GuideCache, options, GuideDomain,
            "Feral Kinship Companions • Bramble", saved: () =>
            {
                if (options.HintMode == "Unavailable" || options.HintMode == current) return;
                bramble.SetHintMode(options.HintMode);
                current = options.HintMode;
            })) return;

        void UpdateDisplayedHint(string mode)
        {
            object? setting = configKit.GetType().GetMethod("GetSetting")?.Invoke(configKit, [GuideDomain, "HintMode"]);
            setting?.GetType().GetProperty("Value")?.SetValue(setting, new JsonObject(new JValue(mode)));
        }

        openedEvent = configKit.GetType().GetEvent("ConfigWindowOpened");
        onOpened = () =>
        {
            requested = pending;
            current = LiveSettings.Bramble.ReadHintMode(bramble.ReadState()) ?? "Unavailable";
            UpdateDisplayedHint(current);
        };
        openedEvent?.AddEventHandler(configKit, onOpened);

        brambleClient = api;
        brambleListener = api.Event.RegisterGameTickListener(_ =>
        {
            var dialog = api.Gui.OpenedGuis.FirstOrDefault(gui => gui.GetType().FullName == "ConfigKit.Gui.ConfigDialog");
            bool viewingGuide = dialog?.GetType().GetProperty("Domain")?.GetValue(dialog) is string domain && domain == GuideDomain;
            if (!viewingGuide && !pending) return;

            object? state = bramble.ReadState();
            if (pending && state != null && !ReferenceEquals(state, previousState))
            {
                pending = false;
                // The native Refresh request also opens the journal. A preference lookup should leave the settings window open.
                if (LiveSettings.Bramble.IsSilentReply(state))
                {
                    api.Gui.OpenedGuis.FirstOrDefault(gui => gui.GetType().Name == "GuiDialogFeralKinshipGuide")?.TryClose();
                }
                if (current == "Unavailable" && LiveSettings.Bramble.ReadHintMode(state) is string mode)
                {
                    current = mode;
                    if (options.HintMode == "Unavailable")
                    {
                        UpdateDisplayedHint(mode);
                        if (viewingGuide)
                        {
                            dialog!.GetType().GetMethod("Recompose", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(dialog, null);
                        }
                    }
                }
            }
            if (viewingGuide && !requested && current == "Unavailable"
                && !api.Gui.OpenedGuis.Any(gui => gui.GetType().Name == "GuiDialogFeralKinshipGuide"))
            {
                previousState = state;
                requested = pending = true;
                bramble.RequestState();
            }
        }, 100);
    }

    public override void Dispose()
    {
        if (configKit != null && onOpened != null) openedEvent?.RemoveEventHandler(configKit, onOpened);
        if (brambleListener != 0) brambleClient?.Event.UnregisterGameTickListener(brambleListener);
        brambleClient = null;
        brambleListener = 0;
        configKit = null;
    }
}

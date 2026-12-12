using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalicaCore.ConfigKitIntegration;

internal static class LiveSettings
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string CompanionType = "FeralKinshipCompanions.FeralKinshipCompanionSystem";
    private const string RadioType = "CustomMusicRadio.CustomMusicRadioSystem";

    internal static void UpdateAbilities(ICoreClientAPI api, AbilitiesOptions options)
    {
        var owner = api.ModLoader.GetModSystem("ScentTrails.AnimalicaClientSettingsSystem");
        object? settings = owner?.GetType().GetProperty("Settings", Instance)?.GetValue(owner);
        if (settings == null) return;

        var night = api.ModLoader.GetModSystem("ScentTrails.AnimalicaNightVisionSystem");
        bool nightStrengthChanged = SetEnum(settings, nameof(options.NightSightStrength), options.NightSightStrength);
        bool nightEnabledChanged = Set(settings, nameof(options.NightSightEnabled), options.NightSightEnabled);
        if (night != null && (nightStrengthChanged || nightEnabledChanged))
        {
            object? tuning = night.GetType().GetProperty("Tuning", Instance)?.GetValue(night);
            if (tuning != null)
            {
                if (nightStrengthChanged) InvokeEnum(tuning, "ApplyProfile", options.NightSightStrength);
                bool eligible = night.GetType().GetProperty("HasNightSightAbility", Instance)?.GetValue(night) is true;
                if (nightEnabledChanged) Set(tuning, "Enabled", eligible && options.NightSightEnabled);
            }
        }

        var scent = api.ModLoader.GetModSystem("ScentTrails.ScentTrailsSystem");
        bool scentStrengthChanged = SetEnum(settings, nameof(options.ScentStrength), options.ScentStrength);
        bool scentEnabledChanged = Set(settings, nameof(options.ScentEnabled), options.ScentEnabled);
        if (scent != null && scentStrengthChanged) InvokeEnum(scent, "SetScentStrength", options.ScentStrength);
        if (scent != null && scentEnabledChanged) scent.GetType().GetMethod("RefreshAbilityProfile", Instance)?.Invoke(scent, null);
    }

    internal static void ReloadJournal(ICoreClientAPI api)
    {
        var companion = api.ModLoader.GetModSystem(CompanionType);
        Type? type = companion?.GetType().Assembly.GetType("FeralKinshipCompanions.FeralKinshipCompanionUiSettings");
        var loaded = type?.GetField("loaded", Static);
        var ensureLoaded = type?.GetMethod("EnsureLoaded", Static);
        if (loaded == null || ensureLoaded == null) return;
        loaded.SetValue(null, false);
        ensureLoaded.Invoke(null, [api]);
    }

    internal static void UpdateRadioRange(ICoreAPI api, float range)
    {
        if (api is not ICoreServerAPI || !float.IsFinite(range) || range is < 16 or > 256) return;
        var radio = api.ModLoader.GetModSystem(RadioType);
        if (radio == null) return;
        object? options = radio.GetType().GetField("serverConfig", Instance)?.GetValue(radio);
        if (options != null) Set(options, "MaxListeningRange", range);
        Set(radio, "ServerRangeCap", range);
    }

    internal static void UpdateRadioDownload(ICoreAPI api, bool allowed)
    {
        var radio = api.ModLoader.GetModSystem(RadioType);
        radio?.GetType().GetField("acceptServerAudioFiles", Instance)?.SetValue(radio, allowed);
    }

    private static bool Set(object owner, string name, object value)
    {
        var property = owner.GetType().GetProperty(name, Instance);
        if (property?.PropertyType != value.GetType() || !property.CanWrite || Equals(property.GetValue(owner), value)) return false;
        property.SetValue(owner, value);
        return true;
    }

    private static bool SetEnum(object owner, string name, string value)
    {
        var type = owner.GetType().GetProperty(name, Instance)?.PropertyType;
        return type?.IsEnum == true && Enum.TryParse(type, value, true, out var choice) && choice != null
            && Enum.IsDefined(type, choice) && Set(owner, name, choice);
    }

    private static void InvokeEnum(object owner, string name, string value)
    {
        var method = owner.GetType().GetMethod(name, Instance);
        var parameters = method?.GetParameters();
        if (parameters is not { Length: 1 } || !parameters[0].ParameterType.IsEnum) return;
        if (Enum.TryParse(parameters[0].ParameterType, value, true, out var choice))
        {
            method!.Invoke(owner, [choice]);
        }
    }

    internal sealed class Bramble
    {
        private readonly ModSystem companion;
        private readonly MethodInfo readState;
        private readonly MethodInfo sendChoice;
        private readonly int setHintMode;
        private readonly int refresh;

        private Bramble(ModSystem companion, MethodInfo readState, MethodInfo sendChoice, int setHintMode, int refresh)
        {
            this.companion = companion;
            this.readState = readState;
            this.sendChoice = sendChoice;
            this.setHintMode = setHintMode;
            this.refresh = refresh;
        }

        internal static Bramble? TryCreate(ICoreClientAPI api)
        {
            var companion = api.ModLoader.GetModSystem(CompanionType);
            if (companion == null) return null;
            Type type = companion.GetType();
            MethodInfo? read = type.GetMethod("GetBrambleStateClient", Instance, Type.EmptyTypes);
            MethodInfo? send = type.GetMethod("SendBrambleChoice", Instance, [typeof(int), typeof(string)]);
            Type? request = type.Assembly.GetType("FeralKinshipCompanions.BrambleRequestPacket");
            var hint = request?.GetField("SetHintMode", Static)?.GetRawConstantValue();
            var refresh = request?.GetField("Refresh", Static)?.GetRawConstantValue();
            return read != null && send != null && hint is int action && refresh is int query
                ? new Bramble(companion, read, send, action, query) : null;
        }

        internal object? ReadState() => readState.Invoke(companion, null);

        internal static string? ReadHintMode(object? state)
        {
            if (state?.GetType().GetField("Open", Instance)?.GetValue(state) is not true) return null;
            return state.GetType().GetField("HintMode", Instance)?.GetValue(state) switch
            {
                "quiet" => "Quiet",
                "occasional" => "Occasional",
                "frequent" => "Frequent",
                _ => null
            };
        }

        internal void RequestState() => sendChoice.Invoke(companion, [refresh, string.Empty]);

        internal static bool IsSilentReply(object state)
        {
            Type type = state.GetType();
            return type.GetField("ShowOnboarding", Instance)?.GetValue(state) is false
                && type.GetField("DismissalPending", Instance)?.GetValue(state) is false
                && type.GetField("ResponseLine", Instance)?.GetValue(state) is string { Length: 0 };
        }

        internal void SetHintMode(string mode)
        {
            if (mode is "Quiet" or "Occasional" or "Frequent")
            {
                sendChoice.Invoke(companion, [setHintMode, mode.ToLowerInvariant()]);
            }
        }
    }
}

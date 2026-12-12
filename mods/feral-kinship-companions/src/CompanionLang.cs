using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace FeralKinshipCompanions;

internal static class CompanionLang
{
    private const string Domain = "feralkinshipcompanions:";

    internal static string Get(string key, params object[] args) => Lang.Get(Domain + key, args);

    internal static string For(IPlayer player, string key, params object[] args) =>
        Lang.GetL((player as IServerPlayer)?.LanguageCode ?? Lang.DefaultLocale, Domain + key, args);

    internal static string Label(string key, string? locale) =>
        locale == null ? Get(key) : Lang.GetL(locale, Domain + key);

    internal static string In(string locale, string key, string fallbackKey)
    {
        string qualifiedKey = Domain + key;
        string text = Lang.GetL(locale, qualifiedKey);
        return text == qualifiedKey ? Lang.GetL(locale, Domain + fallbackKey) : text;
    }

    // Authored dialogue uses named tokens, so obtain the template without composite formatting.
    internal static string Dialogue(string id, string fallback, string? locale = null)
    {
        string key = Domain + "dialogue-" + id;
        if (Lang.AvailableLanguages.TryGetValue(locale ?? Lang.CurrentLocale ?? Lang.DefaultLocale, out var language))
        {
            string text = language.GetUnformatted(key);
            if (!string.IsNullOrWhiteSpace(text) && text != key) return text;
        }
        if (Lang.AvailableLanguages.TryGetValue(Lang.DefaultLocale, out var english))
        {
            string text = english.GetUnformatted(key);
            if (!string.IsNullOrWhiteSpace(text) && text != key) return text;
        }
        return fallback;
    }
}

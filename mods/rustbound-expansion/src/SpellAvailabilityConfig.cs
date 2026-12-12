using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

namespace RustboundExpansion;

public sealed partial class SpellAvailabilitySystem
{
    internal const string ConfigFile = "rustboundexpansion-spells.json";
    internal const string LastValidFile = "rustboundexpansion-spells.last-valid.json";
    private const string Enabled = "enabled";
    private const string Disabled = "disabled";

    internal static string[] LoadConfiguration(string directory, ILogger logger)
    {
        string primaryPath = Path.Combine(directory, ConfigFile);
        string recoveryPath = Path.Combine(directory, LastValidFile);

        try
        {
            Directory.CreateDirectory(directory);
            var input = ReadIfPresent(primaryPath);
            var previous = ReadIfPresent(recoveryPath);
            if (input == null && previous != null)
                throw new InvalidDataException("The editable file is missing.");

            var settings = input == null ? new SpellAvailabilityConfig() : ReadSettings(input);
            var addedEntries = AddMissingEntries(settings);
            var normalized = JsonConvert.SerializeObject(settings, Formatting.Indented) + "\n";
            // Persist the policy before applying it, so a failed write cannot
            // leave the next restart falling back to an older, looser policy.
            if (previous != normalized)
                WriteAtomically(recoveryPath, normalized, overwrite: true);
            if (input == null || addedEntries)
                PopulateEditableFile(primaryPath, input, normalized, logger);
            return GetDisabledSpells(settings);
        }
        catch (Exception error) when (IsConfigError(error))
        {
            logger.Error("[CrookedCodex] Could not apply {0}: {1}", ConfigFile, error.Message);
        }

        try
        {
            if (ReadIfPresent(recoveryPath) is { } previous)
            {
                var settings = ReadSettings(previous);
                AddMissingEntries(settings);
                logger.Warning("[CrookedCodex] Using the last valid spell settings from {0}. Fix {1} and restart.",
                    LastValidFile, ConfigFile);
                return GetDisabledSpells(settings);
            }
        }
        catch (Exception error) when (IsConfigError(error))
        {
            logger.Error("[CrookedCodex] Could not use {0}: {1}", LastValidFile, error.Message);
        }

        logger.Error("[CrookedCodex] No valid spell settings are available. Codex spells are disabled until {0} is fixed and the world restarts.", ConfigFile);
        return Catalogue.Select(spell => spell.Id).ToArray();
    }

    internal static bool AddMissingEntries(SpellAvailabilityConfig settings)
    {
        bool changed = false;
        foreach (var name in GroupNames) changed |= settings.Groups.TryAdd(name, Enabled);
        foreach (var spell in Catalogue) changed |= settings.Spells.TryAdd(spell.Name, Enabled);
        return changed;
    }

    internal static string[] GetDisabledSpells(SpellAvailabilityConfig settings)
    {
        var groups = GroupNames.Where(name => HasValue(settings.Groups[name], Disabled)).ToHashSet();
        return Catalogue.Where(spell => HasValue(settings.Spells[spell.Name], Disabled)
                || groups.Contains(spell.School) || (spell.Mischief && groups.Contains("mischief")))
            .Select(spell => spell.Id).ToArray();
    }

    private static SpellAvailabilityConfig ReadSettings(string json)
    {
        var document = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        var settings = new SpellAvailabilityConfig();
        var sections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in document.Properties())
        {
            bool groups = string.Equals(section.Name, nameof(SpellAvailabilityConfig.Groups), StringComparison.OrdinalIgnoreCase);
            if (!groups && !string.Equals(section.Name, nameof(SpellAvailabilityConfig.Spells), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unknown section '{section.Name}'. Use 'Groups' or 'Spells'.");
            if (!sections.Add(section.Name))
                throw new InvalidDataException($"Duplicate section '{section.Name}'.");
            var target = groups ? settings.Groups : settings.Spells;
            if (section.Value is not JObject entries)
                throw new InvalidDataException($"'{section.Name}' must contain an object.");
            foreach (var entry in entries.Properties())
            {
                var name = groups
                    ? GroupNames.FirstOrDefault(name => string.Equals(name, entry.Name, StringComparison.OrdinalIgnoreCase))
                    : Catalogue.FirstOrDefault(spell => string.Equals(spell.Name, entry.Name, StringComparison.OrdinalIgnoreCase))?.Name;
                if (name == null)
                    throw new InvalidDataException($"Unknown entry '{entry.Path}'. Use the name from the generated list.");
                var value = entry.Value.Type == JTokenType.String ? entry.Value.Value<string>() : null;
                if (!HasValue(value, Enabled) && !HasValue(value, Disabled))
                    throw new InvalidDataException($"'{entry.Path}' must be \"enabled\" or \"disabled\".");
                if (!target.TryAdd(name, value))
                    throw new InvalidDataException($"Duplicate entry '{entry.Path}'.");
            }
        }
        return settings;
    }

    private static bool HasValue(string? value, string expected) =>
        string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsConfigError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;

    private static string? ReadIfPresent(string path)
    {
        try { return File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
    }

    private static void PopulateEditableFile(string path, string? input, string settings, ILogger logger)
    {
        try
        {
            if (ReadIfPresent(path) == input)
                WriteAtomically(path, settings, overwrite: input != null);
        }
        catch (Exception error) when (IsConfigError(error))
        {
            logger.Warning("[CrookedCodex] Could not update the editable list in {0}: {1}", ConfigFile, error.Message);
        }
    }

    private static void WriteAtomically(string path, string contents, bool overwrite)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, contents);
            File.Move(temporary, path, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}

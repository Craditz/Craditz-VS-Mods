using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace AnimalicaCore.ConfigKitIntegration;

internal sealed class AbilitiesOptions
{
    [Display(Name = "Night Sight")]
    [Description("Turn Night Sight on for models that have the ability.")]
    [Category("Night Sight, clientside")]
    public bool NightSightEnabled { get; set; } = true;

    [Display(Name = "Night Sight strength")]
    [Description("Choose how strongly Night Sight brightens darkness.")]
    [Category("Night Sight, clientside")]
    [AllowedValues("Weak", "Normal", "Strong")]
    public string NightSightStrength { get; set; } = "Strong";

    [Display(Name = "Scent")]
    [Description("Show scent trails when your model has the ability.")]
    [Category("Scent, clientside")]
    public bool ScentEnabled { get; set; }

    [Display(Name = "Scent strength")]
    [Description("Choose how strongly scent trails are displayed.")]
    [Category("Scent, clientside")]
    [AllowedValues("Weak", "Normal", "Strong")]
    public string ScentStrength { get; set; } = "Strong";
}

internal sealed class BodyToolOptions
{
    [Display(Name = "Tool restrictions")]
    [Description("Default reserves body tools for Animalica and limits ordinary tools for those models. Light lets everyone craft body tools and lets Animalica use ordinary tools. Disabled opens both tool types to everyone. Restart the world or server to apply.")]
    [AllowedValues("Default", "Light", "Disabled")]
    public string RestrictionMode { get; set; } = "Default";

    [Display(Name = "Diagnostic logging")]
    [Description("Log detailed body-tool actions for troubleshooting. Restart the world or server to apply.")]
    [Category("Advanced")]
    public bool DiagnosticLogging { get; set; }
}

internal sealed class FeralTamingOptions
{
    [Display(Name = "Allow adult taming")]
    [Description("Allow players to tame supported adults. Restart the world or server to apply.")]
    public bool AllowAdultTaming { get; set; } = true;

    [Display(Name = "Allow baby taming")]
    [Description("Allow players to tame supported young animals. Restart the world or server to apply.")]
    public bool AllowBabyTaming { get; set; }

    [Display(Name = "Tameable species")]
    [Description("Only species in this list can be tamed. An empty list disables all species. Restart the world or server to apply.")]
    public List<string> EnabledTamingAnimals { get; set; } = ["bear", "chicken", "deer", "fox", "gazelle", "goat", "hare", "hyena", "cat", "pig", "raccoon", "sheep", "wolf"];
}

internal sealed class CompanionOptions
{
    [Display(Name = "Companion hunger")]
    [Description("Enable the companion food meter and hunger effects. Restart the world or server to apply.")]
    public bool EnableCompanionFoodSystem { get; set; } = true;

    [Display(Name = "Companions use doors")]
    [Description("Let companions try to open compatible doors. Restart the world or server to apply.")]
    public bool AllowCompanionDoorUse { get; set; }

    [Display(Name = "Bramble")]
    [Description("Enable Bramble and the companion guide. Restart the world or server to apply.")]
    public bool EnableBramble { get; set; } = true;

    [Display(Name = "Mute companion dialogue")]
    [Description("Silence companion speech and conversations. Restart the world or server to apply.")]
    public bool StfuMode { get; set; }

    [Display(Name = "Animal idle sounds")]
    [Description("Play idle calls inherited from the source animal's behavior. Restart the world or server to apply.")]
    public bool IdleSounds { get; set; } = true;

    [Display(Name = "Diagnostic logging")]
    [Description("Log extra companion activity for troubleshooting. Restart the world or server to apply.")]
    [Category("Advanced")]
    public bool EnableDiagnosticLogging { get; set; }
}

internal sealed class CompanionJournalOptions
{
    [Display(Name = "Journal text size")]
    [Description("Scale text in the Companions journal. 1 is normal size.")]
    [Category("Journal, clientside")]
    [Range(0.5, double.MaxValue)]
    public double TextScale { get; set; } = 1.0;

    [Display(Name = "Journal theme")]
    [Description("Choose the appearance of the Companions journal.")]
    [Category("Journal, clientside")]
    [AllowedValues("warm-journal", "wildcard-premium", "moonlit-den", "foxfire-almanac")]
    public string Theme { get; set; } = "warm-journal";
}

internal sealed class BrambleOptions
{
    [Display(Name = "Bramble hints")]
    [Description("Choose how often Bramble gives unsolicited hints. The server saves this for you in this world.")]
    [Category("Guide, clientside")]
    [AllowedValues("Unavailable", "Quiet", "Occasional", "Frequent")]
    public string HintMode { get; set; } = "Unavailable";
}

internal sealed class FotsaOptions
{
    [Display(Name = "Taming age")]
    [Description("Choose which life stage players can tame. Restart the world or server to apply.")]
    [AllowedValues("Baby", "Adult")]
    public string TamingStage { get; set; } = "Baby";
}

internal sealed class CritterOptions
{
    [Display(Name = "Taming age")]
    [Description("Choose which life stage players can tame. Any allows both. Restart the world or server to apply.")]
    [AllowedValues("Young", "Baby", "Adult", "Any")]
    public string TamingStage { get; set; } = "Any";
}

internal sealed class ModelOptions
{
    [Display(Name = "Selectable player models")]
    [Description("Turn off a model to hide it from normal selection. The server can still grant it to specific players. Restart the world or server to apply.")]
    public List<ModelAccessOption> Models { get; set; } = [];

    [Display(Name = "Diagnostic logging")]
    [Description("Log the installed models and access rules for troubleshooting. Restart the world or server to apply.")]
    [Category("Advanced")]
    public bool DiagnosticLogging { get; set; }
}

internal sealed class ModelAccessOption
{
    [Display(Name = "Model code")]
    [Description("The Player Model Lib code for this installed model.")]
    [Key]
    public string InternalName { get; set; } = string.Empty;

    [Display(Name = "Available by default")]
    [Description("Allow players to select this model normally.")]
    public bool Enabled { get; set; } = true;
}

internal sealed class RadioServerOptions
{
    [Display(Name = "Maximum listening range")]
    [Description("Cap how far a radio can be heard, in blocks.")]
    [Range(16f, 256f)]
    public float MaxListeningRange { get; set; } = 256;
}

internal sealed class RadioClientOptions
{
    [Display(Name = "Accept server audio")]
    [Description("Allow the server to send radio tracks to your local audio cache.")]
    [Category("Radio, clientside")]
    public bool AcceptServerAudioFiles { get; set; } = true;
}

internal sealed class CodexOptions
{
    [Display(Name = "Meme cipher crafting")]
    [Description("Allow crafting of the joke ciphers. Restart the world or server to apply.")]
    public bool EnableMemeCipherCrafting { get; set; } = true;
}

internal sealed class BuildOptions
{
    [Display(Name = "Starting points")]
    [Description("Points available when building a new class. Restart the world or server to apply.")]
    [Range(0, 10000)]
    public int StartingPoints { get; set; } = 6;

    [Display(Name = "Maximum points from flaws")]
    [Description("Limit bonus points from taking flaws. Empty means no limit. Restart the world or server to apply.")]
    [Range(0, int.MaxValue)]
    public int? MaxFlawPoints { get; set; } = 3;

    [Display(Name = "Maximum number of flaws")]
    [Description("Limit how many flaws can be picked. Empty means no limit. Restart the world or server to apply.")]
    [Range(0, int.MaxValue)]
    public int? MaxFlaws { get; set; }
}

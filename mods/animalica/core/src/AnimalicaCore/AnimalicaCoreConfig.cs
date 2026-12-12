using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace AnimalicaCore;

public sealed class AnimalicaCoreConfig
{
    [Display(Name = "Animal traits")]
    [DescriptionAttribute("Give Animalica models their species traits. Restart the world or server to apply.")]
    [Category("Species")]
    [JsonProperty("enableRaceTraits")]
    public bool EnableRaceTraits { get; set; } = true;

    [Display(Name = "Override model sizes")]
    [DescriptionAttribute("Use these scale limits and default for supported models. Restart the world or server to apply.")]
    [Category("Sizing")]
    [JsonProperty("enableSizeOverrides")]
    public bool EnableSizeOverrides { get; set; } = true;

    [Display(Name = "Minimum scale")]
    [DescriptionAttribute("Smallest selectable scale. A value of 1 means the model's normal size. Restart the world or server to apply.")]
    [Category("Sizing")]
    [Range(0.01, 100.0)]
    [JsonProperty("sizeMinimum")]
    public double SizeMinimum { get; set; } = 0.5;

    [Display(Name = "Maximum scale")]
    [DescriptionAttribute("Largest selectable scale. A value of 1 means the model's normal size. Restart the world or server to apply.")]
    [Category("Sizing")]
    [Range(0.01, 100.0)]
    [JsonProperty("sizeMaximum")]
    public double SizeMaximum { get; set; } = 3.0;

    [Display(Name = "Default scale")]
    [DescriptionAttribute("Starting scale when choosing a model. It is kept within the configured limits. Restart the world or server to apply.")]
    [Category("Sizing")]
    [Range(0.01, 100.0)]
    [JsonProperty("defaultSize")]
    public double DefaultSize { get; set; } = 1.0;

    [Display(Name = "Keep Seraph eye height")]
    [DescriptionAttribute("Use the standard Seraph camera height regardless of Animalica model scale. Rejoin to apply.")]
    [Category("Accessibility, clientside")]
    [JsonProperty("keepSeraphEyeHeight")]
    public bool KeepSeraphEyeHeight { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("keepSeraphEyeHeightDescription")]
    public string KeepSeraphEyeHeightDescription { get; set; } = "Client-only accessibility option. When enabled, Animalica models use the default Seraph eye level without changing the selected model size.";

    [Display(Name = "Vanilla swimming depth")]
    [DescriptionAttribute("Use the vanilla two-block swimming threshold, so held torches can stay lit in one block of water. Restart the world or server to apply.")]
    [Category("Compatibility")]
    [JsonProperty("useDefaultSwimmingDepth")]
    public bool UseDefaultSwimmingDepth { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("useDefaultSwimmingDepthDescription")]
    public string UseDefaultSwimmingDepthDescription { get; set; } = "Server-authoritative compatibility option. When enabled, Animalica players use the vanilla two-block swimming threshold, so held torches remain lit in one-block water.";

    [Display(Name = "Cap large hitboxes")]
    [DescriptionAttribute("Limit larger collision dimensions to Seraph size. Visual scale and eye height stay independent. Restart the world or server to apply.")]
    [Category("Sizing")]
    [JsonProperty("capCollisionToSeraph")]
    public bool CapCollisionToSeraph { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("capCollisionToSeraphDescription")]
    public string CapCollisionToSeraphDescription { get; set; } = "Server-owned: cap each scaled Animalica collision dimension to the engine default Seraph size. Appearance and eye height are unchanged. Native posture reductions still apply.";

    [Display(Name = "Raise small hitboxes")]
    [DescriptionAttribute("Raise smaller collision dimensions to Seraph size. With both hitbox settings on, standing hitboxes use Seraph dimensions. Restart the world or server to apply.")]
    [Category("Sizing")]
    [JsonProperty("raiseCollisionToSeraph")]
    public bool RaiseCollisionToSeraph { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("raiseCollisionToSeraphDescription")]
    public string RaiseCollisionToSeraphDescription { get; set; } = "Server-owned: raise each scaled Animalica collision dimension to the engine default Seraph size. Both collision switches together give Seraph standing dimensions. Appearance and eye height are unchanged.";

    [Display(Name = "Species balance")]
    [DescriptionAttribute("Balanced uses the usual trait values. Distinct strengthens species differences. Wild allows the biggest bonuses and drawbacks. Restart the world or server to apply.")]
    [Category("Species")]
    [AllowedValues("Balanced", "Distinct", "Wild")]
    [JsonProperty("animalBalanceMode")]
    public string AnimalBalanceMode { get; set; } = "Balanced";

    [Browsable(false)]
    [JsonProperty("animalBalanceModeDescription")]
    public string AnimalBalanceModeDescription { get; set; } = "Options: Balanced, Distinct, Wild. Balanced uses the normal Core trait values. Distinct makes species traits stronger and more specialized while staying grounded. Wild prioritizes animal identity and comparison-to-human extremes over balance.";

    [Display(Name = "Animal class power")]
    [DescriptionAttribute("With Body Tools, Balanced is near vanilla class strength. Heroic gives stronger bonuses and sharper drawbacks. Restart the world or server to apply.")]
    [Category("Species")]
    [AllowedValues("Balanced", "Heroic")]
    [JsonProperty("animalClassPowerMode")]
    public string AnimalClassPowerMode { get; set; } = "Balanced";

    [Browsable(false)]
    [JsonProperty("animalClassPowerModeDescription")]
    public string AnimalClassPowerModeDescription { get; set; } = "Options: Balanced, Heroic. Balanced keeps Animalica Body Tools classes near vanilla class strength. Heroic is intended for worlds using stronger modded class packs and gives animal classes larger bonuses with sharper drawbacks. This setting only does anything when Animalica Body Tools is installed.";

    [Display(Name = "Animal food nutrition")]
    [DescriptionAttribute("Lets Animalica players eat the special foods their species can digest. Restart the world or server to apply.")]
    [Category("Species")]
    [JsonProperty("enableAnimalFoodNutrition")]
    public bool EnableAnimalFoodNutrition { get; set; } = true;

    [Browsable(false)]
    [JsonProperty("enableAnimalFoodNutritionDescription")]
    public string EnableAnimalFoodNutritionDescription { get; set; } = "Server-authoritative switch for Animalica's special animal foods. When disabled, Animalica models cannot eat recognized animal foods; ordinary foods keep their normal game rules.";

    [Display(Name = "Muzzle mode")]
    [DescriptionAttribute("Disable Animalica vocalizations. Restart the world or server to apply.")]
    [Category("Compatibility")]
    [JsonProperty("muzzleMode")]
    public bool MuzzleMode { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("muzzleModeDescription")]
    public string MuzzleModeDescription { get; set; } = "Server-authoritative compatibility switch. When enabled, Core disables the Animalica vocalization hotkeys and rejects vocalization requests.";

    [Display(Name = "Vanilla sitting")]
    [DescriptionAttribute("Use vanilla sitting and disable Animalica's custom sit, lay and posture camera changes. Restart the world or server to apply.")]
    [Category("Compatibility")]
    [JsonProperty("oldSit")]
    public bool OldSit { get; set; } = false;

    [Browsable(false)]
    [JsonProperty("oldSitDescription")]
    public string OldSitDescription { get; set; } = "Server-authoritative compatibility switch. When enabled, Core leaves vanilla sitting behavior in place and disables Core's sit, lay, and posture eye-height changes.";

    [Display(Name = "Animal cruelty riding")]
    [DescriptionAttribute("Lets any two player models ride together regardless of size or species. Both players must agree. Requires Carried. Restart the world or server to apply.")]
    [Category("Riding")]
    [JsonProperty("allowAnimalCrueltyRiding")]
    public bool AllowAnimalCrueltyRiding { get; set; }

    [Browsable(false)]
    [JsonProperty("allowAnimalCrueltyRidingDescription")]
    public string AllowAnimalCrueltyRidingDescription { get; set; } = "Server setting for Carried player riding. Lets any player model ride or carry a rider regardless of size or species. Rides still require player consent.";
}

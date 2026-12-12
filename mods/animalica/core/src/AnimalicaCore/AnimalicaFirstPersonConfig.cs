using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace AnimalicaCore;

public sealed class AnimalicaFirstPersonConfig
{
    public const string DefaultDescription = "Client-only Seraph first-person animation proxy for Animalica models. Disabled by default. Enable or disable it in AnimalicaFirstPerson.json; when enabled, use F9 to tune independent camera-space hand offsets.";
    public const float DefaultMainHandOffsetX = 1.05f;
    public const float DefaultMainHandOffsetY = -0.55f;
    public const float DefaultMainHandOffsetZ = 0f;
    public const float DefaultOffHandOffsetX = -0.45f;
    public const float DefaultOffHandOffsetY = -0.65f;
    public const float DefaultOffHandOffsetZ = 0.80f;
    public const float DefaultPositionStep = 0.05f;

    [Display(Name = "Seraph first-person hands")]
    [DescriptionAttribute("Show Seraph hands in first person while using an Animalica model. Rejoin to apply.")]
    [Category("First person, clientside")]
    [JsonProperty("enabled")]
    public bool Enabled { get; set; } = false;

    [Display(Name = "Hand rotation")]
    [DescriptionAttribute("Rotation of the first-person hand model in degrees. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("seraphYawDegrees")]
    public float SeraphYawDegrees { get; set; } = -90f;

    [Display(Name = "Main hand X")]
    [DescriptionAttribute("Move the main hand along the camera's X axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("mainHandOffsetX")]
    public float MainHandOffsetX { get; set; } = DefaultMainHandOffsetX;

    [Display(Name = "Main hand Y")]
    [DescriptionAttribute("Move the main hand along the camera's Y axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("mainHandOffsetY")]
    public float MainHandOffsetY { get; set; } = DefaultMainHandOffsetY;

    [Display(Name = "Main hand Z")]
    [DescriptionAttribute("Move the main hand along the camera's Z axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("mainHandOffsetZ")]
    public float MainHandOffsetZ { get; set; } = DefaultMainHandOffsetZ;

    [Display(Name = "Off hand X")]
    [DescriptionAttribute("Move the off hand along the camera's X axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("offHandOffsetX")]
    public float OffHandOffsetX { get; set; } = DefaultOffHandOffsetX;

    [Display(Name = "Off hand Y")]
    [DescriptionAttribute("Move the off hand along the camera's Y axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("offHandOffsetY")]
    public float OffHandOffsetY { get; set; } = DefaultOffHandOffsetY;

    [Display(Name = "Off hand Z")]
    [DescriptionAttribute("Move the off hand along the camera's Z axis. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [JsonProperty("offHandOffsetZ")]
    public float OffHandOffsetZ { get; set; } = DefaultOffHandOffsetZ;

    [Display(Name = "F9 adjustment step")]
    [DescriptionAttribute("How far one nudge in the F9 hand tuning menu moves a hand. Rejoin to apply.")]
    [Category("Advanced, clientside")]
    [Range(0.001f, float.MaxValue)]
    [JsonProperty("positionStep")]
    public float PositionStep { get; set; } = DefaultPositionStep;

    [Browsable(false)]
    [JsonProperty("description")]
    public string Description { get; set; } = DefaultDescription;
}

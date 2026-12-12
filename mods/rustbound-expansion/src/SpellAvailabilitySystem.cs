using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ProtoBuf;
using rustboundmagic.src;
using rustboundmagic.src.common.blockentity.station;
using rustboundmagic.src.common.item.tool;
using rustboundmagic.src.common.item.tool.spellcasting;
using rustboundmagic.src.system.abstracts;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace RustboundExpansion;

public sealed class SpellAvailabilityConfig
{
    public Dictionary<string, string?> Groups { get; set; } = new();
    public Dictionary<string, string?> Spells { get; set; } = new();
}

[ProtoContract]
public sealed class SpellAvailabilityPacket
{
    [ProtoMember(1)] public string[] Disabled { get; set; } = [];
}

public sealed partial class SpellAvailabilitySystem : ModSystem
{
    private const string Channel = "rustboundexpansion-spells";

    internal sealed record Entry(string Id, string Name, string School, bool Mischief = false);

    internal static readonly Entry[] Catalogue = new Entry[]
    {
        new(ExpansionSystem.ResonanceId, "Resonance I", "alteration"),
        new(ExpansionSystem.BrittleId, "Brittle Sigil I", "evocation"),
        new(ExpansionSystem.ArcId, "Arc Lightning I", "evocation"),
        new(ExpansionSystem.BurstId, "Burst of Speed I", "alteration")
    }
        .Concat(BacklogCatalog.All.Concat(NextCatalog.All).Concat(UtilityCatalog.All)
            .Concat(BloodCatalog.All).Concat(BulwarkCatalog.All).Concat(GrenadeCatalog.All)
            .Concat(FieldCatalog.All).Select(d => new Entry(d.Id, d.Name, d.School)))
        .Concat(MemeCatalog.All.Select(d => new Entry(d.Id, d.Name, d.School, Mischief: true)))
        .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    private static readonly string[] GroupNames = Catalogue.Select(d => d.School).Append("mischief")
        .Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();

    private static readonly ConditionalWeakTable<IWorldAccessor, Dictionary<string, bool>> Restrictions = new();
    private IWorldAccessor? world;
    private ICoreServerAPI? server;
    private ICoreClientAPI? client;

    public override void Start(ICoreAPI api) =>
        api.Network.RegisterChannel(Channel).RegisterMessageType<SpellAvailabilityPacket>();

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        world = api.World;
        SetDisabled(world, LoadConfiguration(Path.Combine(api.DataBasePath, "ModConfig"), api.Logger));
        api.Event.PlayerNowPlaying += SyncToPlayer;
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        api.Network.GetChannel(Channel).SetMessageHandler<SpellAvailabilityPacket>(packet =>
        {
            world = api.World;
            SetDisabled(world, packet.Disabled);
        });
        api.Event.LeaveWorld += ClearWorld;
    }

    private void SyncToPlayer(IServerPlayer player)
    {
        if (server != null && world != null && Restrictions.TryGetValue(world, out var disabled))
            server.Network.GetChannel(Channel).SendPacket(new SpellAvailabilityPacket { Disabled = disabled.Keys.ToArray() }, player);
    }

    internal static void SetDisabled(IWorldAccessor world, IEnumerable<string> ids) =>
        Restrictions.AddOrUpdate(world, ids.ToDictionary(id => id, _ => false, StringComparer.Ordinal));

    internal static bool Allows(IWorldAccessor? world, string? id) =>
        world == null || id == null || !Restrictions.TryGetValue(world, out var disabled) || !disabled.ContainsKey(id);

    private void ClearWorld()
    {
        if (world != null) Restrictions.Remove(world);
        world = null;
    }

    public override void Dispose()
    {
        if (server != null) server.Event.PlayerNowPlaying -= SyncToPlayer;
        if (client != null) client.Event.LeaveWorld -= ClearWorld;
        ClearWorld();
    }

    internal static void Install(Harmony harmony)
    {
        foreach (var type in new[] { typeof(ItemToolStaffRM), typeof(ItemToolBasicWandRM), typeof(ItemToolProtoWandRM),
                     typeof(ItemToolSummoningStaffRM), typeof(ItemToolSpellScrollRM) })
            harmony.Patch(AccessTools.DeclaredMethod(type, nameof(CollectibleObject.OnHeldInteractStart)),
                transpiler: new(typeof(SpellAvailabilitySystem), nameof(CastChecks)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemToolStaffRM), nameof(CollectibleObject.OnHeldInteractStop)),
            transpiler: new(typeof(SpellAvailabilitySystem), nameof(StaffCompletionChecks)));

        foreach (var type in typeof(ExpansionSpell).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(ExpansionSpell))))
            if (AccessTools.DeclaredMethod(type, nameof(SpellBase.OnCastStop)) is { } castStop)
                harmony.Patch(castStop, prefix: new(typeof(SpellAvailabilitySystem), nameof(AllowSpellEffect)));

        var forge = typeof(BlockEntityStationSpellforgeRM);
        harmony.Patch(AccessTools.DeclaredMethod(forge, "CalculateNewSpellToDiscover"),
            transpiler: new(typeof(SpellAvailabilitySystem), nameof(ResearchChecks)));
        foreach (var method in new[] { "GetSpellNameAvailableForResearch", "GetSpellNameAvailableForResearchAllSpellsInTier" })
            harmony.Patch(AccessTools.DeclaredMethod(forge, method),
                transpiler: new(typeof(SpellAvailabilitySystem), nameof(ResearchTooltipChecks)));
    }

    // Add the world's Codex restrictions to the checks Rustbound already runs on cast start.
    private static IEnumerable<CodeInstruction> CastChecks(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.Field(typeof(RustboundMagic), nameof(RustboundMagic.DisabledSpellStatusDictionary));
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (!instruction.LoadsField(field))
            {
                yield return instruction;
                continue;
            }
            replaced++;
            yield return new CodeInstruction(OpCodes.Ldarg_2).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            yield return CodeInstruction.Call(typeof(SpellAvailabilitySystem), nameof(CastRestrictions));
        }
        if (replaced != 1) throw new InvalidOperationException("Unsupported Rustbound cast restriction layout.");
    }

    private static IEnumerable<KeyValuePair<string, bool>> CastRestrictions(EntityAgent caster)
    {
        var native = RustboundMagic.DisabledSpellStatusDictionary;
        return Restrictions.TryGetValue(caster.World, out var disabled) && disabled.Count > 0
            ? native.Concat(disabled) : native;
    }

    private static bool AllowSpellEffect(ExpansionSpell __instance, EntityAgent __2) =>
        Allows(__2?.World, __instance.Id);

    private static IEnumerable<CodeInstruction> StaffCompletionChecks(IEnumerable<CodeInstruction> instructions)
    {
        var duration = AccessTools.DeclaredMethod(typeof(ItemToolSpellcastingRM), "GetCurrentCastDuration");
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(duration)) continue;
            replaced++;
            yield return new CodeInstruction(OpCodes.Ldarg_3);
            yield return CodeInstruction.Call(typeof(SpellAvailabilitySystem), nameof(GatedStaffDuration));
        }
        if (replaced != 1) throw new InvalidOperationException("Unsupported Rustbound staff completion layout.");
    }

    // Keep native ring/cast cleanup and abort before prism inscription or durability costs.
    private static float GatedStaffDuration(float duration, EntityAgent caster) =>
        Allows(caster.World, caster.WatchedAttributes.GetString("entitybehavior-castingtool-currentlyselectedspell-name_rm"))
            ? duration : float.PositiveInfinity;

    private static IEnumerable<CodeInstruction> ResearchChecks(IEnumerable<CodeInstruction> instructions) =>
        ReplaceResearchCheck(instructions, OpCodes.Ldarg_1, nameof(Researchable));

    private static IEnumerable<CodeInstruction> ResearchTooltipChecks(IEnumerable<CodeInstruction> instructions) =>
        ReplaceResearchCheck(instructions, OpCodes.Ldarg_0, nameof(ShowInResearchTooltip));

    private static IEnumerable<CodeInstruction> ReplaceResearchCheck(IEnumerable<CodeInstruction> instructions,
        OpCode loadContext, string replacement)
    {
        var getter = AccessTools.PropertyGetter(typeof(SpellBase), nameof(SpellBase.ResearchableBySpellforge));
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (!instruction.Calls(getter))
            {
                yield return instruction;
                continue;
            }
            replaced++;
            yield return new CodeInstruction(loadContext).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            yield return CodeInstruction.Call(typeof(SpellAvailabilitySystem), replacement);
        }
        if (replaced != 1) throw new InvalidOperationException("Unsupported Rustbound spell research layout.");
    }

    private static bool Researchable(SpellBase spell, EntityPlayer player) =>
        spell.ResearchableBySpellforge && Allows(player.World, spell.Id);

    private static bool ShowInResearchTooltip(SpellBase spell, BlockEntity forge) =>
        spell.ResearchableBySpellforge && Allows(forge.Api?.World, spell.Id);
}

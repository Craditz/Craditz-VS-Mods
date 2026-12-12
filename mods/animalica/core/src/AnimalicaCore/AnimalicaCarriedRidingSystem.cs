using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace AnimalicaCore;

public sealed class AnimalicaCarriedRidingSystem : ModSystem
{
    private const string Ride = "animalica-ride";
    private const string RiderSteeredRide = "animalica-ride-rider";
    private const string HarmonyId = "animalicacore.carried-riding";
    private const string SteeringCommand = "animalicaridesteering";
    private const string SteeringHotkey = "animalica-ride-steering";
    private const string DriverAttribute = "animalicaRideDriver";
    private const string ProfilesAsset = "animalicacore:config/animalica/carried-riding-profiles.json";
    private const int RideMotionGraceMs = 160;

    private static readonly string[] ElkRiderElements =
        ["LowerTorso", "UpperTorso", "UpperFootR", "UpperFootL", "LowerFootR", "LowerFootL"];
    private static readonly AnimationMetaData ElkIdle = ElkSeat("rideelk-idle");
    private static readonly AnimationMetaData ElkWalk = ElkSeat("rideelk-walk");
    private static readonly AnimationMetaData AnimalSit = AnimalSeat("sit");
    private static readonly AnimationMetaData AnimalSitIdle = AnimalSeat("sitidle");
    private static readonly RidingProfile Seraph = new() { Load = 1, Width = 0.56f, Length = 0.45f };
    private static readonly ConditionalWeakTable<EntityPlayer, MountTravel> mountTravel = new();

    private sealed class MountTravel
    {
        public long MovingUntil;
    }

    private static AnimationMetaData ElkSeat(string animation) => new AnimationMetaData
    {
        Code = "animalica-ride-" + animation, Animation = animation, WithFpVariant = true, ClientSide = true,
        BlendMode = EnumAnimationBlendMode.Average,
        ElementWeight = ElkRiderElements.ToDictionary(element => element, _ => 80f),
        ElementBlendMode = ElkRiderElements.ToDictionary(element => element, _ => EnumAnimationBlendMode.Average,
            StringComparer.OrdinalIgnoreCase)
    }.Init();

    private static AnimationMetaData AnimalSeat(string animation) => new AnimationMetaData
    {
        Code = "animalica-ride-" + animation, Animation = animation, ClientSide = true,
        BlendMode = EnumAnimationBlendMode.Average, EaseInSpeed = 12, EaseOutSpeed = 12
    }.Init();

    private sealed class RidingProfile
    {
        public float Load { get; set; }
        public float Width { get; set; }
        public float Length { get; set; }
        public float[] Seat { get; set; } = [];
        public float ModelSizeFactor { get; set; } = 1;
        public float Limit { get; set; }
        public string? Tier { get; set; }

        public bool Valid => float.IsFinite(Load) && Load > 0 && float.IsFinite(Width) && Width > 0 &&
            float.IsFinite(Length) && Length > 0 && float.IsFinite(Limit) && Limit >= 0 &&
            float.IsFinite(ModelSizeFactor) && ModelSizeFactor > 0 &&
            Seat is { Length: 3 } && Array.TrueForAll(Seat, float.IsFinite);
    }

    private readonly Dictionary<string, RidingProfile> profiles = new(StringComparer.OrdinalIgnoreCase);
    private Harmony? harmony;
    private System.Func<string, bool>? isCarryAnimation;
    private bool ready;

    public override double ExecuteOrder() => 0.08;
    public override bool ShouldLoad(ICoreAPI api) => api.ModLoader.IsModEnabled("carried");

    public override void Start(ICoreAPI api)
    {
        Type? behavior = AccessTools.TypeByName("Carried.EntityBehaviorCarry");
        Type? seat = AccessTools.TypeByName("Carried.CarrySeat");
        Type? type = AccessTools.TypeByName("Carried.CarryType");
        if (behavior == null || seat == null || type == null)
        {
            api.Logger.Warning("[AnimalicaCore] Player riding could not find the Carried seat and behavior.");
            return;
        }

        try
        {
            ModSystem carried = api.ModLoader.GetModSystem("Carried.CarriedModSystem")
                ?? throw new InvalidOperationException("Carried's mod system is unavailable.");
            MethodInfo classifyAnimation = AccessTools.Method(carried.GetType(), "IsCarryAnim", [typeof(string)])
                ?? throw new MissingMethodException(carried.GetType().FullName, "IsCarryAnim");
            isCarryAnimation = classifyAnimation.CreateDelegate<System.Func<string, bool>>(carried);
            harmony = new Harmony(HarmonyId);
            Patch(AccessTools.Method(behavior, "UpdatePullClient"), Hook(nameof(CaptureDirection), transpiler: true));
            Patch(AccessTools.Method(behavior, "ApplyPull", [typeof(EntityControls), typeof(float)]),
                Hook(nameof(ApplyRideDirection), prefix: true));
            Patch(AccessTools.PropertyGetter(behavior, "PullActive"), Hook(nameof(ShowRideMovement)));
            Patch(AccessTools.Method(behavior, "UpdatePullAnimClient"), Hook(nameof(UseNativeMountGait), prefix: true));
            Patch(AccessTools.Method(typeof(EntityAgent), nameof(EntityAgent.OnGameTick)),
                Hook(nameof(UseRideTravelForActivity), transpiler: true));
            Patch(AccessTools.Method(typeof(EntityBehaviorIdleAnimations), nameof(EntityBehaviorIdleAnimations.OnGameTick)),
                Hook(nameof(SkipMountIdleGestures), prefix: true));
            Patch(AccessTools.Method(behavior, "UpdateCarry"), Hook(nameof(CheckSeatDistance), transpiler: true));
            Patch(AccessTools.Method(behavior, "SetCarryingAttr"), Hook(nameof(ResetSteering)));
            Patch(AccessTools.Method(behavior, "BeginCarry"), Hook(nameof(SetInitialSteering)));
            Patch(AccessTools.PropertyGetter(seat, "SeatPosition"), Hook(nameof(PositionRider)));
            Patch(AccessTools.PropertyGetter(seat, "SuggestedAnimation"), Hook(nameof(SeatAnimation)));
            Patch(AccessTools.Method(behavior, "UpdateCarriedAnimClient"), Hook(nameof(UseMountedAnimation), prefix: true));
            Patch(AccessTools.Method(behavior, "OnStartAnimation",
                [typeof(AnimationMetaData).MakeByRefType(), typeof(EnumHandling).MakeByRefType()]),
                Hook(nameof(AllowMountedAnimation), prefix: true));
        }
        catch (Exception error)
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            api.Logger.Warning("[AnimalicaCore] Player riding could not activate with this Carried version: {0}", error);
        }
    }

    private static (HarmonyMethod? Prefix, HarmonyMethod? Postfix, HarmonyMethod? Transpiler) Hook(
        string name, bool prefix = false, bool transpiler = false)
    {
        var method = new HarmonyMethod(typeof(AnimalicaCarriedRidingSystem), name);
        return prefix ? (method, null, null) : transpiler ? (null, null, method) : (null, method, null);
    }

    private void Patch(MethodInfo? original,
        (HarmonyMethod? Prefix, HarmonyMethod? Postfix, HarmonyMethod? Transpiler) hooks)
    {
        if (original == null)
        {
            throw new MissingMethodException($"Carried hook for {hooks.Prefix?.method ?? hooks.Postfix?.method ?? hooks.Transpiler?.method}");
        }
        harmony!.Patch(original, prefix: hooks.Prefix, postfix: hooks.Postfix, transpiler: hooks.Transpiler);
    }

    public override void AssetsLoaded(ICoreAPI api)
    {
        profiles.Clear();
        ready = false;
        if (harmony == null) return;

        var loaded = api.Assets.TryGet(new AssetLocation(ProfilesAsset))?.ToObject<Dictionary<string, RidingProfile>>();
        if (loaded is not { Count: > 0 } || loaded.Values.Any(profile => !profile.Valid))
        {
            api.Logger.Warning("[AnimalicaCore] Player riding profiles are missing or invalid.");
            return;
        }

        foreach ((string code, RidingProfile profile) in loaded)
        {
            profiles.Add(code, profile);
        }
        foreach (var group in loaded.GroupBy(pair => pair.Key[(pair.Key.IndexOf(':') + 1)..], StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() == 1) profiles.TryAdd(group.Key, group.First().Value);
        }
        ready = true;
        api.Logger.Notification("[AnimalicaCore] Player riding enabled for {0} Carried mount profiles.",
            loaded.Values.Count(profile => profile.Limit > 0));
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        if (harmony == null) return;
        api.Input.RegisterHotKey(SteeringHotkey, Lang.Get("animalicacore:hotkey-ride-steering"),
            GlKeys.R, HotkeyType.CharacterControls, ctrlPressed: true);
        api.Input.SetHotKeyHandler(SteeringHotkey, _ =>
        {
            if (api.World.Player?.Entity is not EntityPlayer player ||
                !(ActiveRider(player) != null || MountedRider(player)))
            {
                return false;
            }
            api.SendChatMessage("/" + SteeringCommand);
            return true;
        });
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        if (harmony == null) return;
        api.ChatCommands.Create(SteeringCommand)
            .RequiresPlayer()
            .RequiresPrivilege(Privilege.chat)
            .WithDescription(Lang.Get("animalicacore:hotkey-ride-steering"))
            .HandleWith(ChangeSteering);
    }

    public override void Dispose()
    {
        ready = false;
        harmony?.UnpatchAll(HarmonyId);
        harmony = null;
        profiles.Clear();
    }

    internal static bool CanOfferRide(Entity? entity) =>
        entity is EntityPlayer && SystemFor(entity) is { ready: true } system &&
        (system.Profile(entity) is { Limit: > 0 } || UnrestrictedRiding(entity));

    internal static bool Allows(Entity? mount, Entity? rider)
    {
        if (mount is not EntityPlayer carrier || rider is not EntityPlayer passenger || carrier == passenger ||
            !carrier.Alive || !passenger.Alive || carrier.Swimming || carrier.ServerControls.Gliding ||
            carrier.Pos.Dimension != passenger.Pos.Dimension ||
            SystemFor(carrier) is not { ready: true } system)
        {
            return false;
        }

        if (UnrestrictedRiding(carrier)) return true;
        if (system.Profile(carrier) is not { Limit: > 0 } mountProfile) return false;

        RidingProfile? riderProfile = system.Profile(passenger);
        bool upright = UsesUprightPose(passenger, riderProfile);
        riderProfile ??= upright ? Seraph : null;
        return riderProfile != null && Fits(mountProfile.Limit, mountProfile.Tier, mountProfile.Width,
            mountProfile.Length, ScaleToProfile(carrier, mountProfile), riderProfile.Load, riderProfile.Width,
            riderProfile.Length, ScaleToProfile(passenger, riderProfile), upright);
    }

    internal static bool Fits(float limit, string? tier, float seatWidth, float seatLength, float mountScale,
        float load, float riderWidth, float riderLength, float riderScale, bool upright)
    {
        if (!float.IsFinite(mountScale) || mountScale <= 0 || !float.IsFinite(riderScale) || riderScale <= 0)
        {
            return false;
        }

        double carriedLoad = load * Math.Pow(riderScale, 3);
        double capacity = limit * Math.Pow(mountScale, 3);
        // A tiny-rider profile remains a tiny-rider profile even at the top of the size slider.
        if (tier == "tiny") capacity = Math.Min(capacity, 0.20);
        bool widthFits = riderWidth * riderScale <= seatWidth * mountScale * (upright ? 1.55f : 1.20f);
        return carriedLoad <= capacity && widthFits &&
            (upright || riderLength * riderScale <= seatLength * mountScale * 1.20f);
    }

    private static float ScaleToProfile(Entity entity, RidingProfile profile)
    {
        // Geometry is baked at the pack's nominal factor. PML's live render
        // size also includes server overrides and the player's slider value.
        float live = entity.Properties?.Client?.Size ?? 0;
        return float.IsFinite(live) && live > 0
            ? live / profile.ModelSizeFactor : entity.WatchedAttributes.GetFloat("entitySize", 1f);
    }

    private static AnimalicaCarriedRidingSystem? SystemFor(Entity entity) =>
        entity.Api?.ModLoader.GetModSystem<AnimalicaCarriedRidingSystem>();

    private static bool UnrestrictedRiding(Entity entity) =>
        entity.Api?.ModLoader.GetModSystem<AnimalicaCoreSystem>()?.AllowAnimalCrueltyRiding == true;

    private static bool UsesUprightPose(EntityPlayer rider, RidingProfile? profile) =>
        profile == null && AnimalicaCarriedHumanoidPolicy.Supports(rider);

    private RidingProfile? Profile(Entity entity) =>
        profiles.GetValueOrDefault(entity.WatchedAttributes.GetString("skinModel", "seraph"));

    internal static bool IsRideMode(string? code) => code is Ride or RiderSteeredRide;

    private static bool RideStyle(Entity entity) => IsRideMode(entity.WatchedAttributes.GetString("carryTypeCode"));

    private static bool MountedRider(EntityPlayer rider) =>
        rider.MountedOn?.Entity is EntityPlayer mount && RideStyle(mount) && RideStyle(rider) &&
        rider.WatchedAttributes.GetLong("carrierId") == mount.EntityId;

    private static EntityPlayer? ActiveRider(EntityPlayer mount)
    {
        if (!RideStyle(mount) || !mount.WatchedAttributes.GetBool("carrying") || !mount.Alive)
        {
            return null;
        }
        long riderId = mount.WatchedAttributes.GetLong("carryTargetId");
        return riderId != 0 && mount.World.GetEntityById(riderId) is EntityPlayer { Alive: true } rider &&
            rider.MountedOn?.Entity == mount ? rider : null;
    }

    private static bool RiderSteers(EntityPlayer mount)
    {
        long driver = mount.WatchedAttributes.GetLong(DriverAttribute);
        return driver != 0 && ActiveRider(mount)?.EntityId == driver;
    }

    internal static string CurrentRideMode(EntityPlayer mount) => RiderSteers(mount) ? RiderSteeredRide : Ride;

    internal static bool SelectSteering(Entity? carrier, string mode)
    {
        if (carrier is not EntityPlayer mount || mount.World.Side != EnumAppSide.Server ||
            ActiveRider(mount) is not EntityPlayer rider || !Allows(mount, rider))
        {
            return false;
        }

        SetSteering(mount, rider, mode == RiderSteeredRide);
        return true;
    }

    private static void SetSteering(EntityPlayer mount, EntityPlayer rider, bool grant)
    {
        if (grant == RiderSteers(mount))
        {
            return;
        }

        mount.WatchedAttributes.SetLong(DriverAttribute, grant ? rider.EntityId : 0);
        (rider.Player as IServerPlayer)?.SendMessage(GlobalConstants.CurrentChatGroup,
            Lang.Get(grant ? "animalicacore:ride-rider-steers" : "animalicacore:ride-mount-steers"),
            EnumChatType.Notification);
    }

    private static TextCommandResult ChangeSteering(TextCommandCallingArgs args)
    {
        if (args.Caller.Player?.Entity is EntityPlayer player)
        {
            if (ActiveRider(player) is EntityPlayer rider && Allows(player, rider))
            {
                bool grant = !RiderSteers(player);
                SetSteering(player, rider, grant);
                return TextCommandResult.Success(Lang.Get(grant
                    ? "animalicacore:ride-rider-steers" : "animalicacore:ride-mount-steers"));
            }

            if (MountedRider(player) && player.MountedOn?.Entity is EntityPlayer mount && RiderSteers(mount))
            {
                mount.WatchedAttributes.SetLong(DriverAttribute, 0);
                (mount.Player as IServerPlayer)?.SendMessage(GlobalConstants.CurrentChatGroup,
                    Lang.Get("animalicacore:ride-mount-steers"), EnumChatType.Notification);
                return TextCommandResult.Success(Lang.Get("animalicacore:ride-mount-steers"));
            }
        }
        return TextCommandResult.Error(Lang.Get("animalicacore:ride-no-control-change"));
    }

    private static void ResetSteering(IMountable __instance)
    {
        Entity mount = __instance.OnEntity;
        if (mount.World.Side == EnumAppSide.Server && mount.WatchedAttributes.GetLong(DriverAttribute) != 0)
        {
            mount.WatchedAttributes.RemoveAttribute(DriverAttribute);
        }
    }

    private static void SetInitialSteering(IMountable __instance, string? __result)
    {
        if (__result == null && __instance.OnEntity is EntityPlayer mount &&
            mount.WatchedAttributes.GetString("carryTypeCode") == RiderSteeredRide)
        {
            SelectSteering(mount, RiderSteeredRide);
        }
    }

    private static IEnumerable<CodeInstruction> CaptureDirection(IEnumerable<CodeInstruction> instructions) =>
        ExtendCalls(instructions,
            AccessTools.PropertyGetter(AccessTools.TypeByName("Carried.CarryType"), "HandHold"),
            AccessTools.Method(typeof(AnimalicaCarriedRidingSystem), nameof(CaptureRideDirection)),
            replace: false);

    private static bool CaptureRideDirection(bool handHold, IMountable behavior) =>
        handHold || behavior.OnEntity is EntityPlayer rider && MountedRider(rider);

    private static bool UseNativeMountGait(IMountable __instance, ref bool ___pullAnimStarted)
    {
        if (__instance.OnEntity is not EntityPlayer mount || ActiveRider(mount) == null) return true;

        // Release a previous Carried walk once before handing control to the native activity trigger.
        if (___pullAnimStarted)
        {
            ___pullAnimStarted = false;
            mount.AnimManager.StopAnimation("walk");
        }
        return false;
    }

    private static IEnumerable<CodeInstruction> UseRideTravelForActivity(IEnumerable<CodeInstruction> instructions) =>
        ExtendCalls(instructions, AccessTools.PropertyGetter(typeof(EntityControls), nameof(EntityControls.TriesToMove)),
            AccessTools.Method(typeof(AnimalicaCarriedRidingSystem), nameof(RideMovementActivity)),
            replace: false, expectedCalls: 2);

    private static bool RideMovementActivity(bool triesToMove, EntityAgent agent) =>
        agent is EntityPlayer mount && !mount.Swimming && !mount.ServerControls.IsFlying && ActiveRider(mount) != null
            ? HasHorizontalTravel(mount) : triesToMove;

    private static bool HasHorizontalTravel(EntityPlayer mount)
    {
        long now = mount.World.ElapsedMilliseconds;
        MountTravel travel = mountTravel.GetValue(mount, static _ => new MountTravel());
        Vec3d motion = mount.Pos.Motion;
        if (motion.X * motion.X + motion.Z * motion.Z > 0.000004) travel.MovingUntil = now + RideMotionGraceMs;
        return now < travel.MovingUntil;
    }

    private static bool SkipMountIdleGestures(EntityAgent ___eagent, string[]? ___randomIdleAnimations)
    {
        if (___eagent is not EntityPlayer mount || ActiveRider(mount) == null) return true;

        foreach (string clip in ___randomIdleAnimations ?? [])
        {
            if (mount.AnimManager.IsAnimationActive(clip)) mount.StopAnimation(clip);
        }
        return false;
    }

    private static IEnumerable<CodeInstruction> CheckSeatDistance(IEnumerable<CodeInstruction> instructions) =>
        ExtendCalls(instructions, AccessTools.Method(typeof(EntityPos), nameof(EntityPos.DistanceTo), [typeof(Vec3d)]),
            AccessTools.Method(typeof(AnimalicaCarriedRidingSystem), nameof(DistanceToRider)), replace: true);

    private static IEnumerable<CodeInstruction> ExtendCalls(IEnumerable<CodeInstruction> instructions,
        MethodInfo original, MethodInfo replacement, bool replace, int expectedCalls = 1)
    {
        List<CodeInstruction> code = instructions.ToList();
        if (code.Count(instruction => instruction.Calls(original)) != expectedCalls)
        {
            throw new InvalidOperationException($"Unexpected call pattern for {original?.Name}.");
        }
        for (int index = code.Count - 1; index >= 0; index--)
        {
            if (!code[index].Calls(original)) continue;

            var instance = new CodeInstruction(OpCodes.Ldarg_0);
            if (replace)
            {
                instance.MoveLabelsFrom(code[index]);
                instance.MoveBlocksFrom(code[index]);
                code.RemoveAt(index);
            }
            code.InsertRange(replace ? index : index + 1, [instance, new CodeInstruction(OpCodes.Call, replacement)]);
        }
        return code;
    }

    private static double DistanceToRider(EntityPos origin, Vec3d riderPos, IMountable behavior) =>
        behavior.OnEntity is EntityPlayer mount && ActiveRider(mount)?.MountedOn is IMountableSeat seat
            ? seat.SeatPosition.DistanceTo(riderPos) : origin.DistanceTo(riderPos);

    private static bool ApplyRideDirection(IMountable __instance, EntityControls __0, float __1,
        double ___pullX, double ___pullZ)
    {
        if (__instance.OnEntity is not EntityPlayer mount || !RiderSteers(mount))
        {
            return true;
        }
        if (!double.IsFinite(___pullX) || !double.IsFinite(___pullZ))
        {
            ___pullX = ___pullZ = 0;
        }

        double speed = __1 * GlobalConstants.BaseMoveSpeed * __0.MovespeedMultiplier *
            GlobalConstants.OverallSpeedMultiplier;
        __0.WalkVector.Set(___pullX * speed, 0, ___pullZ * speed);
        __0.FlyVector.Set(___pullX * speed, 0, ___pullZ * speed);
        if (___pullX != 0 || ___pullZ != 0)
        {
            float yaw = (float)Math.Atan2(___pullX, ___pullZ);
            float change = GameMath.AngleRadDistance(mount.WalkYaw, yaw);
            mount.WalkYaw = GameMath.Mod(mount.WalkYaw + GameMath.Clamp(change, -6 * __1, 6 * __1), GameMath.TWOPI);
        }
        return false;
    }

    private static void ShowRideMovement(IMountable __instance, double ___pullX, double ___pullZ, ref bool __result)
    {
        if (__instance.OnEntity is EntityPlayer mount && RiderSteers(mount))
        {
            __result = double.IsFinite(___pullX) && double.IsFinite(___pullZ) && (___pullX != 0 || ___pullZ != 0);
        }
    }

    private static bool UseMountedAnimation(IMountable __instance)
    {
        if (__instance.OnEntity is not EntityPlayer rider || !MountedRider(rider)) return true;

        // The seat can become active before Carried has received both players' carry attributes.
        // Retry the pose vanilla already selected if its start was blocked or the animator was rebuilt.
        AnimationMetaData? pose = rider.curMountedAnim;
        if (IsRidePose(pose) && !rider.TpAnimManager.IsAnimationActive(pose!.Animation))
        {
            rider.AnimManager.StartAnimation(pose);
        }
        return false;
    }

    private static bool IsRidePose(AnimationMetaData? pose) =>
        ReferenceEquals(pose, ElkIdle) || ReferenceEquals(pose, ElkIdle.FpVariant) ||
        ReferenceEquals(pose, ElkWalk) || ReferenceEquals(pose, ElkWalk.FpVariant) ||
        ReferenceEquals(pose, AnimalSit) || ReferenceEquals(pose, AnimalSitIdle);

    private static bool AllowMountedAnimation(IMountable __instance, AnimationMetaData __0, ref EnumHandling __1,
        ref bool __result)
    {
        if (__instance.OnEntity is not EntityPlayer player) return true;

        // These required Carried markers are empty and would dilute the native gait in the animator's blend.
        if (__0.Code is "animalicacore:ride-carrier-walk" or "animalicacore:ride-carrier-idle")
        {
            __1 = EnumHandling.PreventSubsequent;
            __result = false;
            return false;
        }

        bool useRiderPose = IsRidePose(__0) && MountedRider(player);
        bool useNativeMountAnimation = ActiveRider(player) != null &&
            SystemFor(player)?.isCarryAnimation?.Invoke(__0.Code) == false;
        if (!useRiderPose && !useNativeMountAnimation) return true;

        // Leave Carried's own overlays to its normal filter.
        __result = false;
        return false;
    }

    private static void SeatAnimation(IMountableSeat __instance, ref AnimationMetaData? __result)
    {
        if (__instance.Entity is EntityPlayer mount && RideStyle(mount))
        {
            if ((__instance.Passenger ?? ActiveRider(mount)) is not EntityPlayer rider) return;

            if (UsesUprightPose(rider, SystemFor(mount)?.Profile(rider)))
            {
                __result = HasHorizontalTravel(mount) ? ElkWalk : ElkIdle;
                return;
            }

            var animator = rider.TpAnimManager?.Animator;
            __result = animator?.GetAnimationState(AnimalSit.Animation) == null &&
                animator?.GetAnimationState(AnimalSitIdle.Animation) != null ? AnimalSitIdle : AnimalSit;
        }
    }

    private static void PositionRider(IMountableSeat __instance, EntityPos __result)
    {
        if (__instance.Entity is not EntityPlayer mount || __instance.Passenger is not EntityPlayer rider ||
            !RideStyle(mount) || SystemFor(mount) is not { ready: true } system)
        {
            return;
        }

        RidingProfile? profile = system.Profile(mount);
        if (profile is not { Limit: > 0 } && !UnrestrictedRiding(mount)) return;

        double forward = 0, right = 0, up;
        if (profile != null)
        {
            float scale = ScaleToProfile(mount, profile);
            if (!float.IsFinite(scale) || scale <= 0) return;
            forward = profile.Seat[0] * scale;
            up = (profile.Seat[1] + 0.01) * scale;
            right = profile.Seat[2] * scale;
        }
        else
        {
            // Unprofiled forms use the top of their current hitbox as a seat anchor.
            float height = mount.CollisionBox?.MaxY ?? 0;
            if (!float.IsFinite(height) || height <= 0) return;
            up = height + 0.01;
        }

        if (UsesUprightPose(rider, system.Profile(rider)))
        {
            float riderScale = ScaleToProfile(rider, Seraph);
            if (!float.IsFinite(riderScale) || riderScale <= 0) return;
            up -= 0.615 * riderScale;
        }

        // Carried supplies an interpolated origin for the local carrier.
        double sin = Math.Sin(__result.Yaw);
        double cos = Math.Cos(__result.Yaw);
        __result.SetPos(__result.X - sin * forward + cos * right, __result.Y + up,
            __result.Z - cos * forward - sin * right);
    }
}

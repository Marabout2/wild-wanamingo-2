// Ported from Misfits (https://github.com/Misfit-Sanctuary/nuclear-14): Content.Shared/_Misfits/Weapons/Ranged/ManualActionSystem.cs
// Changed for Wild Wanamingo: cycle with the cycle key (Space by default), by using the gun in hand (Z) or the Cycle
// verb. Holding either key while pulling the trigger slam-fires guns with ManualActionComponent.SlamFire.

using Content.Shared.ActionBlocker;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Content.Shared.Interaction.Events;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Input.Binding;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._Misfits.Weapons.Ranged;

public sealed partial class ManualActionSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ManualActionComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<ManualActionComponent, GunShotEvent>(OnShot);
        SubscribeLocalEvent<ManualActionComponent, ExaminedEvent>(OnExamine);
        // Before Wizden's gun system so an uncycled gun cycles instead of doing its default use action.
        SubscribeLocalEvent<ManualActionComponent, UseInHandEvent>(OnUseInHand, before: [typeof(SharedGunSystem)]);
        SubscribeLocalEvent<GunComponent, GetVerbsEvent<Verb>>(OnCycleVerb);
        SubscribeLocalEvent<ManualActionComponent, EntInsertedIntoContainerMessage>(OnInserted); // WW Change
        SubscribeLocalEvent<ManualActionComponent, GunRefreshModifiersEvent>(OnRefreshModifiers); // WW Change

        // WW Change start - the cycle key from Misfits. Use-in-hand (Z) is watched too, without handling it, so holding
        // either one slam-fires.
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.CycleFirearmAction,
                InputCmdHandler.FromDelegate(OnCyclePressed, OnCycleReleased, handle: false, outsidePrediction: false))
            .Bind(ContentKeyFunctions.UseItemInHand,
                InputCmdHandler.FromDelegate(OnUseKeyPressed, OnCycleReleased, handle: false, outsidePrediction: false))
            .Register<ManualActionSystem>();
        // WW Change end
    }

    // WW Change start
    public override void Shutdown()
    {
        CommandBinds.Unregister<ManualActionSystem>();
        base.Shutdown();
    }

    private void OnCyclePressed(ICommonSession? session)
    {
        if (session?.AttachedEntity is not { } user)
            return;

        SetCycleHeld(user, true);
        if (_hands.TryGetActiveItem(user, out var held))
            TryCycle(user, held.Value);
    }

    private void OnUseKeyPressed(ICommonSession? session)
    {
        // Use-in-hand already cycles through OnUseInHand; just remember the key is down.
        if (session?.AttachedEntity is { } user)
            SetCycleHeld(user, true);
    }

    private void OnCycleReleased(ICommonSession? session)
    {
        if (session?.AttachedEntity is { } user)
            SetCycleHeld(user, false);
    }

    public void SetCycleHeld(EntityUid user, bool held)
    {
        var input = EnsureComp<FirearmCycleInputComponent>(user);
        if (input.Held == held)
            return;

        input.Held = held;
        Dirty(user, input);

        // Slam-fire speeds the gun up while the key is held.
        if (_hands.TryGetActiveItem(user, out var gun) && TryComp<ManualActionComponent>(gun, out var manual) &&
            manual.SlamFire)
        {
            _guns.RefreshModifiers(gun.Value);
        }
    }

    /// <summary>
    /// True when <paramref name="user"/> holds the cycle key with a slam-fire gun in their active hand.
    /// </summary>
    public bool IsSlamFiring(EntityUid user, EntityUid gun)
    {
        return TryComp<ManualActionComponent>(gun, out var manual) && manual.SlamFire &&
               TryComp<FirearmCycleInputComponent>(user, out var input) && input.Held &&
               _hands.TryGetActiveItem(user, out var held) && held == gun;
    }

    private void OnRefreshModifiers(Entity<ManualActionComponent> ent, ref GunRefreshModifiersEvent args)
    {
        if (!ent.Comp.SlamFire ||
            !_containers.TryGetContainingContainer(ent.Owner, out var container) ||
            !IsSlamFiring(container.Owner, ent))
        {
            return;
        }

        args.FireRate = MathF.Max(args.FireRate, ent.Comp.SlamFireRate);
    }
    // WW Change end

    // WW Change start - a magazine's rounds start out "unspawned" (just a count). The client can't predict a
    // server entity out of that count, so after a quick cycle it saw an empty chamber, clicked, and the shooter
    // never heard the server's shot. Real rounds in the magazine can be predicted into the chamber.
    private void OnInserted(Entity<ManualActionComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == SharedGunSystem.MagazineSlot)
            SpawnMagazineRounds(ent);
    }

    private void SpawnMagazineRounds(EntityUid gun)
    {
        if (!_net.IsServer ||
            !HasComp<ChamberMagazineAmmoProviderComponent>(gun) ||
            !_containers.TryGetContainer(gun, SharedGunSystem.MagazineSlot, out var slot) ||
            slot.ContainedEntities.Count == 0 ||
            !TryComp<BallisticAmmoProviderComponent>(slot.ContainedEntities[0], out var mag) ||
            mag.UnspawnedCount <= 0 || mag.Proto == null)
        {
            return;
        }

        var magEnt = slot.ContainedEntities[0];
        var count = mag.UnspawnedCount;
        _guns.SetBallisticUnspawned((magEnt, mag), 0);
        var coords = Transform(magEnt).Coordinates;
        for (var i = 0; i < count; i++)
        {
            var round = Spawn(mag.Proto.Value, coords);
            if (!_guns.TryBallisticInsert((magEnt, mag), round, null, suppressInsertionSound: true))
                Del(round);
        }
    }
    // WW Change end

    private void OnAttemptShoot(Entity<ManualActionComponent> ent, ref AttemptShootEvent args)
    {
        // WW Change - slam-fire: holding the cycle key works the action as the trigger is pulled
        if (ent.Comp.NeedsCycle && IsSlamFiring(args.User, ent))
            TryCycle(args.User, ent, quiet: true);

        if (!ent.Comp.NeedsCycle)
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("gun-manual-action-needs-cycle");
    }

    private void OnShot(Entity<ManualActionComponent> ent, ref GunShotEvent args)
    {
        ent.Comp.NeedsCycle = true;
        Dirty(ent);
        SpawnMagazineRounds(ent); // WW Change - in case the magazine refilled itself
    }

    private void OnUseInHand(Entity<ManualActionComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !ent.Comp.NeedsCycle)
            return;

        args.Handled = TryCycle(args.User, ent);
    }

    private void OnCycleVerb(Entity<GunComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        var gun = ent.Owner;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("gun-ballistic-cycle"),
            Act = () => TryCycle(user, gun),
        });
    }

    /// <summary>
    /// Cycles the gun the user is holding in their active hand. Only that gun, so a live round isn't discarded
    /// from a gun in another hand or in storage.
    /// </summary>
    public bool TryCycle(EntityUid user, EntityUid gun, bool quiet = false) // WW Change - quiet: slam-fire skips the rack sound
    {
        if (!_hands.TryGetActiveItem(user, out var held) || held != gun ||
            !HasComp<GunComponent>(gun) ||
            !_blocker.CanInteract(user, gun) || !_blocker.CanUseHeldEntity(user, gun))
        {
            return false;
        }

        TryComp<ManualActionComponent>(gun, out var manual);

        if (TryComp<ChamberMagazineAmmoProviderComponent>(gun, out var chamber))
        {
            // Allow initial chambering after spawning or reloading an empty gun.
            if (manual is { NeedsCycle: false } && chamber.BoltClosed != false && _guns.GetChamberEntity(gun) != null)
                return false;

            if (chamber.CanRack)
                _guns.UseChambered(gun, chamber, user);
            else
                _guns.ToggleBolt(gun, chamber, user);
        }
        else if (manual != null)
        {
            if (!manual.NeedsCycle)
                return false;

            if (!quiet) // WW Change
                _audio.PlayPredicted(manual.CycleSound, gun, user);
        }
        else
        {
            var ev = new UseInHandEvent(user);
            RaiseLocalEvent(gun, ev);
            return ev.Handled;
        }

        if (manual != null)
        {
            manual.NeedsCycle = false;
            Dirty(gun, manual);
        }

        return true;
    }

    private void OnExamine(Entity<ManualActionComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.NeedsCycle
            ? "gun-manual-action-needs-cycle"
            : "gun-manual-action-examine"));
        if (ent.Comp.SlamFire) // WW Change
            args.PushMarkup(Loc.GetString("gun-manual-action-slam-fire"));
    }
}

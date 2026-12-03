using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._WW.Weapons.Ranged;

/// <summary>
/// Loads a <see cref="SingleLoadComponent"/> revolver one round per use from any ammo holder (speed loader, box,
/// magazine). Wizden would empty a speed loader into the cylinder in one go, and boxes couldn't load it at all.
/// </summary>
public sealed partial class SingleLoadSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SingleLoadComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(SharedGunSystem)]);
        SubscribeLocalEvent<SingleLoadComponent, ExaminedEvent>(OnExamined);
    }

    private void OnInteractUsing(Entity<SingleLoadComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            !TryComp<RevolverAmmoProviderComponent>(ent, out var revolver) ||
            !TryComp<BallisticAmmoProviderComponent>(args.Used, out var source))
        {
            return; // a loose round goes in through Wizden's revolver code as usual
        }

        args.Handled = true;

        // Taking a round spawns it if it was only counted; the client can't predict that entity, so the server does
        // the whole load and the client waits for it.
        if (_net.IsClient)
            return;

        var ammo = new List<(EntityUid? Entity, IShootable Shootable)>();
        RaiseLocalEvent(args.Used, new TakeAmmoEvent(1, ammo, Transform(args.Used).Coordinates, args.User));
        if (ammo.Count == 0 || ammo[0].Entity is not { } round)
            return;

        var spentBefore = CountSpent(revolver);
        if (_guns.TryRevolverInsert((ent, revolver), round, args.User))
        {
            // The gun system plays these "predicted", which skips the loader on the assumption their client already
            // did. It didn't (see above), so they get their own copy.
            if (CountSpent(revolver) < spentBefore)
                _audio.PlayEntity(revolver.SoundEject, args.User, ent);
            _audio.PlayEntity(revolver.SoundInsert, args.User, ent);
            return;
        }

        // Full, or the wrong calibre: put it back where it came from. (It just came out, so there's room; if not,
        // it's already lying at the holder's feet.)
        _guns.TryBallisticInsert((args.Used, source), round, args.User, suppressInsertionSound: true);
    }

    private static int CountSpent(RevolverAmmoProviderComponent revolver)
    {
        var count = 0;
        foreach (var chamber in revolver.Chambers)
        {
            if (chamber == false)
                count++;
        }

        return count;
    }

    private void OnExamined(Entity<SingleLoadComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("gun-single-load-examine"));
    }
}

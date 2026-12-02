using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._WW.Weapons.Cover;

/// <summary>
/// Lets shooters next to <see cref="F14CoverComponent"/> fire out through it while it stops shots from further away.
/// Projectiles are handled through <see cref="PreventCollideEvent"/>; hitscan weapons call
/// <see cref="TryGetBlockingCover"/> from HitscanBasicRaycastSystem (WW Change there), because their rays only look
/// at the Opaque layer and putting cover on it would also block examining things behind it.
/// </summary>
public sealed partial class F14CoverSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<F14CoverComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnPreventCollide(Entity<F14CoverComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || !TryComp<ProjectileComponent>(args.OtherEntity, out var projectile))
            return;

        var target = CompOrNull<TargetedProjectileComponent>(args.OtherEntity)?.Target;
        if (ShooterPasses(ent, projectile.Shooter, target))
            args.Cancelled = true;
    }

    /// <summary>
    /// True when a shot from <paramref name="shooter"/> goes through this cover rather than into it.
    /// </summary>
    public bool ShooterPasses(Entity<F14CoverComponent> cover, EntityUid? shooter, EntityUid? target)
    {
        if (target == cover.Owner || shooter is not { } user || TerminatingOrDeleted(user))
            return false;

        return _transform.InRange(cover.Owner, user, cover.Comp.PassRange);
    }

    /// <summary>
    /// Finds the nearest cover along a hitscan ray that stops it, closer than <paramref name="maxDistance"/>.
    /// </summary>
    public bool TryGetBlockingCover(MapCoordinates from, System.Numerics.Vector2 direction, float maxDistance,
        EntityUid? shooter, EntityUid? target, out RayCastResults hit)
    {
        hit = default;
        if (maxDistance <= 0f)
            return false;

        var ray = new CollisionRay(from.Position, direction, (int) CollisionGroup.BulletImpassable);
        foreach (var result in _physics.IntersectRay(from.MapId, ray, maxDistance, shooter, false))
        {
            if (!TryComp<F14CoverComponent>(result.HitEntity, out var cover)
                || ShooterPasses((result.HitEntity, cover), shooter, target))
                continue;

            hit = result;
            return true; // results are sorted by distance
        }

        return false;
    }
}

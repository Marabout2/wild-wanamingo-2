using System.Numerics;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._WW.Weapons.Cover;

/// <summary>
/// Lets shooters next to <see cref="F14CoverComponent"/> fire out over it while it stops shots from further away.
/// A shot that goes over cover next to the shooter stays over it for as long as the cover it crosses keeps joining
/// up (each piece within <see cref="F14CoverComponent.PassRange"/> of the last), so firing at a shallow angle over
/// your own wall doesn't get caught by the next sandbag along. A gap, or a separate wall further out, stops it.
/// Projectiles are handled through <see cref="PreventCollideEvent"/>; hitscan weapons call
/// <see cref="TryGetBlockingCover"/> from HitscanBasicRaycastSystem (WW Change there), because their rays only look
/// at the Opaque layer and putting cover on it would also block examining things behind it.
/// </summary>
public sealed partial class F14CoverSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// How far around the shooter to look for the cover they're behind (covers the default PassRange).
    /// </summary>
    private const float SeedRange = 2f;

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
        if (projectile.Shooter is not { } shooter || TerminatingOrDeleted(shooter) || target == ent.Owner)
            return;

        if (ShooterPasses(ent, shooter, target))
        {
            args.Cancelled = true;
            return;
        }

        // Further along: retrace the bullet's path from the shooter to see whether it's still over joined-up cover.
        // Collision order between cover pieces isn't guaranteed, so this can't rely on what the bullet touched first.
        var velocity = _physics.GetMapLinearVelocity(args.OtherEntity);
        if (velocity.LengthSquared() < 0.0001f)
            return;

        var from = _transform.GetMapCoordinates(shooter);
        var coverPos = _transform.GetMapCoordinates(ent.Owner);
        if (from.MapId != coverPos.MapId)
            return;

        var distance = (coverPos.Position - from.Position).Length() + 1f;
        var ray = new CollisionRay(from.Position, Vector2.Normalize(velocity), (int) CollisionGroup.BulletImpassable);
        var hits = _physics.IntersectRay(from.MapId, ray, distance, shooter, false);
        if (WalkCover(hits, shooter, target, ent.Owner, out _) == CoverWalk.PassedTarget)
            args.Cancelled = true;
    }

    /// <summary>
    /// True when <paramref name="shooter"/> is close enough to this cover to fire out over it.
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
    public bool TryGetBlockingCover(MapCoordinates from, Vector2 direction, float maxDistance,
        EntityUid? shooter, EntityUid? target, out RayCastResults hit)
    {
        hit = default;
        if (maxDistance <= 0f)
            return false;

        var ray = new CollisionRay(from.Position, direction, (int) CollisionGroup.BulletImpassable);
        var hits = _physics.IntersectRay(from.MapId, ray, maxDistance, shooter, false);
        return WalkCover(hits, shooter, target, null, out hit) == CoverWalk.Blocked;
    }

    private enum CoverWalk : byte
    {
        Clear,
        Blocked,
        PassedTarget,
    }

    /// <summary>
    /// Walks the cover along a shot's path (hits sorted nearest first). Cover next to the shooter is passed over, and
    /// so is each piece joined to the last one passed. The first other piece blocks the shot.
    /// Stops early with <see cref="CoverWalk.PassedTarget"/> if <paramref name="stopAt"/> is passed over.
    /// </summary>
    private CoverWalk WalkCover(IEnumerable<RayCastResults> hits, EntityUid? shooter, EntityUid? target,
        EntityUid? stopAt, out RayCastResults blockedBy)
    {
        blockedBy = default;

        // The shooter's own wall: the cover they're crouched behind. A shallow shot may first cross the wall a tile
        // or two along, so the chain starts from all of it, not from the first piece the shot touches.
        var passed = new List<EntityUid>();
        if (shooter is { } user && !TerminatingOrDeleted(user))
        {
            foreach (var near in _lookup.GetEntitiesInRange<F14CoverComponent>(_transform.GetMapCoordinates(user), SeedRange))
            {
                if (ShooterPasses(near, user, target))
                    passed.Add(near);
            }
        }

        foreach (var hit in hits)
        {
            if (!TryComp<F14CoverComponent>(hit.HitEntity, out var cover))
                continue;

            var passes = ShooterPasses((hit.HitEntity, cover), shooter, target) ||
                         target != hit.HitEntity && JoinsPassed(hit.HitEntity, cover.PassRange, passed);

            if (!passes)
            {
                blockedBy = hit;
                return CoverWalk.Blocked;
            }

            if (hit.HitEntity == stopAt)
                return CoverWalk.PassedTarget;

            passed.Add(hit.HitEntity);
        }

        return CoverWalk.Clear;
    }

    private bool JoinsPassed(EntityUid cover, float range, List<EntityUid> passed)
    {
        foreach (var other in passed)
        {
            if (other != cover && !TerminatingOrDeleted(other) && _transform.InRange(cover, other, range))
                return true;
        }

        return false;
    }
}

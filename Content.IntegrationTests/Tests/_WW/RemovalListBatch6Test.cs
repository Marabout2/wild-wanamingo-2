#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Physics;
using Content.Shared.Slippery;
using Content.Shared.Weapons.Melee;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-11-28 team removal list, batch 6: the ice pick hits harder, barbed wire lets bullets through, cuts whoever
/// touches or walks over it and doesn't drain stamina, and the wooden cross works as a crucifix.
/// </summary>
public sealed class RemovalListBatch6Test : GameTest
{
    private static readonly EntProtoId IcePick = "F14IcePick";
    private static readonly EntProtoId Razorwire = "F14BarricadeRazorwire";

    [Test]
    public async Task IcePickHitsHarder()
    {
        var server = Pair.Server;
        var proto = server.ProtoMan.Index(IcePick);
        await server.WaitAssertion(() =>
        {
            Assert.That(proto.TryGetComponent<MeleeWeaponComponent>(out var melee, server.EntMan.ComponentFactory));
            Assert.That(melee!.Damage.DamageDict["Piercing"].Float(), Is.EqualTo(26f));
        });
    }

    [Test]
    public async Task FenceLetsBulletsThroughAndCuts()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        EntityUid fence = default;
        await server.WaitPost(() => fence = entMan.SpawnEntity("F14BarbedWireFence", map.GridCoords));

        await server.WaitAssertion(() =>
        {
            const int bulletMask = (int) (CollisionGroup.Impassable | CollisionGroup.BulletImpassable);
            const int mobMask = (int) CollisionGroup.MobMask;
            var fixtures = entMan.GetComponent<FixturesComponent>(fence).Fixtures.Values.ToList();
            Assert.That(fixtures.Any(f => (f.CollisionLayer & bulletMask) != 0), Is.False, "bullets still hit the fence");
            Assert.That(fixtures.Any(f => f.Hard && (f.CollisionLayer & mobMask) != 0), "people can walk through the fence");
            Assert.That(entMan.HasComponent<DamageContactsComponent>(fence), "touching the fence doesn't hurt");
        });
    }

    [Test]
    public async Task RazorwireDoesNoStaminaDamage()
    {
        var server = Pair.Server;
        var proto = server.ProtoMan.Index(Razorwire);
        await server.WaitAssertion(() =>
        {
            Assert.That(proto.TryGetComponent<SlipperyComponent>(out var slip, server.EntMan.ComponentFactory));
            Assert.That(slip!.StaminaDamage, Is.Zero);
        });
    }

    [Test]
    public async Task CrossTakesAPerson()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        EntityUid captor = default, victim = default, cross = default;
        await server.WaitPost(() =>
        {
            cross = entMan.SpawnEntity("F14Cross", map.GridCoords);
            captor = entMan.SpawnEntity("MobHuman", map.GridCoords);
            victim = entMan.SpawnEntity("MobHuman", map.GridCoords);
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var buckle = entMan.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(victim, captor, cross, popup: false), "couldn't lash someone to the cross");
            Assert.That(buckle.IsBuckled(victim));
            Assert.That(entMan.GetComponent<StrapComponent>(cross).BuckledEntities, Does.Contain(victim));
        });
    }
}

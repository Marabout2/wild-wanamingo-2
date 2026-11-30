#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Shared._Misfits.Addictions;
using Content.Shared._WW.Weapons.Scopes;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Wieldable;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-11-29 code audit fixes. Withdrawal slows you on the client too (it was server-only, so movement
/// rubber-banded) and stops slowing you once you're clean (it used to stick). Taking a scope off a gun while
/// looking through it gives you your normal speed back.
/// </summary>
public sealed class AuditFixesTest : GameTest
{
    private static readonly EntProtoId Rifle = "F14WeaponSniperHunting";
    private static readonly EntProtoId Scope = "F14WeaponScope6x";

    [Test]
    public async Task WithdrawalSlowdownIsPredictedAndEnds()
    {
        var server = Pair.Server;
        var client = Pair.Client;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        EntityUid human = default;
        var normalSpeed = 0f;
        await server.WaitPost(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            normalSpeed = entMan.GetComponent<MovementSpeedModifierComponent>(human).CurrentWalkSpeed;
            entMan.AddComponent<AddictedComponent>(human);
            entMan.System<SharedAddictionSystem>().SetWithdrawalEffects(human, speedPenalty: 0.5f);
        });
        await Pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var speed = entMan.GetComponent<MovementSpeedModifierComponent>(human).CurrentWalkSpeed;
            Assert.That(speed, Is.EqualTo(normalSpeed * 0.5f).Within(0.01f), "withdrawal should halve walking speed");
        });

        // The client has to know about the penalty, or it predicts full speed and gets snapped back.
        await client.WaitAssertion(() =>
        {
            var clientHuman = client.EntMan.GetEntity(server.EntMan.GetNetEntity(human));
            Assert.That(client.EntMan.GetComponent<AddictedComponent>(clientHuman).WithdrawalSpeedPenalty, Is.EqualTo(0.5f));
        });

        await server.WaitPost(() => entMan.RemoveComponent<AddictedComponent>(human));
        await Pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var speed = entMan.GetComponent<MovementSpeedModifierComponent>(human).CurrentWalkSpeed;
            Assert.That(speed, Is.EqualTo(normalSpeed).Within(0.01f), "getting clean should give full speed back");
        });
    }

    [Test]
    public async Task RemovingAnActiveScopeRestoresSpeed()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var scopes = entMan.System<WWScopeSystem>();
            var slots = entMan.System<ItemSlotsSystem>();
            var user = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var rifle = entMan.SpawnEntity(Rifle, map.GridCoords);
            var optic = entMan.SpawnEntity(Scope, map.GridCoords);
            Assert.That(slots.TryInsert(rifle, "weapon_optic", optic, null));
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(user, rifle));
            Assert.That(entMan.System<SharedWieldableSystem>().TryWield(rifle, user));

            var wielded = entMan.GetComponent<MovementSpeedModifierComponent>(user).CurrentWalkSpeed;
            scopes.SetActive((optic, entMan.GetComponent<WWScopeComponent>(optic)), true, user);
            var scoped = entMan.GetComponent<MovementSpeedModifierComponent>(user).CurrentWalkSpeed;
            Assert.That(scoped, Is.LessThan(wielded), "looking through the scope should slow you");

            Assert.That(slots.TryEject(rifle, "weapon_optic", null, out _));
            Assert.That(entMan.GetComponent<WWScopeComponent>(optic).Active, Is.False);
            Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(user).CurrentWalkSpeed,
                Is.EqualTo(wielded).Within(0.01f), "taking the scope off should end the scoped slowdown");
        });
    }
}

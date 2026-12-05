#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Shared.Interaction.Events;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-12-03: hand grenades are gone once they go off (the defensive grenade's casing used to stay behind); the
/// Misfits offensive grenade is ported and made by the offensive grenade blueprints; belts draw over outerwear.
/// </summary>
public sealed class GrenadesAndBeltsTest : GameTest
{
    [TestCase("F14GrenadeFragDefensive")]
    [TestCase("F14GrenadeFragOffensive")]
    [TestCase("F14GrenadePlasma")]
    [TestCase("F14TinNade")]
    [TestCase("F14PlasmaGrenade")]
    [TestCase("F14KettleBomb")]
    [TestCase("F14NukaNade")]
    [TestCase("F14CryoGrenade")]
    public async Task GrenadeIsGoneAfterItGoesOff(string id)
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();
        var timing = server.ResolveDependency<IGameTiming>();
        EntityUid grenade = default;

        await server.WaitPost(() =>
        {
            var user = entMan.SpawnEntity("MobHuman", map.GridCoords);
            grenade = entMan.SpawnEntity(id, map.GridCoords);
            entMan.EventBus.RaiseLocalEvent(grenade, new UseInHandEvent(user)); // pull the pin
        });

        // The longest fuse among these is 5 seconds.
        await server.WaitRunTicks(7 * timing.TickRate);
        await server.WaitAssertion(() =>
            Assert.That(entMan.Deleted(grenade), $"{id} should be gone after it goes off"));
    }

    [Test]
    public async Task OffensiveBlueprintsMakeTheOffensiveGrenade()
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var protos = Pair.Server.ProtoMan;
            foreach (var recipe in new[] { "F14BPLegionGrenadeFragOffensive", "F14BPBoSGrenadeFragOffensive", "F14BPEnclaveGrenadeFragOffensive" })
            {
                var proto = protos.Index<Content.Shared.Research.Prototypes.LatheRecipePrototype>(recipe);
                Assert.That(proto.Result?.Id, Is.EqualTo("F14GrenadeFragOffensive"), recipe);
            }
        });
    }

    [Test]
    public async Task BeltsDrawOverOuterwear()
    {
        var map = await Pair.CreateTestMap();
        EntityUid human = default;
        await Pair.Server.WaitPost(() => human = Pair.Server.EntMan.SpawnEntity("MobHuman", map.GridCoords));
        await Pair.RunTicksSync(5);

        await Pair.Client.WaitAssertion(() =>
        {
            var entMan = Pair.Client.EntMan;
            var sprites = entMan.System<SpriteSystem>();
            var client = entMan.GetEntity(Pair.Server.EntMan.GetNetEntity(human));
            Assert.That(sprites.LayerMapTryGet(client, "belt", out var belt, false));
            Assert.That(sprites.LayerMapTryGet(client, "outerClothing", out var outer, false));
            Assert.That(sprites.LayerMapTryGet(client, "back", out var back, false));
            Assert.That(belt, Is.GreaterThan(outer), "the belt layer should be drawn over outerwear");
            Assert.That(belt, Is.LessThan(back), "and still under the backpack");
        });
    }
}

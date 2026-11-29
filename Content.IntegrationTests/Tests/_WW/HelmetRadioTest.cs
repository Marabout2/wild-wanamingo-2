#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Inventory;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-11-28 team removal list, batch 5: most roles lost their earpieces. Combat and ranger helmets have a radio built in,
/// leaders carry a walkie-talkie that works in a pocket or on the belt, and a person carrying both keeps talking on
/// whichever is left when one comes off.
/// </summary>
public sealed class HelmetRadioTest : GameTest
{
    [TestCase("F14ClothingHeadHatCombatHelmet", "F14WastelandGlobal")]
    [TestCase("F14ClothingHeadHatCombatHelmetMK2", "F14WastelandGlobal")]
    [TestCase("F14ClothingHeadMS13Combat", "F14WastelandGlobal")]
    [TestCase("F14ClothingHeadHatNCRCombatHelmet", "F14NCR")]
    [TestCase("F14ClothingHeadHatEnclaveCombatHelmet", "F14Enclave")]
    [TestCase("F14ClothingHeadHatRangerHelmetDesert", "F14NCRRangers")]
    [TestCase("F14ClothingHatSaltRunnerHelmet", "F14NCRRangers")]
    [TestCase("F14ClothingHeadMS13EliteriotRanger", "F14NCRRangers")]
    public async Task HelmetRadioWorksOnHead(string helmetId, string channel)
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        EntityUid human = default, helmet = default;
        await server.WaitPost(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            helmet = entMan.SpawnEntity(helmetId, map.GridCoords);
            Assert.That(entMan.System<InventorySystem>().TryEquip(human, helmet, "head", silent: true, force: true));
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<HeadsetComponent>(helmet).IsEquipped, "the helmet radio didn't switch on");
            var keys = entMan.GetComponent<EncryptionKeyHolderComponent>(helmet);
            Assert.That(keys.Channels.Select(c => c.Id), Does.Contain(channel));
            Assert.That(entMan.GetComponent<WearingHeadsetComponent>(human).Headset, Is.EqualTo(helmet));
        });
    }

    /// <summary>Hats that only borrow the combat helmet's stats don't get its radio.</summary>
    [TestCase("F14ClothingHeadHatEdlerSkullhelm")]
    [TestCase("F14ClothingHeadKhanFullHelmet")]
    [TestCase("F14ClothingHeadBikeHelmet")]
    public async Task StatChildrenHaveNoRadio(string id)
    {
        var proto = Pair.Server.ProtoMan.Index<Robust.Shared.Prototypes.EntityPrototype>(id);
        await Pair.Server.WaitAssertion(() =>
        {
            Assert.That(proto.Components.ContainsKey("Headset"), Is.False, $"{id} has a radio");
        });
    }

    [TestCase("pocket1")]
    [TestCase("belt")]
    public async Task WalkieTalkieWorksInPocketOrBelt(string slot)
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        EntityUid human = default, walkie = default;
        await server.WaitPost(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            walkie = entMan.SpawnEntity("F14WalkieTalkieNCR", map.GridCoords);
            Assert.That(entMan.System<InventorySystem>().TryEquip(human, walkie, slot, silent: true, force: true));
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<HeadsetComponent>(walkie).IsEquipped, $"the walkie-talkie didn't switch on in {slot}");
            Assert.That(entMan.HasComponent<ActiveRadioComponent>(walkie));
            Assert.That(entMan.GetComponent<WearingHeadsetComponent>(human).Headset, Is.EqualTo(walkie));
        });
    }

    /// <summary>Taking off one of two radios hands talking over to the other instead of cutting the wearer off.</summary>
    [Test]
    public async Task SecondRadioTakesOver()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();
        var inventory = entMan.System<InventorySystem>();

        EntityUid human = default, helmet = default, walkie = default;
        await server.WaitPost(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            helmet = entMan.SpawnEntity("F14ClothingHeadHatCombatHelmet", map.GridCoords);
            walkie = entMan.SpawnEntity("F14WalkieTalkieNCR", map.GridCoords);
            Assert.That(inventory.TryEquip(human, helmet, "head", silent: true, force: true));
            Assert.That(inventory.TryEquip(human, walkie, "pocket1", silent: true, force: true));
        });
        await Pair.RunTicksSync(5);

        await server.WaitPost(() =>
        {
            Assert.That(entMan.GetComponent<WearingHeadsetComponent>(human).Headset, Is.EqualTo(walkie));
            Assert.That(inventory.TryUnequip(human, "pocket1", silent: true, force: true));
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.TryGetComponent<WearingHeadsetComponent>(human, out var wearing), "taking off the walkie-talkie cut the helmet radio off too");
            Assert.That(wearing!.Headset, Is.EqualTo(helmet));
        });
    }

    /// <summary>WW job gear no longer hands out earpieces.</summary>
    [Test]
    public async Task NoJobEarpieces()
    {
        var gear = Pair.Server.ProtoMan.EnumeratePrototypes<StartingGearPrototype>()
            .Where(g => g.ID.StartsWith("F14")
                        && g.Equipment.TryGetValue("ears", out var ears)
                        && ears.Id.StartsWith("F14ClothingHeadset"))
            .Select(g => g.ID)
            .ToList();

        await Pair.Server.WaitAssertion(() => Assert.That(gear, Is.Empty));
    }
}

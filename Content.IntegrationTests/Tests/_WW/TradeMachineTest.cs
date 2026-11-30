#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Forge.Trade;
using Content.Shared._Forge.Trade;
using Content.Shared.Access.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// The faction trade machines (Corvax Forge's NcStore, as Misfits ran it) load their buy/sell catalogs.
/// </summary>
[TestOf(typeof(StoreSystemStructuredLoader))]
public sealed class TradeMachineTest : GameTest
{
    private static readonly EntProtoId[] Machines =
    [
        "F14TrademachineNCRCity",
        "F14TrademachineLegionCity",
        "F14TrademachineWasterCity",
        "F14TrademachineCity",
    ];

    [Test]
    public async Task CatalogsLoad()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var loader = entMan.System<StoreSystemStructuredLoader>();
            foreach (var proto in Machines)
            {
                var machine = entMan.SpawnEntity(proto, map.GridCoords);
                var store = entMan.GetComponent<NcStoreComponent>(machine);
                loader.EnsureLoaded(machine, store, "test");
                Assert.That(store.Listings, Is.Not.Empty, $"{proto} has nothing to buy or sell");
                entMan.DeleteEntity(machine);
            }
        });
    }

    /// <summary>
    /// The buy count comes from the client. On an unlimited listing only money used to cap it, so one message
    /// could spawn thousands of items. A request now buys at most <see cref="StoreBuyListingBoundUiMessage.MaxCount"/>.
    /// </summary>
    [Test]
    public async Task BuyRequestIsCapped()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var loader = entMan.System<StoreSystemStructuredLoader>();
            foreach (var proto in Machines)
            {
                var machine = entMan.SpawnEntity(proto, map.GridCoords);
                var store = entMan.GetComponent<NcStoreComponent>(machine);
                loader.EnsureLoaded(machine, store, "test");

                // Cheapest unlimited listing paid in caps.
                var listing = store.Listings
                    .Where(l => l.Mode == StoreMode.Buy && l.RemainingCount < 0 && l.Cost.Count == 1 && l.Cost.GetValueOrDefault(Caps) > 0)
                    .MinBy(l => l.Cost[Caps]);
                if (listing == null)
                {
                    entMan.DeleteEntity(machine);
                    continue;
                }

                var price = listing.Cost[Caps];
                var user = entMan.SpawnEntity("MobHuman", map.GridCoords);
                var caps = entMan.SpawnEntity(CapsStack, map.GridCoords);
                var wallet = price * (StoreBuyListingBoundUiMessage.MaxCount * 3);
                entMan.System<SharedStackSystem>().SetCount((caps, null), wallet);
                Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(user, caps));

                // A UI only opens for a player, so the test client's session takes over the buyer.
                server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), user);
                entMan.RemoveComponent<AccessReaderComponent>(machine); // the test buyer carries no faction ID
                entMan.System<SharedInteractionSystem>().InteractionActivate(user, machine); // opens the store and locks it to the buyer
                Assert.That(entMan.System<SharedUserInterfaceSystem>().IsUiOpen(machine, StoreUiKey.Key, user), "the store window didn't open");
                entMan.EventBus.RaiseLocalEvent(machine, new StoreBuyListingBoundUiMessage(listing.Id, 5000));

                var spent = wallet - (entMan.Deleted(caps) ? 0 : entMan.GetComponent<StackComponent>(caps).Count);
                Assert.That(spent, Is.EqualTo(price * StoreBuyListingBoundUiMessage.MaxCount),
                    $"{proto}: a 5000-unit request on {listing.ProductEntity} should buy exactly {StoreBuyListingBoundUiMessage.MaxCount}");
                return;
            }

            Assert.Fail("no trade machine has an unlimited listing paid in caps to test with");
        });
    }

    private const string Caps = "F14Caps";
    private static readonly EntProtoId CapsStack = "F14CurrencyCap";
}

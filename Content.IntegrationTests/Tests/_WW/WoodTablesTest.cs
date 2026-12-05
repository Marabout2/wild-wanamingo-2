#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-12-04: MS13 connecting wooden tables. F14TableWood (Wizden TableWood's MS13 child), the settler table (MS13 crude plank table) and the bar counter
/// (MS13 bar table) use WildWanamingo/Structures/Furniture/table_wood*.rsi and join with their own kind.
/// A table with a neighbour to the east: its SE corner shows state_4 (bit 4 = east), its NE corner state_1 (bit 1 =
/// east), and the far corners stay state_0.
/// </summary>
public sealed class WoodTablesTest : InteractionTest
{
    [TestCase("F14TableWood", "F14TableWood", true)]
    [TestCase("F14TableWoodSettler", "F14TableWoodSettler", true)]
    [TestCase("F14TableCounterBar", "F14TableCounterBar", true)]
    [TestCase("F14TableCounterBar", "F14TableWood", false)]
    [TestCase("F14TableMetal", "F14TableMetal", true)]
    public async Task TablesJoin(string west, string east, bool joins)
    {
        var grid = MapData.Grid.Owner;
        var target = SEntMan.System<SharedTransformSystem>().WithEntityId(ToServer(TargetCoords), grid);
        var westPos = target.Offset(new System.Numerics.Vector2(1, 0));
        var eastPos = target.Offset(new System.Numerics.Vector2(2, 0));
        await SetTile(Plating, FromServer(westPos), MapData.Grid);
        await SetTile(Plating, FromServer(eastPos), MapData.Grid);

        EntityUid sWest = default;
        await Server.WaitPost(() =>
        {
            sWest = SEntMan.SpawnAtPosition(west, westPos);
            SEntMan.SpawnAtPosition(east, eastPos);
        });
        await RunTicks(15);
        await Client.WaitPost(() => CEntMan.System<Content.Client.IconSmoothing.IconSmoothSystem>().FrameUpdate(0f));

        await Client.WaitAssertion(() =>
        {
            var sprites = CEntMan.System<SpriteSystem>();
            var c = CEntMan.GetEntity(SEntMan.GetNetEntity(sWest));
            string Corner(string key)
            {
                Assert.That(sprites.LayerMapTryGet(c, key, out var idx, false), $"no {key} layer");
                return sprites.LayerGetRsiState(c, idx).Name ?? "";
            }

            Assert.That(Corner("cornerSouthEast"), Is.EqualTo(joins ? "state_4" : "state_0"));
            Assert.That(Corner("cornerNorthEast"), Is.EqualTo(joins ? "state_1" : "state_0"));
            Assert.That(Corner("cornerSouthWest"), Is.EqualTo("state_0"));
            Assert.That(Corner("cornerNorthWest"), Is.EqualTo("state_0"));
        });
    }
}

#nullable enable
using Content.IntegrationTests.Fixtures;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-12-04: tall walls draw at the Mobs depth (so people sort in front of them), which put cabinets and showers
/// (Objects depth) underneath the wall above them. They now share the walls' depth and sort by position.
/// </summary>
public sealed class WallDepthTest : GameTest
{
    [TestCase("F14CabinetTurquoise")]
    [TestCase("F14CabinetTallOrange")]
    [TestCase("F14FilingCabinet")]
    [TestCase("F14ClosetCabinetWood")]
    [TestCase("F14ClosetGunCabinet")]
    [TestCase("F14JunkCabinet")]
    [TestCase("F14Shower")]
    public async Task DrawsAtTallWallDepth(string id)
    {
        var map = await Pair.CreateTestMap();
        EntityUid ent = default, wall = default;
        await Pair.Server.WaitPost(() =>
        {
            ent = Pair.Server.EntMan.SpawnEntity(id, map.GridCoords);
            wall = Pair.Server.EntMan.SpawnEntity("F14WallBrickTall", map.GridCoords);
        });
        await Pair.RunTicksSync(5);

        await Pair.Client.WaitAssertion(() =>
        {
            var entMan = Pair.Client.EntMan;
            int Depth(EntityUid uid) => entMan.GetComponent<SpriteComponent>(entMan.GetEntity(Pair.Server.EntMan.GetNetEntity(uid))).DrawDepth;
            Assert.That(Depth(ent), Is.EqualTo(Depth(wall)), $"{id} should draw at the tall walls' depth");
        });
    }
}

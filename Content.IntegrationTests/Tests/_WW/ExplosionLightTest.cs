#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Shared.Explosion.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// The client lights up every explosion with a temporary "ExplosionLight". It has to go away once the explosion is over,
/// or every grenade leaves a glowing spot behind (SpawnAndDeleteEntityCountTest caught this on the 40mm and hand
/// grenade explosions). The light used to leak because the explosion's textures component could be removed before
/// its visuals component, see the WW Change in ExplosionOverlaySystem.
/// </summary>
public sealed class ExplosionLightTest : GameTest
{
    [TestCase("F14GrenadeFragExplosion")]
    [TestCase("F14Ammo40mmHEDPExplosion")]
    public async Task ExplosionLightGoesAway(string explosion)
    {
        var server = Pair.Server;
        var client = Pair.Client;
        var map = await Pair.CreateTestMap();

        await server.WaitPost(() => server.EntMan.SpawnEntity(explosion, map.GridCoords));
        await Pair.RunTicksSync(10);

        int Lights()
        {
            var n = 0;
            var q = client.EntMan.EntityQueryEnumerator<MetaDataComponent>();
            while (q.MoveNext(out var uid, out var meta))
            {
                if (meta.EntityPrototype?.ID == "ExplosionLight" && !client.EntMan.IsQueuedForDeletion(uid))
                    n++;
            }
            return n;
        }

        var early = 0;
        await client.WaitPost(() => early = Lights());

        // Explosions finish well within 10 seconds.
        await Pair.RunTicksSync(600);

        var late = -1;
        var visuals = -1;
        var clientVisuals = -1;
        await client.WaitPost(() =>
        {
            late = Lights();
            clientVisuals = client.EntMan.Count<ExplosionVisualsComponent>();
        });
        await server.WaitPost(() => visuals = server.EntMan.Count<ExplosionVisualsComponent>());

        Assert.That(late, Is.Zero, $"explosion light still there after 10 s (right after: {early}, server visuals left: {visuals}, client visuals left: {clientVisuals})");
    }
}

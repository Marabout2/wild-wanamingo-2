using Content.Shared.Chat;
using Content.Shared.Mobs.Systems;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._WW.Traps;

public sealed partial class F14EmoteOnTriggerSystem : XOnTriggerSystem<F14EmoteOnTriggerComponent>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedChatSystem _chat = default!;

    protected override void OnTrigger(Entity<F14EmoteOnTriggerComponent> ent, EntityUid target, ref TriggerEvent args)
    {
        // Emotes go through the server's chat; the client can't predict them.
        if (_net.IsClient || !_mobState.IsAlive(target))
            return;

        var cooldown = EnsureComp<F14TriggerEmoteCooldownComponent>(target);
        var now = _timing.CurTime;
        if (now < cooldown.NextEmote)
            return;

        cooldown.NextEmote = now + ent.Comp.Cooldown;
        _chat.TryEmoteWithChat(target, ent.Comp.Emote);
        args.Handled = true;
    }
}

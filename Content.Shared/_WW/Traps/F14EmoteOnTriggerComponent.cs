using Content.Shared.Chat.Prototypes;
using Content.Shared.Trigger.Components.Effects;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._WW.Traps;

/// <summary>
/// Makes the target (usually the user, with targetUser) emote when triggered, at most once per
/// <see cref="Cooldown"/> per person. Barbed wire uses it so people scream when it cuts them, without screaming on
/// every tile of a wire field (as Misfits' PlayerPainScreamSystem did with its 5 second cooldown).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class F14EmoteOnTriggerComponent : BaseXOnTriggerComponent
{
    [DataField, AutoNetworkedField]
    public ProtoId<EmotePrototype> Emote = "Scream";

    [DataField, AutoNetworkedField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Server-side note on the person of when they may next emote from a <see cref="F14EmoteOnTriggerComponent"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class F14TriggerEmoteCooldownComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan NextEmote;
}

// Ported from Misfits (https://github.com/Misfit-Sanctuary/nuclear-14): Content.Shared/_Misfits/Weapons/Ranged/ManualActionComponent.cs

using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._Misfits.Weapons.Ranged;

/// <summary>
/// Requires the firearm to be manually cycled between shots (bolt, lever or pump action).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ManualActionComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool NeedsCycle;

    /// <summary>
    /// Hold the cycle key (or use-in-hand) and pull the trigger to fire without cycling between shots.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SlamFire;

    /// <summary>
    /// WW Change - fire rate (shots per second) while slam-firing, if faster than the gun's own.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SlamFireRate = 4f;

    [DataField]
    public SoundSpecifier CycleSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Cock/ltrifle_cock.ogg");
}

/// <summary>
/// WW Change (from Misfits): whether the user is holding the cycle key (or use-in-hand), predicted for slam-fire.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FirearmCycleInputComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Held;
}

using Robust.Shared.GameStates;

namespace Content.Shared._WW.Weapons.Cover;

/// <summary>
/// Cover such as sandbags and metal barricades. It stops bullets and lasers, and takes the damage itself, unless the
/// shooter is within <see cref="PassRange"/> of it: someone crouched behind the sandbags fires out over them. Aiming
/// straight at the cover always hits it. Projectiles also need a fixture on the BulletImpassable layer to reach it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(F14CoverSystem))]
public sealed partial class F14CoverComponent : Component
{
    /// <summary>
    /// Shots fired from within this many tiles of the cover pass through it. 1.5 covers the diagonal neighbours.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float PassRange = 1.5f;
}

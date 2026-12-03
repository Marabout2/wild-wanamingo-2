using Robust.Shared.GameStates;

namespace Content.Shared._WW.Weapons.Ranged;

/// <summary>
/// A tube-fed gun (BallisticAmmoProvider) that fires its rounds in the order they were loaded, instead of Wizden's
/// last-loaded-first. Shotguns use it so the shell you loaded first is the one you fire first.
/// Read in SharedGunSystem.Ballistic (WW Change).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class FirstLoadedFirstFiredComponent : Component;

/// <summary>
/// A ChamberMagazineAmmoProvider gun whose bolt doesn't lock back when the magazine runs dry (machine guns).
/// After a reload, cycle it to chamber a round. Read in SharedGunSystem.ChamberMagazine (WW Change).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NoBoltLockComponent : Component;

/// <summary>
/// A revolver that takes rounds one at a time: a speed loader, ammo box or magazine used on it gives up a single
/// round per use (single-action revolvers have a loading gate, not a swing-out cylinder). See SingleLoadSystem.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SingleLoadComponent : Component;

# Changelog

## 2.0.0

For SPT 5.0. Does not work on SPT 4.1.

- Ported to BepInEx 6, IL2CPP and .NET 10
- F12 menu in six numbered sections, each with its own on/off switch and settings. Settings from 1.x start at their defaults
- Choice of field of view or picture-in-picture wheel zoom
- AGS scope zero correction: the centre of the crosshair is where the grenade will land. It glides between ranges and ignores things briefly crossing the line of fire. It replaces the 1.1.0 aim correction, and grenades fly as the game fires them
- Less work per frame and while firing
- The closer view and zoom ease in and out
- Fixed the turret sometimes snapping to its far left limit

## 1.1.0

- AGS grenades land where the turret is aimed, at any elevation and distance, and where the sight points when you look down it
- Landing arc from the barrel to where a grenade would come down: thin at the muzzle, fading in along its length, with a circle for the blast radius on flat ground (not for the DShK). Colour and opacity are in the menu
- The plugin GUID is now `sirhroflstomp-turrettweaks` to match the Forge listing, so the config file is now `sirhroflstomp-turrettweaks.cfg` and your settings will reset once

## 1.0.0

First release.

- Turrets turn at your normal mouse sensitivity (no more 0.5 degrees per frame cap)
- Wider aim limits, set separately for left/right and up/down
- Slides along an aim limit instead of getting stuck on it
- Narrower field of view and a closer camera while aiming
- Mouse wheel zoom (1x to 4x) on every turret

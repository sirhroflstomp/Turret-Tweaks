# Changelog

## 1.1.1

- Fixed the turret sometimes snapping all the way to one side. With the turn cap gone, a stalled frame turned the turret by everything the mouse did during the stall. Turning is now capped by speed (new `MaxTurnSpeed` slider, 720 degrees per second by default) and a stalled frame barely turns it at all
- Cheaper grenade aim: the pitch search starts at the line to the target instead of 60 degrees below it
- The arc refreshes less often while firing and sets its points in one call
- Anything in the plugin that takes over 3 ms is written to the log as `[Perf]`, so a stutter can be traced to it or ruled out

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

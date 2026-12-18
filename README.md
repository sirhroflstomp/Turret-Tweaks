# TurretTweaks

A client-side BepInEx mod for [SPT](https://www.sp-tarkov.com/) that makes the mounted turrets (the AGS, the DShK and the Utes)
less of a chore to use.

## What it does

- **Normal turning speed.** Vanilla turrets cap every turn at 0.5 degrees per frame and use a much lower sensitivity than
  the rest of the game. With this mod a turret turns at the same mouse sensitivity as anything else.
- **Wider aim limits.** Adds 30 degrees on every side by default. Left/right and up/down are separate sliders.
- **No sticking at the limits.** With the turn-speed cap gone it's easy to slam into an aim limit, so you slide
  along the edge instead of freezing.
- **Closer, tighter view.** A narrower field of view and a camera that sits closer to the sight while you aim.
- **Grenades land where the AGS is aimed.** The aim line is followed to whatever it hits and the grenade is raised
  just enough to come down there, at any elevation and distance inside the aim limits. Looking down the sight, it
  lands where the sight points.
- **Landing arc.** A faint red line shows where a grenade fired right now would fly and land, starting thin at the
  barrel and fading in along its length, with a circle for the blast radius where it comes down on flat ground. It
  follows the barrel as you turn and elevate, fades in a second after you get on the turret, fades out when you
  leave, and hides while you look down the sight. The DShK gets the line without the circle.
- **Mouse wheel zoom.** Scroll while aiming a turret to change the magnification between 1x and 4x. Turning slows down as
  you zoom so it stays controllable.

Everything is adjustable with sliders in the BepInEx configuration manager (F12 by default).

## Install

1. Download the latest release.
2. Extract it into your SPT folder so that `TurretTweaks.dll` ends up in `BepInEx/plugins`.
3. Start the game.

There is no server component.

If you used a development build of this mod earlier, delete `BepInEx/config/sirhroflstomp-turrettweaks.cfg` once so the
new settings are created.

## Configuration

| Section | Setting | Default | Range | |
| --- | --- | --- | --- | --- |
| Turning | SensitivityMultiplier | 1 | 0.1 - 3 | Turret sensitivity compared to normal. 1 is identical. |
| Turning | MaxTurnSpeed | 720 | 90 - 3600 | Fastest the turret can turn, in degrees per second. Stops a lag spike from whipping the turret into an aim limit. |
| Arc | ShowArc | on | | Draw the landing arc from the barrel. Hidden while aiming down the sight. |
| Arc | ArcColor | red | | Colour of the arc and the blast circle. |
| Arc | ArcOpacity | 0.2 | 0.02 - 1 | How solid the arc is once it has faded in from the barrel. 0.2 is 20% visible. |
| Arc | SplashOpacity | 0.4 | 0.02 - 1 | How solid the blast circle at the end of the arc is. 0.4 is 40% visible. |
| Arc | SplashRadius | 0 | 0 - 30 | Radius of the blast circle in meters. 0 uses the grenade's own value when the game gives one, otherwise 7. |
| Arc | ArcExaggeration | 1 | 1 - 10 | Stretches the arc's height so a flat flight shows as a visible curve; the start and landing stay exact. 1 is the true shape. |
| Arc | GrenadeSpeed | 185 | 50 - 300 | Muzzle speed the arc assumes until the first shot has been fired. |
| Aim limits | ExtraLeftRightAngle | 30 | 0 - 90 | Degrees added to the left and right limits. |
| Aim limits | ExtraUpDownAngle | 30 | 0 - 90 | Degrees added above and below. |
| View | AimFovReduction | 25 | 0 - 60 | Degrees taken off the field of view while aiming. |
| View | SightForwardOffset | 0.05 | -0.5 - 0.5 | Meters the camera moves toward the sight. |
| Zoom | Enabled | on | | Mouse wheel zoom while aiming. |
| Zoom | MinZoom / MaxZoom | 1 / 4 | 1 - 8 | Zoom range. |
| Zoom | ZoomStep | 0.5 | 0.25 - 1 | Zoom change per wheel notch. |
| Zoom | ScaleSensitivityWithZoom | on | | Slow turning down when zoomed in. |

The aim limit changes apply when you mount a turret, so get off and back on after changing them.

## Notes

- Tested on SPT 4.1.6. The mod finds the game's classes by name, so a game update that renames them will turn the
  affected feature off and log a warning instead of crashing.
- The zoom works by narrowing the camera's field of view. It isn't a real scope picture.
- Bots that use turrets get the wider limits too.
- The arc and the shot follow the barrel, not the camera. The camera follows the turret's turning but not its
  elevation, so it can't say where the barrel points up and down. Looking down the sight, the shot uses the camera
  that turns with the barrel instead, which is what puts the grenade where the sight points.
- If the aim line hits nothing (aiming at the sky), the grenade leaves along the barrel and the arc shows where
  gravity brings it down.

## Building

You need the .NET SDK and an SPT install to build against.

1. Copy `GameDir.props.example` to `GameDir.props` and set `GameDir` to your SPT folder.
2. Run `dotnet build -c Release`. The DLL is copied into `BepInEx/plugins` of that install.
3. `./package.ps1` builds and makes a release zip in `dist/`.

## License

[MIT](LICENSE)

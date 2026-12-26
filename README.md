# TurretTweaks

A client-side BepInEx mod for [SPT](https://www.sp-tarkov.com/) that makes the mounted turrets (the AGS, the DShK and the Utes)
less of a chore to use.

## What it does

- **Normal turning speed.** Vanilla turrets cap every turn at 0.5 degrees per frame and use a much lower sensitivity than
  the rest of the game. With this mod a turret turns at the same mouse sensitivity as anything else.
- **Wider aim limits.** Adds 30 degrees on every side by default.
- **No sticking at the limits.** With the turn-speed cap gone it's easy to slam into an aim limit, so you slide
  along the edge instead of freezing.
- **Closer, tighter view.** A narrower field of view and a camera that sits closer to the sight while you aim.
- **AGS scope zero correction.** The centre of the AGS scope's crosshair is where a grenade fired now would land, so
  there's no need to use the rangefinder.
- **Landing arc.** A faint red line shows where a grenade fired right now would fly and land, starting thin at the
  barrel and fading in along its length, with a circle for the blast radius where it comes down on flat ground. It
  follows the barrel as you turn and elevate, fades in a second after you get on the turret, fades out when you
  leave, and hides while you look down the sight. The DShK gets the line without the circle.
- **Mouse wheel zoom.** Scroll while aiming a turret to change the magnification up to 4x (adjustable). Turning slows down as
  you zoom so it stays controllable.

Each feature can be switched on or off in the BepInEx configuration manager (F12 by default).

## Install

1. Download the latest release.
2. Extract it into your SPT folder so that `TurretTweaks.dll` ends up in `BepInEx/plugins`.
3. Start the game.

There is no server component.

If you are updating from an earlier version, delete `BepInEx/config/sirhroflstomp-turrettweaks.cfg` to clear out old
settings.

## Configuration

Press F12. There are six numbered sections, each with an **Enabled** checkbox and its settings below:

1. Faster turning: turn sensitivity.
2. Wider aim limits: extra left and right angle, extra up and down angle.
3. Landing arc: blast circle checkbox, arc colour and opacity.
4. AGS scope zero correction.
5. Closer aim view: aim view zoom.
6. Mouse wheel zoom: zoom style (field of view or picture-in-picture) and max zoom.

## Notes

- Version 2.x is for SPT 5.0. For SPT 4.1 use 1.1.0. The mod finds the game's classes by name, so a game update that
  renames them will turn the affected feature off and log a warning instead of crashing.
- The mouse wheel zoom works by narrowing your field of view. Picture-in-picture mode narrows the AGS scope's picture instead.
- Bots that use turrets get the wider limits too.
- The arc follows the barrel, and grenades fly as the game fires them.

## Building

You need the .NET 10 SDK and an SPT 5.0 install that has been launched once, so that `BepInEx/interop` exists.

1. Copy `GameDir.props.example` to `GameDir.props` and set `GameDir` to your SPT folder.
2. Run `dotnet build -c Release`. The DLL is copied into `BepInEx/plugins` of that install.
3. `./package.ps1` builds and makes a release zip in `dist/`.

## AI disclosure

Most of this mod's code was written with an AI assistant (Anthropic's Claude), directed and tested in game by the
author.

## License

[MIT](LICENSE)

# Night Runners — Daytime Mode

A runtime BepInEx plugin that turns **NIGHT-RUNNERS PRIVATE ALPHA** into a daytime drive.
No game files are modified: everything is created at runtime and can be switched off instantly.

> Status: playable prototype. Lighting / sky / reflection are tunable in game; the baked
> night lightmaps of the map remain night-coloured, see [Known limitations](#known-limitations).

## Why it is built this way

The game uses **AzureSky** for the sky, but its clock and profile are pinned to night art
direction: forcing `timeController.timeline` or the in-game clock to noon changes nothing on
screen (verified — the game rewrites the sky every frame). Unity's built-in skybox shaders
are also stripped from the build, so `Skybox/Procedural` returns `null`.

So the mod does what the rain mod's lightning does — create a **real `Light` at runtime** —
but keeps it on as a sun, and replaces the sky with a camera-following dome drawn from a
runtime-generated gradient plus a procedural cloud layer.

## Features

| Layer | What it does |
|---|---|
| Sun | A realtime directional light, elevation 38/48/58/70°, warm white, soft shadows |
| Sky | Inverted dome (r = 2500 m) with a runtime gradient: deep blue zenith → pale horizon |
| Clouds | Second dome (r = 2400 m) with 4-octave value-noise alpha, slow UV drift |
| Ambient | Trilight ambient (blue sky / grey equator / warm ground), intensity tunable |
| Fog | Exponential-squared, light blue haze |
| Reflections | `RenderSettings.reflectionIntensity` fixed 0.50 + the car probe's own `intensity` |
| Night lights | Every non-directional light is dimmed to 12 % while day mode is on |
| Restore | Skybox, ambient, fog, reflection, sun and light intensities are snapshotted and restored |

## Install

1. Install **BepInEx 6 (IL2CPP, x64)** for this game (the multiplayer mod already ships one).
2. Copy `ChenQianyu.NRDay.dll` into `BepInEx\plugins\`.
3. Start the game, load a driving scene, press **F3**.

Uninstall: delete the DLL (and `BepInEx\config\chenqianyu.nrday.cfg`).

## Keys

| Key | Action |
|---|---|
| `F3` | Daytime mode on / off |
| `F4` | Sun elevation: 38 → 48 → 58 → 70 |
| `O` | Show / hide the tuning panel |
| `PageUp` / `PageDown` | Select a row |
| `Delete` / `End` | Decrease / increase the selected value |
| `Insert` | Write the current values to the log |

Rows (first row is the **preset**): **preset** (Clear / Cloudy / Overcast) · sky brightness · cloud density · fog density · sun intensity · ambient intensity · car reflection probe.

## Config

`BepInEx\config\chenqianyu.nrday.cfg`

| Key | Default | Range |
|---|---|---|
| `FogDensity` | 0.00200 | 0–0.004 |
| `AmbientIntensity` | 2.50 | 0–3 |
| `CarReflection` | 0.45 | 0–1.5 |
| `Preset` | Cloudy | `Overcast` / `Clear` / `Cloudy` |

Values are read once at startup; the in-game panel is what you are meant to use afterwards.

Three presets (first panel row, `Delete`/`End` cycles Clear → Cloudy → Overcast):

| Preset | Sky | Clouds | Sun |
|---|---|---|---|
| Overcast | 0.25 | 0.10 | 0.10 |
| Clear | 0.50 | 0.00 | 0.45 |
| Cloudy | 0.45 | 0.10 | 0.40 |

A preset only sets those three values; sky brightness stays editable as a number afterwards. Fog density / ambient / car reflection come from the config file.

## Known limitations

- **Baked lighting stays night-coloured.** The map is baked with Bakery for night, so static
  geometry in shadow is lifted only by ambient intensity. Re-baking would need the Unity
  project, which is not available.
- **The sky is a fake dome.** It has no sun disk, no atmospheric scattering and no time of day.
- **Shadows use the game's own settings** (100 m / 4 cascades / VeryHigh) — untouched. Thin
  billboard foliage can still shimmer in strong daylight; lower `SunIntensity` or raise
  `AmbientIntensity` to soften it.
- **Interior scenes are lit too.** The dome is not occluded, so garages look over-lit.
- No livery / car paint material is touched. An earlier build did that and broke liveries, so
  it was removed on purpose.

## Build from source

`src/` needs the game's BepInEx interop assemblies and a Roslyn `csc.dll`; no Visual Studio
required.

```powershell
.\build.ps1 -GameDir 'D:\path\to\night-runners-private-alpha' -ToolsDir 'D:\path\to\tools'
```

`ToolsDir` must contain `roslyn\csc.dll` and `netref\` (.NET 6 reference assemblies).
Compiled output: `build\ChenQianyu.NRDay.dll`.

## Compatibility

Tested on **NIGHT-RUNNERS PRIVATE ALPHA 3.2.8** (Unity 6000.6.6f1, IL2CPP, BepInEx 6.0.0-be.791).
Other builds may work but the interop must be regenerated, which usually requires a rebuild.

## License

MIT — see [LICENSE](LICENSE).

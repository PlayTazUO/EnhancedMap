# EnhancedMap Desktop — Blood rewrite

A rewrite of the EnhancedMap desktop client (`src/EnhancedMap.Desktop`, C#/Avalonia/SkiaSharp) in
the [Blood](https://github.com/anomalyco/blood) programming language, kept in this separate folder
so the existing .NET client remains untouched and usable as a fallback.

Built and verified against Blood **v0.0.25** (`blood check`, `blood test`, `blood build`, `blood run`).

## Layout

| File | Purpose |
| --- | --- |
| `package.blood` / `package.lock` | Blood package manifest (`entry: "em.main"`) and locked `ui`, `image`, `ui.app` deps |
| `src/main.blood` | Main window UI, panels, input handling, network/file outer loop, startup |
| `src/model.blood` | Owned application state (`App`, users/maps/markers/chat/view/network state) and shared helpers |
| `src/settings.blood` | `config.xml` load/save compatible with the .NET client (sections, attributes, `True`/`False`, UTF-8 BOM) |
| `src/xml.blood` | Small XML attribute/tag scanner and escaper used for `config.xml` and `maps.xml` |
| `src/protocol.blood` | Wire protocol packet builders, incremental frame parser and server packet handlers |
| `src/definitions.blood` | `Definitions/*.txt`, `HOUSES.txt`, `GUARDLINES.txt`, UOAM `.map` and `Icon/*.png` loading/saving |
| `src/maps.blood` | `maps.xml` manifest, map PNG loading, legacy map deobfuscation, MUL / LegacyMUL.uop map generation |
| `src/image_util.blood` | Thin wrappers over the Blood `image` package for PNG decode/encode |
| `src/render.blood` | CPU viewport renderer (rotation/zoom map sampling + marker/house/guardline/pin/signal/user overlays) |

## Build

Requires the Blood compiler on `PATH` (or use its full path):

```sh
cd blood-desktop
blood check
blood test
blood build em.main -o em-desktop
```

The first dependency sync reads `package.lock` (the `ui`, `image` and `ui.app` packages come from the
Blood standard package collection).

## Runtime assets and configuration

Like the .NET client, runtime data is looked up next to the executable (`Definitions/`, `Icon/`,
`maps.xml`, `Maps/`), with fallbacks to the current directory and this repo's `libs/Files` folder
(useful when running from a checkout). For a standalone distribution, copy:

- `libs/Files/Definitions` and `libs/Files/Icon` (definition text files and marker icon PNGs)
- `maps.xml` and `Maps/2DmapN.png` / `Maps/mapN.png` (from the .NET client's build output, or
  generated with the **Map Maker** panel from a Ultima Online installation folder containing
  `radarcol.mul`, `mapN.mul`/`mapNLegacyMUL.uop`, `staidxN.mul` and `staticsN.mul`)

`config.xml` is read from and written to the current working directory (matching the .NET client's
working-directory setting behavior). Command-line options:

```sh
./em-desktop --assets /path/to/assets --config /path/to/config.xml
```

Optional diagnostic flags: `--screenshot out.png --quit-after 2000` capture the presented window
after N milliseconds and exit cleanly (saving config/markers); `--panel settings` opens a side panel
at startup (`chat`, `players`, `settings`, `markers`, `search`, `coords`, `labels`, `admin`,
`password`, `mapmaker`, `users`, `rooms`).

## Feature coverage

- Main single-window map view with pan (left/middle drag and arrow keys), wheel zoom, 45°/0°
  rotation flip, free-view crosshair, map cycling, coordinates display, FPS and connection status.
- Active map PNG decode (detailed `2DmapN.png` and flat `mapN.png`) with legacy map byte
  deobfuscation, plus map generation from `.mul`/`LegacyMUL.uop` + `staidx`/`statics` + `radarcol`.
- Marker definitions (`BuildSet`/`BuildingEntry`, icons composited at map positions, smart-place
  hiding below zoom 1), houses, guardlines, UOAM `.map` parsing with aliases and duplicate filtering.
- Wire protocol parity: framing, protocol negotiation (`0x2B`), login (`0x1F`), remote commands
  (`0x21`), chat (`0x23`, `0x2D`), player data (`0x25`), alerts/signals (`0x27`), connection/roster
  (`0x29`/`0x33`), server messages (`0x2F`), shared labels (`0x31`), keepalive (`0x2A`), plus
  unexpected-disconnect auto-reconnect (1s × retry, reset on successful login/manual connect).
- Chat panel with scrollback and Enter-to-send, players panel (follow/center/highlight), settings
  panel for all persisted options and map selection, markers editor/manager, marker search,
  coordinate converter (X/Y and latitude/longitude), shared labels/pins, admin remote commands,
  change-password panel, and Map Maker panel with progress log.
- Persistence on exit: `config.xml` (compatible with the .NET client), definitions and `HOUSES.txt`,
  plus `maps.xml` after map generation.
- Renderer overlays: users (status colours, HP/stamina/mana bars, highlight/panic states, death and
  hidden indicators), pins and shared labels, expanding cyan signals, tombstones, houses and
  guardlines, building icons, map transform and compass rose.

### Differences / notes

- Multiple native dialogs from the Avalonia client are unified into one main window with side
  panels/tabs; map labels/tooltips are shown in the status bar and panels rather than rasterizing
  text into the Skia surface.
- UO map generation supports `.mul` and `LegacyMUL.uop` terrain with `staidx`/`statics`; DDS-only
  maps are not supported (same as the .NET client).
- Sound playback settings are preserved in `config.xml`, but the Blood client has no audio backend
  wired yet.
- House XML (`HouseReader`) import/export is not implemented; `Definitions/HOUSES.txt` is loaded and
  saved compatibly.

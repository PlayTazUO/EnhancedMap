# EnhancedMap Desktop — Blood rewrite

A rewrite of the EnhancedMap desktop client (`src/EnhancedMap.Desktop`, C#/Avalonia/SkiaSharp) in
the [Blood](https://github.com/anomalyco/blood) programming language, kept in this separate folder
so the existing .NET client remains untouched and usable as a fallback.

Built and verified against Blood **v0.0.25** (`blood check`, `blood test`, `blood build`, `blood run`).

## Layout

| File | Purpose |
| --- | --- |
| `package.blood` / `package.lock` | Blood package manifest (`entry: "em.main"`) and locked `ui`, `image`, `ui.app` and `ui.desktop` deps |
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
(useful when running from a checkout). Writable output (`maps.xml`, generated `Maps/`, and saved
definitions) always goes next to the executable, never into the source `libs/Files` asset folder.
For a standalone distribution, copy:

- `libs/Files/Definitions` and `libs/Files/Icon` (definition text files and marker icon PNGs)
- `Resources/*.wav` in a `Sounds/` folder next to the executable (panic/alert notification sounds)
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
`password`, `mapmaker`, `users`, `rooms`, `log`).

## Feature coverage

- Main single-window map view with pan (left/middle drag and arrow keys), wheel zoom, 45°/0°
  rotation flip, free-view crosshair, map cycling, coordinates/mouse display, FPS and connection
  status, user/marker/town name labels, and a full right-click map context menu (users, pins,
  signals, free view, zoom presets, maps, marker/search/coords tools).
- Active map PNG decode (detailed `2DmapN.png` and flat `mapN.png`) with legacy map byte
  deobfuscation, plus map generation from `.mul`/`LegacyMUL.uop` + `staidx`/`statics` + `radarcol`.
  Map files are memory-mapped and generated one map per UI pass so progress/log updates stay live.
- Marker definitions (`BuildSet`/`BuildingEntry`, icons composited at map positions, smart-place
  hiding below zoom 1), houses, guardlines, UOAM `.map` parsing with aliases and duplicate filtering.
- Wire protocol parity: framing, protocol negotiation (`0x2B`), login (`0x1F`), remote commands
  (`0x21`), chat (`0x23`, `0x2D`), player data (`0x25`), alerts/signals (`0x27`), connection/roster
  (`0x29`/`0x33`), server messages (`0x2F`), shared labels (`0x31`), keepalive (`0x2A`), plus
  unexpected-disconnect auto-reconnect (1s × retry, reset on successful login/manual connect).
- Chat panel with timestamps/scrollback and Enter-to-send, players panel (follow/center/highlight),
  settings panel for all persisted options, map selection, connection-setting clipboard
  export/import, center-user picker, zoom presets and About/Discord info, markers
  editor/manager (all-category list, filter, category reassignment, bulk toggles, map dropdowns),
  marker search, coordinate converter (X/Y and latitude/longitude), shared labels/pins,
  access-filtered server command catalog with per-command typed argument fields/combos,
  change-password panel with pending/timeout status, diagnostic log panel
  (save/clear/auto-scroll), shared-label/marker coordinate prefill and Map Maker panel with browse
  folder picker, editable detected-map rows, old-map cleanup on open, and incremental progress log.
  Chat supports Shift+Enter newlines in outgoing messages.
- Persistence on exit: `config.xml` (compatible with the .NET client), definitions and `HOUSES.txt`,
  plus `maps.xml` after map generation.
- Renderer overlays: users (packet colour, HP/stamina/mana bars, highlight/panic states, death and
  hidden indicators), pins and shared labels, expanding cyan signals, tombstones, houses and
  guardlines, building icons, map transform and compass rose.

### Differences / notes

- The Avalonia client's separate native dialog windows are unified into one main window with side
  panels/tabs (the layout is the intentional structural difference; all actions remain available).
- UO map generation supports `.mul` and `LegacyMUL.uop` terrain with `staidx`/`statics`; DDS-only
  maps are not supported (same as the .NET client). Generation runs in the outer loop per map, and
  while one map is being rasterized that single map pass still blocks the UI.
- Panic/alert sounds play through the platform's native audio player (`afplay` on macOS,
  `paplay`/`pw-play`/`aplay`/`ffplay` on Linux, PowerShell SoundPlayer on Windows) using the same
  WAV files as the .NET client, controlled by the Panic sounds / Alert sounds settings.
- The chat input is a single-line field; Shift+Enter adds a newline to the outgoing message text
  but the edit field itself does not render multi-line wrapping.

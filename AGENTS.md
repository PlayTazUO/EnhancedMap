# AGENTS.md

## Build and run

Requires the **.NET 10 SDK**. Build the whole repo from the root:

```sh
dotnet build EnhancedMap.slnx
dotnet run --project src/EnhancedMap.Desktop
dotnet run --project EnhancedMapServerNetCore/EnhancedMapServerNetCore
```

- `EnhancedMap.slnx` is the root solution (all three projects). The server also has its own
  `EnhancedMapServerNetCore/EnhancedMapServerNetCore.sln`.
- There are **no tests, lint, formatter, or typecheck steps** configured. `dotnet build` is the
  verification gate. The build emits pre-existing SkiaSharp-obsolete and nullable warnings;
  do not treat them as new regressions.
- Shared version lives in `Directory.Build.props`. CI overrides it with
  `-p:Version=...`; don't bump it for normal code changes.
- All projects target `net10.0` with `Nullable` and `ImplicitUsings` disabled. Use explicit
  `using` directives; nullable-reference annotations are not enabled.

## Project boundaries

- `src/EnhancedMap.Core` (assembly `EnhancedMap`): client-side network protocol, settings
  collection, map/render object model, SkiaSharp map generation and renderer.
- `src/EnhancedMap.Desktop` (assembly `EnhancedMap.Desktop`): Avalonia UI only. Entry flow is
  `Program.cs` -> `App.axaml.cs` -> `MainWindow.axaml.cs`; `Controls/MapView.cs` owns the
  SkiaSharp surface and blits it into an Avalonia `WriteableBitmap`.
- `EnhancedMapServerNetCore` (assembly `EnhancedMapServer`): standalone server. It has **no
  project reference to Core** and duplicates the packet/network layer.
- The `EnhancedMap.Drawing` namespace is the SkiaSharp wrapper in
  `src/EnhancedMap.Core/Rendering/` (it mimics GDI+ APIs). It is not `System.Drawing`; edit the
  files under `Rendering/`, not a non-existent `Drawing/` folder.

### Protocol changes

Wire format is implemented twice: `src/EnhancedMap.Core/Core/Network/` and the server's
`EnhancedMapServerNetCore/EnhancedMapServerNetCore/Network/`. When adding or changing a packet,
update both `Packets.cs` + `PacketHandlers.cs` sides. Negotiation is packet `0x2B`; the server
advertises protocol `0x02` (`Core.Protocol` in the server's `Main.cs`).

## Runtime files and asset locations

- Desktop settings are **`config.xml` in the process working directory**, not next to the
  executable. Running from the repo root creates `config.xml` there (it is not gitignored), so
  avoid committing it. The README's `Settings.xml` claim is stale.
- `config.xml` is read/written by `Desktop/Windows/SettingsWindow.axaml.cs`; runtime values live
  in `Global.SettingsCollection`. `Core/Core/Configuration.cs` is legacy dead code left from the
  WinForms port — editing it has no effect.
- Generated maps are `maps.xml` + `Maps/*.png` under `AppContext.BaseDirectory` (the build/publish
  output directory), not the CWD. Detailed maps are `2DmapN.png`, flat maps `mapN.png`; the map
  model supports at most 6 facets (`Global.Maps`).
- `Definitions/` and `Icon/` are loaded from `AppContext.BaseDirectory` and copied at build time
  from `libs/Files/` (see the desktop `.csproj`). Edit the sources in `libs/Files/`, never the
  copies under `bin/`.
- `Resources/**/*.{png,gif,wav}` are embedded into Core as resources.
- Server state is `Data/{Server,Rooms,Accounts}.xml` plus `Backup/`, all relative to the server
  executable (`Core.RootPath`), not the CWD. First run prompts for setup unless `-headless` is
  passed or stdin is redirected; supported flags are `-headless`, `-external`, `-log`.

## Release gotchas

- Pushing/merging to `master` triggers `.github/workflows/release.yml`, which publishes
  win-x64, linux-x64, and osx-arm64 builds, deletes the existing `latest` GitHub release, and
  recreates it. There is no PR validation workflow. Do not push to `master` unless a release is
  intended.
- Published assets are self-contained zips for Windows x64, Linux x64, and macOS arm64 only.
- The desktop and server are released as a matched pair; protocol changes can break
  cross-version compatibility, so keep both in sync.

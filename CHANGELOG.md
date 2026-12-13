# Changelog

All notable changes to EnhancedMap are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.4.0] - 2026-12-13

### Added

- Desktop: new **Connection** top-menu entry with:
  - **Connect / Disconnect** (the label follows the current connection state:
    Connect, Cancel while waiting, Disconnect when online).
  - **Account info...**, which opens Settings on the Network page.
  - **Change password...**, a new dialog that verifies the current password and
    sets a new one for the logged-in account.
- Server: new `changepassword` command (normal access) so users can change their
  own password without administrator help. The current password must match and
  the new one is written to `Data/Accounts.xml` immediately.
- Settings: Discord invite link on the About tab
  (https://discord.gg/QvqzkB95G4).

### Changed

- Desktop: the Connect entry moved from the Map menu into the new Connection
  menu; the Map menu now only contains map-related actions and Exit.
- Desktop: after a successful password change the saved connection password is
  updated so auto-reconnect keeps working.

## [1.3.0] - 2026-12-12

### Added

- User Manager and Marker Manager windows.
- Room Manager window.
- Server Commands tab that only lists commands available for the current
  access level.
- Default room option plus "Export to clipboard" / "Import from clipboard"
  buttons for connection settings.
- Auto-reconnect option for dropped connections.

### Fixed

- Server crash when handling an unexpected session state.

## [1.0.0] - 2026-10-12

### Added

- First public .NET 10 + Avalonia + SkiaSharp release of the desktop client and
  the self-hosted server.

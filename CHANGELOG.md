# Changelog

All notable changes to EnhancedMap are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.5.0] - 2026-12-13

### Added

- Server/Desktop: the server now sends the roster of users already in the room
  right after a successful login (new `0x33` packet) and replays their last
  known position/status, so the map shows everyone immediately instead of
  waiting for their next update. Older clients ignore the new packet, and a
  client talking to an older server just keeps the previous join/leave
  behaviour.
- Desktop: new **Players** menu with a live list of the users connected to the
  current room. The list is updated by connect/disconnect events and shows each
  user's position/map when known. A user can be followed (the map keeps
  centering on them) or centered on once.
- Desktop: the map context menu's **Users** submenu now offers **Follow** and
  **Center** instead of **Track**, and the Settings "Center on user" list
  updates live as users connect and disconnect.
- Core: new `RoomUsers` list tracks the room roster independently from the
  renderer (which drops idle users after their life time) and exposes user
  connected/disconnected/cleared events.

### Fixed

- Server: a user joining a room is announced exactly once now; `AccountManager`
  sent a second `PUserConnection` even though `InsertIntoRoom` had already
  broadcast the join.
- Desktop: following a user no longer recenters the view on `(0, 0)` before
  that user's first position update; the view only moves once a position is
  known.
- Desktop: dragging the map no longer makes the view jump. Panning is now driven
  by the drag the map actually started (the pointer is captured until the button
  is released or the capture is lost) instead of the raw button state, so a
  missed mouse-up, a drag that started outside the map or a pointer captured by
  another window can no longer be applied as one large delta.
- Desktop: pan deltas use the exact pointer position instead of an
  integer-truncated one, so the map no longer drifts away from the cursor during
  slow drags.
- Desktop: the wheel no longer zooms while a pan is in progress.
- Desktop: the follow timer no longer recenters the view on the tracked user
  while the map is being dragged.
- Settings: the Labels tab is rebuilt after the definition files are loaded
  instead of showing an empty set list when the window is first created.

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

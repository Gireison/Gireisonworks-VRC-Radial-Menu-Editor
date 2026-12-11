# Changelog

All notable changes to **Gireisonworks – Menu Editor** are documented in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [1.0] – unreleased

Initial version.

### Included

- **Editor window** `Tools → Gireisonworks → Menu Editor`, with the avatar, menu and parameters picked up automatically from the VRC Avatar Descriptor.
- **Radial menu view** in VRChat style:
  - Icons, names and types for each entry; double-click opens a sub-menu, the centre goes back.
  - Placeholder icons per entry type for entries without an icon (shown in the editor only, never saved to the menu).
  - Breadcrumb navigation.
- **Structure tree** with entry counts, problem markers and an *Only show problems* filter.
- **Editing:**
  - Name, icon, type, parameter (with picker), value, sub-menu, puppet axes and labels.
  - The selected entry shows its parameters' default value, synced and saved flags from the parameter file, editable in place.
  - Drag & drop sorting; drop on the centre to move an entry up one level.
  - **New entry** form (button below the radial view, in the right panel, or right-click): name, icon and type, plus a new or existing parameter with its type, default value, synced and saved flags, all created in one undo step. Shows the sync bits it will use and blocks names that already exist or are reserved by VRChat. Sub-menu entries can get a new sub-menu file right away.
  - Duplicate, copy, cut, paste, move to another menu, remove, and create a new sub-menu.
  - Keyboard shortcuts (Delete, Ctrl+D, Ctrl+C/X/V) and full Unity undo.
- **Build preview:**
  - Shows the menu entries VRCFury and Modular Avatar add during the build (e.g. GoGoLoco), in purple and read-only.
  - Applies VRCFury's Move or Rename Menu Item, Reorder Menu Item and Override Menu Icon, and marks your own entries that get moved, renamed or removed.
  - Splits menus with more than 8 entries into pages with *Next*, as the build does.
  - Estimates the additional sync bits. Can be switched off.
- **Diagnostics:**
  - Missing parameters, parameters not in the list, missing or empty sub-menus, more than 8 entries, puppets without Float parameters.
  - Parameters not used by any animator or component.
  - Animations that only point to objects removed from the avatar.
- **Avatar scan:**
  - Animators from the playable layers and from components (VRCFury, Modular Avatar, …).
  - Parameter drivers, contacts, PhysBones (with suffixes) and generic component references.
- **Sync cleanup:**
  - After removing an entry, offers `synced = false` for parameters that no menu entry uses any more.
  - The same banner sets their default value and saved flag, with a button that takes over the value of the removed toggle. All changes are applied as one undo step.
  - Risky cases are flagged and not pre-selected (local-only drivers, component references, OSC / face tracking names).
- **Parameters & sync tab:**
  - Bit budget bar and a full parameter table with menu and animator usage.
  - Bulk unsync, bulk delete, and quick toggles for synced / saved.
- **Automatic backups** before the first change per editor session, stored outside `Assets`, with GUID-preserving restore.
- **Editor languages:** English, Deutsch, Français, Español, Italiano.
- **Compatibility:** Unity 2022.3 with VRChat SDK 3.10, and Unity 6 (6000.0) with VRChat SDK 3.11 beta, both checked with an automated batchmode test.

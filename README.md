<p align="center">
<img src="gireisonworks-logo-3-wordmark.svg" width="480" alt="Gireisonworks">
</p>

<h1 align="center">Menu Editor</h1>

<p align="center"><b>Version 1.0</b> · <a href="CHANGELOG.md">Changelog</a></p>

<p align="center">
View and edit your avatar's VRChat expression menu as a radial menu, right inside Unity.<br />
Find entries that no longer do anything, clean them up, and free sync bits with one click.
</p>

<p align="center">
<img src="images/radial-menu.png" width="900" alt="The Menu Editor window: structure tree on the left, radial menu in the middle, settings of the selected entry on the right" />
</p>

---

## Why

Bought avatars often come with lots of options. Once you remove the clothes or props you don't need, their menu entries stay behind and simply do nothing. Their parameters also keep occupying synced bits.

Menu Editor shows the whole menu the way you know it from VRChat. It marks dead entries and lets you remove or rearrange them. When a parameter is no longer used by any menu entry, it offers to set it to `synced = false`.

## Screenshots

**Free sync bits:** after removing an entry, choose what happens to the parameters no menu uses any more.

<p align="center">
<img src="images/free-sync-bits.png" width="820" alt="Banner offering to stop syncing the parameter of a removed menu entry" />
</p>

**Build preview:** entries that VRCFury or Modular Avatar only add during the build, here GoGo Loco and face tracking, are shown in purple. VRCFury's SPS menu is not shown in the preview.

<p align="center">
<img src="images/build-preview.png" width="820" alt="Second page of the radial menu with the purple preview entries GoGo Loco and Face Tracking, marked as added by VRCFury during the build" />
</p>

**Parameters & sync:** all parameters, their bit cost and whether anything still uses them.

<p align="center">
<img src="images/parameters-sync.png" width="820" alt="Parameter table with sync bit budget, usage counts and status" />
</p>

## Features

- **Radial menu view:**
  - Every menu page is drawn like VRChat's radial menu, with icons, names and types.
  - Entries without an icon show a placeholder for their type. It only appears in this editor and is never saved to the menu.
  - Double-click a sub-menu to open it; the centre takes you back.
  - A breadcrumb bar shows where you are.
- **Structure tree:**
  - The whole menu hierarchy, with entry counts (`3/8`) and problem markers.
  - The *Only show problems* filter hides everything that is fine.
- **Editing:**
  - **Edit:** name, icon, type, parameter (with a picker from the parameter list), value, sub-menu, puppet axes and labels.
  - **Parameter file settings:** the selected entry also shows its parameters' default value, synced and saved flags, editable in place (e.g. switch abs from *on* to *off* by default).
  - **New entries:** *+ New entry* (below the radial view or in the right panel) opens a form for name, icon and type. For toggles, buttons and radial puppets you can create a new parameter right away (type, default value, synced, saved; the sync bits it costs are shown) or pick an existing one. A sub-menu entry can get a new, empty sub-menu file.
  - **Reorder:** drag entries around the circle. Dropping one on the centre moves it one level up.
  - **Organize:** duplicate, copy, cut and paste, or move an entry to any other menu.
  - **Remove** entries, or create a new sub-menu with one click.
  - **Guard rails:** keeps the 8-entry limit and refuses to move a sub-menu into itself.
  - **Undo:** everything works with Unity's undo (Ctrl+Z).
- **Build preview (VRCFury, Modular Avatar):**
  - Menu entries that prefabs such as GoGoLoco only add during the build are shown in purple, marked *Preview*. Their sub-menus can be opened and browsed.
  - Preview only: these entries can't be edited, moved or deleted here. Your own entries stay editable as usual.
  - VRChat shows 8 entries at most. If a menu gets longer, it is split like in the build: 7 entries plus *Next* (*More* with Modular Avatar only), the rest on the next page.
  - Next to your sync bits you see an estimate of the bits the build adds.
  - VRCFury's *Move or Rename Menu Item*, *Reorder Menu Item* and *Override Menu Icon* are applied to the preview. Your own entries that get moved appear in purple at their new place; at the original place they stay editable and are dimmed in the structure tree.
  - **Note:** VRCFury's SPS menu is not shown in the preview.
  - *Show preview* turns it on or off.
- **Dead entry detection:**
  - **Errors:** an entry has no parameter, its parameter is missing from the parameter list, or its sub-menu is missing.
  - **Warnings:** the parameter is not used in any animator or component, or every animation behind it only points to objects that no longer exist on the avatar.
  - Also warns about empty sub-menus, menus with more than 8 entries and puppets without a Float parameter.
- **Free sync bits:**
  - When you remove an entry and its parameters are no longer used by any other menu entry, a banner lists them.
  - For each parameter you can set `synced = false`, change its **default value** and turn **saved** on or off, all in one click. Notes show what else still uses each parameter.
  - **Use menu entry value** sets the default to what the removed toggle switched on, so that state stays permanently (e.g. an outfit stays visible).
  - Parameters that look risky are not pre-selected: written by a local-only parameter driver, referenced by a component, or looking like OSC / face tracking.
- **Parameters & sync tab:**
  - All parameters at a glance: type, synced, saved, bit cost, number of menu entries and animator layers using them, and a status.
  - A sync budget bar shows used and free bits.
  - **Select safe candidates**, then unsync them or delete them from the list.
- **Avatar analysis:**
  - Reads the descriptor's playable layers, plus any animator referenced by a component on the avatar (e.g. VRCFury Full Controller, Modular Avatar Merge Animator).
  - Looks at conditions, blend trees, state parameters and parameter drivers, plus string references in components (contacts, PhysBones with their `_IsGrabbed` / `_Angle` / … suffixes).
- **Automatic backups:**
  - Before a menu or parameter file is changed for the first time in an editor session, it is copied to `Gireisonworks Backups/Menu Editor/<timestamp>/` in your project folder (outside `Assets`).
  - Restoring a backup keeps the GUIDs, so all references stay intact.
- **No hard SDK dependency:** works through Unity's serialization, so SDK updates don't break it.
- **Multilingual editor:** English (default), Deutsch, Français, Español, Italiano.

## Requirements

- Unity 2022.3 (VRChat's current Unity version); also tested with Unity 6 (6000.0) and VRChat SDK 3.11 beta
- VRChat Avatars SDK 3
- An avatar with a VRC Avatar Descriptor, an expressions menu and expression parameters

## Installation

1. Download `GWME.v.1.0.unitypackage` from the [latest release](../../releases/latest) and import it into your Unity project (**Assets → Import Package → Custom Package**). Alternatively, copy the `Editor` folder from this repository into your project's `Assets` (for example `Assets/Gireisonworks/Editor`).
2. Open **Tools → Gireisonworks → Menu Editor**.

It installs next to *Face Tracking Extras* without conflicts.

## Usage

1. **Avatar:** the window picks the selected avatar, or the first one in the scene. You can also drag an avatar into the *Avatar* field. Menu and parameters are taken from its descriptor.
2. **Language:** pick your language at the top right (English is the default).
3. **Find dead entries:** turn on *Only show problems* in the structure tree. Red markers are errors, orange markers are warnings. Select an entry to see why in the *Check* section on the right.
4. **Add entries:** press **+ New entry**, fill in name, type and parameter, then **Create**. The entry goes into the menu currently shown in the middle; navigate first to put it into a sub-menu.
5. **Clean up:** remove entries with the **Remove** button, the right-click menu or the Delete key. Drag entries to sort them, or use **Move to…** to put them into another sub-menu.
6. **Free sync bits:**
   - After removing an entry, the banner at the top lists its parameters that no menu uses any more.
   - For each one, choose whether to stop syncing it, which **default value** it should keep from now on, and whether it stays **saved**. Then press **Apply changes**.
   - The **Parameters & sync** tab gives you the same for all parameters at once.
7. **Undo:** if something went wrong, use Ctrl+Z or restore a backup from the **Backups** tab.
8. Upload your avatar as usual.

## What "synced = false" means

A parameter with `synced = false` still works for you locally and in your animator, but other players always see its default value. That is exactly right for parameters whose menu entry you removed: nobody can change them any more, so there is nothing to sync.

Because nothing changes the parameter any more, its **default value** decides the avatar's state from now on. For example, set a clothing toggle to *on* if the item should stay visible. *Saved* only keeps a changed value across avatar switches, so without a menu entry you can usually turn it off.

**Keep sync on** for parameters that are set without a menu entry and must be visible to others:

- face tracking / OSC parameters (set by external apps)
- parameters set by a *local only* parameter driver (randomizers, auto-toggles)
- parameters set by tools that only run at build time

The tool warns you about these cases, but cannot see everything (for example OSC apps). If in doubt, leave it synced.

## Limitations

- The build preview is an estimate and may differ slightly from the uploaded menu. It covers VRCFury's Full Controller, Toggle, Move or Rename Menu Item, Reorder Menu Item and Override Menu Icon, and Modular Avatar's menu components. Other VRCFury features (for example the SPS menu, including entries moved into or out of it) and other build tools are not covered.
- The sync bits added by the build are estimated too; parameter compression by VRCFury is not taken into account.
- The dead-animation check works per animator layer. If a layer animates both removed and existing objects, it counts as "still doing something".
- VRChat processes OSC parameters outside Unity, so the tool can only guess them by name (`FT/`, `v2/`, `OSC…`).

## Files

```
Gireisonworks Menuadjuster/
├── Editor/                       editor tool scripts
│   ├── GWMenuEditorWindow.cs        window: tree, radial view, inspector, tabs
│   ├── GWRadialMenu.cs                radial menu drawing and hit testing
│   ├── GWPlaceholderIcons.cs          editor-only icons for entries without one
│   ├── GWMenuModel.cs                 menu / parameter access (no SDK dependency)
│   ├── GWMenuAnalysis.cs              avatar scan and menu diagnostics
│   ├── GWBuildMenus.cs                preview of menus added during the build
│   ├── GWMenuBackup.cs                backups and restore
│   └── GWMenuEditorLocalization.cs  translations
├── Tests/Editor/                 batchmode self-test (not part of the package)
│   └── GWMenuEditorTests.cs
├── images/                       screenshots for this README
├── gireisonworks-logo-3-wordmark.svg  logo for this README
├── README.md
├── CHANGELOG.md
└── LICENSE
```

## Credits

- **Code:** written by **Claude** (Anthropic's AI assistant, via Claude Code).
- **Idea, testing and avatars:** **Gireison** (Gireisonworks).

## License

Released under the [MIT License](LICENSE): you may use, copy, modify and redistribute it, including commercially, as long as the copyright notice is kept.
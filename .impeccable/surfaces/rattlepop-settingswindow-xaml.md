---
version: 1
slug: "rattlepop-settingswindow-xaml"
primary_target: "rattlepop/SettingsWindow.xaml"
related_targets: ["rattlepop/CursorRoleAdjustWindow.xaml"]
---

# App settings redesign

- **Job and audience:** A rarely opened, tray-first Windows utility for users who need to confirm status or change one setting quickly. Operate mode. Light and dark themes have equal priority.
- **Selected direction:** “Signal Rail” is locked. Use the slim left rail, cobalt top status ribbon, one focused content canvas, restrained ruled groups, and a persistent selection preview. The approved north star is `.impeccable/mocks/app-control-rundown-signal-rail-approved.png`.
- **Navigation and language:** Order navigation as Overview, Cursor, Triggers, License, Advanced, About. Use “Triggers” for Shake, Hotkey, and Double Ctrl. Reserve “Activation” for license activation only.
- **Cursor selector:** Use one compact connected four-segment selector for Standard, Standard Black, Classic Adwaita, and Adwaita Yellow. Each segment has its cursor image and label. Use a thin cobalt selection outline and the real yellow cursor for Adwaita Yellow. Place “Manage collections...” at the section heading edge.
- **Boundaries:** Keep current product behavior and WPF-native affordances. Do not use a card wall, gradients, glass, glow, oversized marketing type, or theme-specific feature differences. The mock is a north star, not rasterized application UI.

## Implementation inventory

| Visible commitment | Implementation medium |
| --- | --- |
| Window shell, title bar, navigation rail, and status ribbon | Semantic WPF XAML using shared theme resources |
| Navigation and setting icons | Existing or one consistent vector icon source |
| Four collection selector segments | Reusable WPF selector using existing collection data and cursor bitmaps |
| Yellow cursor preview | Existing project cursor asset, never extracted from the mock |
| Sliders, toggle, buttons, focus, disabled, and error states | Accessible WPF controls and styles |
| Light and dark themes | Shared semantic tokens with equal contrast and state coverage |
| Thin rules and registration cues | WPF vector geometry and borders |

## Position adjustment direction

- **Approved composition:** “Split Calibrator” at `.impeccable/mocks/position-adjustment-split-calibrator.png`.
- **Topology:** Keep the position adjustment as a focused dialog. Use a shallow context header, a 68/32 workspace, a large checkerboard calibration stage and legend on the left, a ruled Position inspector on the right, and a fixed action footer.
- **Interaction:** Dragging the PNG cursor remains primary. X/Y numeric controls provide exact adjustment. Keep Reset, Cancel, Save, validation, per-monitor DPI behavior, and role/file context. Put dense measurements under collapsed “Technical details.”
- **Themes:** Light and dark implementations must have equal hierarchy, contrast, control states, and preview clarity.
- **Do not literalize:** The generated helper sentence about positive offsets is not product truth. Derive any direction copy from the existing hotspot math or omit it. The cursor images, target position, values, and checker density illustrate state; they are not fixed runtime data.

### Position adjustment inventory

| Visible commitment | Implementation medium |
| --- | --- |
| Focused resizable dialog and 68/32 split | Semantic WPF XAML layout |
| Checkerboard live comparison stage | Existing `DrawingBrush`, `Canvas`, and runtime cursor images |
| Mouse-point crosshair and corner cues | WPF vector geometry |
| X/Y numeric controls and validation | Existing settings flow with WPF numeric input styling |
| Reset, Cancel, and Save footer | Native WPF buttons and dialog behavior |
| Collapsed Technical details | WPF expander using existing diagnostic text |

## Cursor Preview Center direction

- **Approved composition:** “Cursor Contact Sheet” at `.impeccable/mocks/cursor-preview-center-contact-sheet.png`.
- **Entry point:** Open it from “Manage collections...” on the Cursor page. Keep it inside the Settings window so users retain navigation and context.
- **Topology:** Use a compact 70/30 workspace. The left side is a flat, ruled four-column contact sheet. The right side is a persistent inspector for the selected pointer. Keep all 14 Windows cursor roles visible without tabs or hidden categories.
- **Interaction:** Selecting a role updates the inspector. Hover or click can start the existing live cursor preview. Always end the preview when focus moves away, the page changes, or the window closes. Keep Adjust position, Change file, Clear, and render progress.
- **States:** Show Valid, Missing, and Unassigned clearly. Append unassigned PNG files after the 14 fixed roles. Keep import folder, import zip, export zip, remove collection, and package-collection controls.
- **Responsive limit:** Preserve four columns at the supported minimum Settings window size. Use scrolling for overflow instead of adding custom responsive layout logic.
- **Themes:** System, Light, and Dark must have equal hierarchy, contrast, control states, thumbnail clarity, and keyboard focus.
- **Do not literalize:** Use the repository cursor assets and generated runtime thumbnails. Names, file paths, status, progress, and pointer previews must come from current data, not the mock image.

### Cursor Preview Center inventory

| Visible commitment | Implementation medium |
| --- | --- |
| Four-column contact sheet with 14 fixed roles | WPF `ItemsControl` or existing grid data with shared row/card styles |
| Cursor thumbnails | Existing cursor collection files and render cache |
| Persistent selected-role inspector | Bound WPF panel using the selected `CursorRoleRow` |
| Valid, Missing, and Unassigned states | Existing role status model with semantic theme brushes |
| Live hover and click preview | Existing cursor preview start/end methods |
| Adjust position, Change file, and Clear actions | Existing role-edit handlers |
| Import, export, remove, and package controls | Existing collection management handlers |
| Render progress | Existing cursor prewarmer progress |

## Licensed activation acknowledgement

- **Approved composition:** “Signal Confirmed” at `.impeccable/mocks/license-thank-you-signal-confirmed.png`.
- **Trigger:** Show once in memory immediately after a new successful license activation. Do not show it for startup validation, refresh, or later licensed visits.
- **Topology:** Replace the normal License management content in place with a 42/58 cursor-registration stage and thank-you acknowledgement. Keep the Signal Rail shell and navigation visible.
- **Feedback:** While the acknowledgement is visible, the cobalt ribbon reads “License signal confirmed” and names the active plan. Continue returns to the normal License page and restores the usual Ready summary.
- **Motion:** Resolve the registration frame once with a short ease-out. Move keyboard focus to Continue. Do not use a modal, confetti, sound, glow, or repeating animation.

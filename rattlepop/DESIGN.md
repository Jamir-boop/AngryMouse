---
name: rattlepop Windows app
description: A compact signal-panel interface for a tray-first cursor utility.
colors:
  cobalt: "#0A66E8"
  cobalt-light: "#075CCB"
  signal-yellow: "#FFBE18"
  dark-window: "#1E1F23"
  dark-surface: "#1B1F25"
  dark-rail: "#15181D"
  dark-text: "#E5E7EB"
  dark-muted: "#B4BBC7"
  light-window: "#F7F7F7"
  light-surface: "#FFFFFF"
  light-rail: "#FBFBFA"
  light-text: "#111827"
  light-muted: "#4B5563"
  success: "#16A34A"
  danger: "#DC2626"
typography:
  display:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "28px"
    fontWeight: 800
    lineHeight: 1
    letterSpacing: "normal"
  title:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "18px"
    fontWeight: 600
    lineHeight: 1.2
  body:
    fontFamily: "Segoe UI Variable Text, Segoe UI, sans-serif"
    fontSize: "13px"
    fontWeight: 400
    lineHeight: 1.45
rounded:
  control: "3px"
  switch: "11px"
spacing:
  xs: "6px"
  sm: "10px"
  md: "14px"
  lg: "18px"
  xl: "24px"
components:
  status-ribbon:
    backgroundColor: "{colors.cobalt}"
    textColor: "#FFFFFF"
    rounded: "0"
    padding: "0 20px"
    height: "44px"
  button-primary:
    backgroundColor: "{colors.cobalt}"
    textColor: "#FFFFFF"
    rounded: "{rounded.control}"
    padding: "6px 16px"
    height: "36px"
  ruled-panel:
    backgroundColor: "{colors.dark-surface}"
    textColor: "{colors.dark-text}"
    rounded: "0"
    padding: "18px"
---

# Design System: rattlepop Windows app

## Overview

**Creative North Star: "Signal Rail"**

The app is a rarely opened control surface for a tray-first utility. It gives users one clear status, one navigation rail, and one focused workspace. The cursor remains the dominant product object.

**The One-Task Rule.** Each page owns one task. Do not rebuild the old stacked settings form inside the new shell.

## Colors

System, Light, and Dark modes use the same semantic resource keys. System mode follows the Windows application theme. Cobalt carries current state and selection. Signal yellow is limited to the rail cue and real cursor artwork. Green, red, and muted text communicate Valid, Missing, and Unassigned states.

**The Equal-Theme Rule.** Every control state and content state must remain clear in all three theme modes.

## Typography

Barlow Condensed supplies compressed page and section headings. Segoe UI Variable Text supplies all settings, values, help, and diagnostics. Page headings use the 28px display role; section headings use the 18px title role; operating copy stays compact at approximately 13px.

**The Two-Voice Rule.** Barlow announces the task. Segoe explains and operates it.

## Layout

The main window uses a 176px navigation rail, a 44px status ribbon, and one scrollable workspace. Normal operation uses a 1040px by 820px window with a 960px by 650px minimum. Ruled panels use 18px internal padding and 14px to 24px separation.

The Cursor Preview Center uses a four-column contact sheet and a persistent inspector. The position dialog uses a 68/32 stage-to-inspector split. At constrained heights, content scrolls instead of changing topology.

## Elevation & Depth

The WPF app is flat. One-pixel rules, tonal surfaces, and selected outlines provide structure. Do not add shadows, glass, glow, or gradients.

## Shapes

Panels stay square. Controls use restrained 3px corners. Pills are limited to the toggle-switch track. Cursor thumbnails retain their native bitmap shape and are never clipped into decorative containers.

## Components

- **Navigation rail:** vector icon, text label, yellow current-page cue, and cobalt selection state.
- **Status ribbon:** Ready state on the left and collection plus trigger summary on the right.
- **Collection selector:** four connected segments with repository cursor assets and a thin cobalt selected outline.
- **Ruled panel:** one border, one surface, and internal dividers where rows share a task.
- **Contact sheet:** four columns, fourteen fixed role cells, semantic status, and one selected-pointer inspector.
- **Toggle switch:** descriptive label on the left and a 42px native WPF switch on the right.
- **Primary button:** cobalt fill and white text. Destructive actions use a red outline and label.

## Do's and Don'ts

### Do:

- Use repository cursor images and live runtime state.
- While a role cell is hovered, use that role's native pointer inside the cell without changing or saving the Windows cursor scheme.
- Keep keyboard focus visible and controls at least 36px high where layout permits.
- End live cursor preview on pointer leave, page change, or window close.
- Keep Activation language on the License page only; use Triggers for Shake, Hotkey, and Double Ctrl.

### Don't:

- Do not add a UI framework or icon-font dependency.
- Do not create same-size card walls or nested cards.
- Do not change cursor rendering, trigger detection, hotspot math, or license behavior for visual work.
- Do not rasterize text or controls from approved mockups.

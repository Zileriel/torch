# UI API

`Scene.UI` owns a retained screen-space tree. Add controls beneath `Scene.UI.Root`; the canvas lays them out against the current scene viewport and draws them after world rendering.

## Layout

`UiPanel` supports four layout modes:

- `Absolute` positions children using `Anchor` and `Position` offsets.
- `Horizontal` arranges children from left to right.
- `Vertical` arranges children from top to bottom.
- `Grid` uses equal cells and the configured `Columns` count.

All elements support optional `Width` and `Height`, `MinimumSize`, `MaximumSize`, `Margin`, and horizontal/vertical alignment. Panels add `Padding` and `Spacing`. Auto size comes from each control's content. Call `Scene.UI.Layout(new(width, height))` when manually laying out a canvas outside the engine loop.

## Controls

- `UiPanel` groups and arranges child elements, with an optional background color.
- `UiLabel` displays text with font size, tint, and text alignment.
- `UiButton` supports click callbacks, enabled, hovered, pressed, and focused states.
- `UiProgressBar` displays a value against a maximum.

`UiElement` is the extension point for custom controls. Override measurement, arrangement, update, pointer, focus, or draw hooks. `UiDrawingContext` exposes rectangle and text drawing without exposing Raylib types.

## Input and focus

Pointer presses target the topmost visible element under the pointer. Events bubble through parent panels until marked handled. Buttons capture the press and activate on release inside their bounds. Tab and arrow keys move focus; Enter and Space activate a focused button. Gamepad D-pad directions move focus and the primary confirm button activates it. Disabled and hidden controls cannot receive focus or activation.

Set `AccessibleName` on interactive controls to provide a stable descriptive name for future accessibility tooling. Operating system accessibility bridges and analog-stick navigation are not implemented yet.

## Theme

`Scene.UI.Theme` contains default panel, button, text, and progress colors. Controls can also set local tint or track/fill overrides. Layout currently uses pixel units and does not apply DPI scaling.

## Example

```csharp
var panel = Scene.UI.Root.Add(new UiPanel
{
    Width = 360,
    Height = 220,
    Anchor = UiAnchor.Center,
    LayoutMode = UiLayoutMode.Vertical,
    Padding = new(20),
    Spacing = 12
});

panel.Add(new UiLabel { Text = "New Game", HorizontalAlignment = UiAlignment.Stretch });
var start = panel.Add(new UiButton { Text = "Start", Height = 44, HorizontalAlignment = UiAlignment.Stretch });
start.Clicked += () => panel.IsVisible = false;
```

# UI API

`Scene.UI` owns a retained screen-space tree. Add controls beneath `Scene.UI.Root`. The canvas lays out and draws after the world and its post effects. A `WorldCanvas` adds a separate tree in world coordinates.

## Layout and themes

`UiPanel` supports absolute anchors, horizontal and vertical stacks, equal-cell grids, and wrapping rows. Elements support width, height, size limits, margins, alignment, visibility, and opacity. Panels add padding and spacing. `UiDockPanel` arranges children along an edge or fills the remaining space. `UiScrollView` clips its content and scrolls with the pointer wheel. Set `ContentSize` to the size of the scrollable area.

`Scene.UI.Scale` scales the layout and input coordinates. `Scene.UI.Theme` supplies default colors. Set an element's `Theme` to override colors for its subtree. Panels can use `UseThemeBackground` or a custom `Background`.

```csharp
var panel = Scene.UI.Root.Add(new UiPanel
{
    Width = 360, Height = 220, Anchor = UiAnchor.Center,
    LayoutMode = UiLayoutMode.Vertical, Padding = new(20), Spacing = 12
});
var start = panel.Add(new UiButton { Text = "Start", Height = 44, HorizontalAlignment = UiAlignment.Stretch });
start.Clicked += () => panel.IsVisible = false;
```

## Controls

Built-in controls include labels, images, buttons, checkboxes, radio groups, sliders, text fields, dropdowns, progress bars, separators, color pickers, tabs, and tree views. `UiDialog` opens a modal overlay with a focus scope. `UiPopup` and `UiContextMenu` open transient content. `UiWindow` supports dragging by its title bar.

`UiVirtualList` creates only the rows needed for the visible range and reuses them as the list scrolls. Call `Refresh()` when data for an existing index changes.

```csharp
var list = Scene.UI.Root.Add(new UiVirtualList(
    () => new UiLabel { FontSize = 16 },
    (row, index) => ((UiLabel)row).Text = items[index].Name)
{
    Width = 300, Height = 200, ItemHeight = 24, ItemCount = items.Count
});
```

## Input and focus

Pointer events bubble until handled. Buttons activate on release inside their bounds. Tab and Shift+Tab traverse focus, and arrows and the gamepad D-pad or left stick move focus spatially. Sliders and text fields handle left and right when focused. Text fields support selection, editing, and clipboard shortcuts. Enter or Space activates buttons, and Escape closes the top dialog or popup.

`Scene.UiCapturesKeyboard` indicates that a UI has focus or a modal dialog. Game code can use it to suppress gameplay actions while editing text. Set `AccessibleName` for descriptive control names. Operating system accessibility integration remains future work.

## Binding and animation

`UiElement.Bind` reads a value during updates and applies it when it changes. Text fields, sliders, and checkboxes also support two-way bindings. Dispose the returned binding to detach it.

```csharp
var volume = Scene.UI.Root.Add(new UiSlider { Width = 180, Height = 24 });
var binding = volume.BindValue(() => settings.Volume, value => settings.Volume = value);
panel.AnimateOpacity(1, 0.25f, Easing.QuadraticOut);
```

`AnimateOpacity` and `AnimatePosition` return a cancellable `UiAnimation`. Elements update their bindings and animations while hidden if their parent is visible.

## World space and custom controls

Create a `WorldCanvas` with a size and add controls to its `Canvas.Root`. Its transform position sets the world origin. World UI draws through each camera that includes its layer. Pointer input uses the primary camera. Rotation and scale of the world canvas transform are currently ignored. Use `Canvas.Scale` to scale its content.

Derive from `UiElement` or `UiPanel` for custom controls. Override measurement, arrangement, update, pointer, scroll, focus, navigation, text input, or draw hooks. `UiDrawingContext` exposes rectangle, text, and texture drawing.

Run `dotnet run --project samples/UiSample` for the interface lab with bindings, a virtual inventory, a tree, a modal dialog, and a world-space control.

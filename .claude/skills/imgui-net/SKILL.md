---
name: imgui-net
description: ImGui.NET (C# immediate-mode GUI) inside the NamelessRogue MonoGame repo. Use when asked to add a debug panel, HUD overlay, editor screen, or live-tunable UI to this game, integrate ImGui widgets with MonoGame's GraphicsDevice, draw ImGui images/fonts/icons, or fix input routing between UI and the roguelike intent system. Covers the repo's ImGuiRenderer frame loop, UIRenderSystem screens, ImGUI_FontLibrary fonts, ImGuiImageLibrary icons, and the pinned ImGui.NET 1.89.4 API limits.
---

# ImGui.NET in NamelessRogue — C# immediate-mode UI in MonoGame

## Overview

The game (`NamelessRogue`, net8.0-windows, MonoGame 3.8 WindowsDX) renders UI with **ImGui.NET 1.89.4** (pinned in `NamelessRogue.csproj`). ImGui is immediate mode: every frame you call `ImGui.Button(...)` etc. between `NewFrame()` and `Render()`; state lives in your own C# fields (`ref` parameters), not in widget objects.

Two repo layers matter:

- `NamelessRogue/Engine/Infrastructure/ImGuiRenderer.cs` — owns the ImGui context, feeds it XNA input (mouse/keys/text), rebuilds the font atlas, and submits draw data through a `BasicEffect`. Entry points: `BeforeLayout(GameTime)` and `AfterLayout()`.
- `NamelessRogue/Engine/Systems/UIRenderSystem.cs` — a `BaseSystem` added to every context by `ContextFactory`. Its `Update` runs `BeforeLayout` → each `game.CurrentContext.ContextScreens`' `DrawLayout()` → `AfterLayout`. **All ImGui calls belong inside a screen's `DrawLayout()`**, i.e. inside that window.

Note the split: main menus use **Gum UI** (`GumUiRenderingSystem`, `Content/GumScreens/GumViewModels`); ImGui is for in-game overlays, editors, and world-generation screens (`IngameScreen`, `MapScreen`, `Editor*Screen`, `WorldGenerationUI`). Don't rebuild a menu in ImGui — extend the existing screen type.

## Instructions

### Adding or editing a UI screen

1. Implement `IBaseGuiScreen` (`UiSize`, `DrawLayout()`); most screens extend `BaseScreen`, which already holds `game`, `uiSize` (from `game.GetActualWidth/Height()`), `ButtonWithSound` (plays "ButtonClick"), `DrawCooldownCircle` (foreground draw list), and `ColorToUInt`.
2. Full-screen panel pattern used across the repo:
   ```csharp
   ImGui.SetNextWindowPos(System.Numerics.Vector2.Zero);
   ImGui.Begin("", ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoTitleBar
                   | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar);
   ImGui.SetWindowSize(uiSize);
   ImGui.BeginChild("menu", sidebarSize, false);  // panel inside the frame
   // ... widgets ...
   ImGui.EndChild();
   ImGui.End();
   ```
3. Wire the screen into the context's screen list (via `UIContainer.Instance` / `ContextFactory`) so `UIRenderSystem` draws it.

### Types and colors

ImGui takes `System.Numerics.Vector2/Vector4` — **not** `Microsoft.Xna.Framework` types. Screens commonly alias `using Vector2 = System.Numerics.Vector2;` and `using Color = System.Drawing.Color;` while MonoXna types stay aliased separately (`Color = Microsoft.Xna.Framework.Color` in some files). Watch which alias is in scope before passing coordinates or colors. Colors for draw lists are `ImU32`: use `BaseScreen.ColorToUInt(System.Drawing.Color)` or `ImGui.ColorConvertFloat4ToU32`.

### Fonts

`ImGUI_FontLibrary` (static `ImFontPtr` fields: AnonymousPro 32/24/16/8) is filled once in `ImGuiRenderer.SetupInput()` from `Content\Fonts\AnonymousPro-Regular.ttf`. Use with `ImGui.PushFont(ImGUI_FontLibrary.AnonymousPro_Regular24)` / `ImGui.PopFont()` around text. **ImGui.NET 1.89.4 bakes font sizes into the atlas at load time** — a new size means adding a field and an `AddFontFromFileTTF(path, size)` line in `SetupInput()`, then `RebuildFontAtlas()` has already run by then (atlas rebuild happens once, in `UIRenderSystem`'s constructor path).

### Icons and images

Bind a `Texture2D` once via `UIRenderSystem.ImGuiRendererInstance.BindTexture(texture)` → `IntPtr`, cache it in `ImGuiImageLibrary.Textures` keyed by sprite file name (factories like `ItemLibrary`/`BuffLibrary` do this at load; editors bind dynamically). Draw with `ImGui.Image(handle, size, uv0, uv1, tint)`. Never re-bind per frame; call `UnbindTexture` if a texture is released.

### Input routing

`ImGuiRenderer.UpdateInput()` feeds ImGui: mapped keys only (Tab, arrows, PageUp/Down, Home/End, Delete, Backspace, Enter, Escape, Space, A, C, V, X, Y, Z), modifiers, mouse position/buttons, wheel delta, `DisplaySize` from the back buffer (framebuffer scale fixed at 1), and text characters from `Window.TextInput` (ignored when `!game.IsActive`). **Gotcha:** the game's `InputSystem` subscribes to the same window events and translates keys into roguelike intents; there is no `WantCapture` check anywhere. If a context contains both `InputSystem` and `UIRenderSystem` (e.g. in-game context menus), guard intent translation with `ImGui.GetIO().WantCaptureKeyboard` / `WantTextInput` so typing in a text field doesn't fire game commands. Extend the key map in `SetupInput()` if you need more ImGui keyboard navigation.

### Version limits

The package is pinned to **1.89.4**: no docking/multi-viewport APIs, no runtime font scaling (`PushFont(font, size)` is 1.92+), atlas is size-baked. Write against 1.89 signatures; upgrading the package is a deliberate change (font-atlas path and renderer calls need review).

## Examples

### Example 1: Full-screen editor panel with a sidebar

```csharp
public override void DrawLayout()
{
    ImGui.SetNextWindowPos(System.Numerics.Vector2.Zero);
    ImGui.Begin("", ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoTitleBar
                    | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar);
    ImGui.SetWindowSize(uiSize);
    ImGui.PushFont(ImGUI_FontLibrary.AnonymousPro_Regular24);

    ImGui.BeginChild("sidebar", new System.Numerics.Vector2(300, uiSize.Y), false);
    ImGui.Text("Name");
    ImGui.InputText("##nameInput", ref selectedItemName, 30);
    ImGui.SameLine();
    if (ButtonWithSound("Rename", buttonSize)) rename();
    ImGui.EndChild();

    ImGui.SameLine();
    ImGui.BeginChild("##list", new System.Numerics.Vector2(uiSize.X - 310, uiSize.Y), true);
    foreach (var item in items) ImGui.Text(item.Name);
    ImGui.EndChild();

    ImGui.PopFont();
    ImGui.End();
}
```

### Example 2: Show a bound icon in the HUD

```csharp
// bind once at load (factory pattern):
ImGuiImageLibrary.Textures.Add(fileName, UIRenderSystem.ImGuiRendererInstance.BindTexture(texture));
// draw each frame:
var handle = ImGuiImageLibrary.Textures[fileName];
ImGui.Image(handle, new System.Numerics.Vector2(48, 48));
```

## Guidelines

- Build UI only inside a context screen's `DrawLayout()` — never from logic systems; enqueue `ICommand`s through the `Commander` for anything that mutates game state.
- Keep UI state in plain fields (`ref` params); rebuild widgets every frame, don't store widget objects.
- Match every `Begin*` with its `End*` (except `Begin()` which always needs `End()`; `BeginChild`/`BeginTable`/`BeginCombo`/`BeginPopup` only if their `Begin` returned true).
- Duplicate labels collide on ID — use `##suffix` or `PushID` (the file-tree code in `BaseScreen._fillTreeRecursive` shows the `PushID(hash)` pattern).
- Use `System.Numerics` vectors for ImGui and check color aliases; convert to `ImU32` for draw-list calls.
- Cache texture bindings in `ImGuiImageLibrary.Textures`; bind at load time, not per frame.
- Stick to ImGui.NET 1.89.4 APIs unless the package upgrade is intentional.
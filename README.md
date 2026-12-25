![Kari.UI: Avalonia themes and controls for creative apps](https://raw.githubusercontent.com/0xSaturno/Kari.UI/main/.github/banner.svg)

[![NuGet version](https://img.shields.io/nuget/v/Kari.UI?style=flat-square&label=NuGet&color=0369A1)](https://www.nuget.org/packages/Kari.UI)
[![Avalonia 11 and 12](https://img.shields.io/badge/Avalonia-11%20%7C%2012-0369A1?style=flat-square)](https://github.com/0xSaturno/Kari.UI#use-it-in-your-app)
[![MIT license](https://img.shields.io/badge/License-MIT-0369A1?style=flat-square)](https://github.com/0xSaturno/Kari.UI/blob/main/LICENSE)

Kari.UI is a compact dark theme and control library for [Avalonia](https://avaloniaui.net) desktop apps. It styles Avalonia's own controls, from buttons to the DataGrid, and adds new ones: a color picker with HDR, a command palette, an easing editor, a tool menu at the pointer, toasts, dialogs and more.

## Try it

The gallery shows every control. You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```
git clone https://github.com/0xSaturno/Kari.UI.git
cd Kari.UI
dotnet run --project Kari.UI.Gallery
```

This builds it for Avalonia 11. Add `-p:KariAvalonia=12` to the last command for Avalonia 12.

## Use it in your app

Kari.UI needs .NET 8 or later. The package version depends on your Avalonia version, and the wrong one makes the app crash at start.

For Avalonia 12 (12.1 or later):

```
dotnet add package Kari.UI
```

For Avalonia 11 (11.2.3 or later):

```
dotnet add package Kari.UI --version "0.1.*"
```

Then use the theme in `App.axaml`. It replaces `FluentTheme`:

```xml
<Application xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:kari="using:Kari.UI"
             x:Class="MyApp.App"
             RequestedThemeVariant="Dark">
  <Application.Styles>
    <kari:KariTheme Accent="Sky" Tone="Blue" />
  </Application.Styles>
</Application>
```

The controls are in `using:Kari.UI.Controls`.

## Colors

- `Accent`: Sky, Teal, Emerald, Amber, Rose or Violet. `CustomAccentColor` takes any other color.
- `Tone`: Blue, Black or Gray for the surfaces, borders and text.

Both can change while the app runs:

```csharp
KariTheme.TryGetCurrent()!.Tone = KariTone.Gray;
```

Text, borders, icons and focus rings are made to meet the WCAG 2.1 AA contrast in all three tones.

## License

[MIT](https://github.com/0xSaturno/Kari.UI/blob/main/LICENSE)

## OneWare.Markdown.Avalonia.Tight

Markdown viewer for [Avalonia](https://avaloniaui.net). This is the fork of
[Markdown.Avalonia](https://github.com/whistyun/Markdown.Avalonia) used by [OneWare Studio](https://one-ware.com/studio).

- Clean look similar to GitHub, with task lists and alerts such as `> [!NOTE]`
- Text selection across the whole document
- Long documents are loaded step by step

| Add-on | Content |
| --- | --- |
| [OneWare.Markdown.Avalonia.SyntaxHigh](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.SyntaxHigh) | Syntax highlighting of code blocks |
| [OneWare.Markdown.Avalonia.Svg](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.Svg) | SVG images |
| [OneWare.Markdown.Avalonia.Html](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.Html) | Common HTML tags |

### Usage

```xml
<md:MarkdownScrollViewer xmlns:md="https://github.com/whistyun/Markdown.Avalonia.Tight"
                         Markdown="{Binding MarkdownText}" />
```

Documents can also be loaded from a resource with `Source="avares://YourAssembly/Assets/Test.md"` or written directly
between the tags. See the [documentation of the original](https://github.com/whistyun/Markdown.Avalonia/wiki/How-to-use).

Only the package id differs from the original. Assembly names and namespaces are the same, so use it **instead of**
the original package, not together with it.

Report problems of this fork in [its repository](https://github.com/hendrikmennen/Markdown.Avalonia). License: MIT.

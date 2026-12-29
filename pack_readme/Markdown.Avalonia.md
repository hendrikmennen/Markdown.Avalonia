## OneWare.Markdown.Avalonia

Markdown viewer for [Avalonia](https://avaloniaui.net) with syntax highlighting, SVG images and HTML tags. This is
the fork of
[Markdown.Avalonia](https://github.com/whistyun/Markdown.Avalonia) used by [OneWare Studio](https://one-ware.com/studio).

It combines these packages. Reference them separately if you don't need everything:

- [OneWare.Markdown.Avalonia.Tight](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.Tight): the viewer
- [OneWare.Markdown.Avalonia.SyntaxHigh](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.SyntaxHigh): syntax highlighting of code blocks
- [OneWare.Markdown.Avalonia.Svg](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.Svg): SVG images
- [OneWare.Markdown.Avalonia.Html](https://www.nuget.org/packages/OneWare.Markdown.Avalonia.Html): common HTML tags

### Usage

```xml
<md:MarkdownScrollViewer xmlns:md="https://github.com/whistyun/Markdown.Avalonia"
                         Markdown="{Binding MarkdownText}" />
```

Documents can also be loaded from a resource with `Source="avares://YourAssembly/Assets/Test.md"` or written directly
between the tags. See the [documentation of the original](https://github.com/whistyun/Markdown.Avalonia/wiki/How-to-use).

Only the package id differs from the original. Assembly names and namespaces are the same, so use it **instead of**
the original package, not together with it.

Report problems of this fork in [its repository](https://github.com/hendrikmennen/Markdown.Avalonia). License: MIT.

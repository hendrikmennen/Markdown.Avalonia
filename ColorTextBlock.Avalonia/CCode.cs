using Avalonia;
using Avalonia.Media;
using ColorTextBlock.Avalonia.Fonts;
using System;
using System.Collections.Generic;

namespace ColorTextBlock.Avalonia
{
    /// <summary>
    /// Monospace decoration
    /// </summary>
    public class CCode : CSpan
    {
        /// <summary>
        /// Monospace font family used for code display.
        /// </summary>
        /// <see cref="MonospaceFontFamily"/>
        public static readonly StyledProperty<FontFamily> MonospaceFontFamilyProperty =
            AvaloniaProperty.Register<CCode, FontFamily>(
                nameof(MonospaceFontFamily),
                defaultValue: FontFamilyCollector.TryGetMonospace() ?? FontFamily.Default,
                inherits: true);

        /// <summary>
        /// Font size relative to the text around the code.
        /// </summary>
        /// <see cref="RelativeFontSize"/>
        public static readonly StyledProperty<double> RelativeFontSizeProperty =
            AvaloniaProperty.Register<CCode, double>(nameof(RelativeFontSize), defaultValue: 1d);

        private IDisposable? _parentFontSize;

        public CCode()
        {
            Bind(FontFamilyProperty, this.GetBindingObservable(MonospaceFontFamilyProperty));
        }

        public CCode(IEnumerable<CInline> inlines) : base(inlines)
        {
            Bind(FontFamilyProperty, this.GetBindingObservable(MonospaceFontFamilyProperty));
        }

        /// <summary>
        /// Monospace font family used for code display.
        /// </summary>
        public FontFamily MonospaceFontFamily
        {
            get { return GetValue(MonospaceFontFamilyProperty); }
            set { SetValue(MonospaceFontFamilyProperty, value); }
        }

        /// <summary>
        /// Font size relative to the text around the code, so it also fits into headings.
        /// </summary>
        public double RelativeFontSize
        {
            get { return GetValue(RelativeFontSizeProperty); }
            set { SetValue(RelativeFontSizeProperty, value); }
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == RelativeFontSizeProperty || change.Property == ParentProperty)
                UpdateFontSize();
        }

        private void UpdateFontSize()
        {
            _parentFontSize?.Dispose();
            _parentFontSize = null;
            ClearValue(FontSizeProperty);

            if (RelativeFontSize == 1d || Parent is not { } parent)
                return;

            // CInline and CTextBlock share the property of TextBlock
            _parentFontSize = parent.GetObservable(FontSizeProperty)
                .Subscribe(new FontSizeObserver(this));
        }

        private sealed class FontSizeObserver : IObserver<double>
        {
            private readonly CCode _owner;

            public FontSizeObserver(CCode owner) => _owner = owner;

            public void OnNext(double value) => _owner.SetValue(FontSizeProperty, value * _owner.RelativeFontSize);

            public void OnCompleted() { }

            public void OnError(Exception error) { }
        }
    }
}

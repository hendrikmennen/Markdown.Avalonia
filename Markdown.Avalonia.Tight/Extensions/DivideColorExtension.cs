using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Data.Core;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Markdown.Avalonia.Extensions
{
    public class DivideColorExtension : MarkupExtension
    {
        private readonly string _frmKey;
        private readonly string _toKey;
        private readonly double _relate;

        public DivideColorExtension(string frm, string to, double relate)
        {
            this._frmKey = frm;
            this._toKey = to;
            this._relate = relate;
        }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            BindingBase left;
            if (Color.TryParse(_frmKey, out var leftColor))
            {
                var leftBrush = new ImmutableSolidColorBrush(leftColor);
                left = CompiledBinding.Create<IBrush, IBrush>(v=>v, leftColor);
            }
            else
            {
                var lftExt = new DynamicResourceExtension(_frmKey);
                left = lftExt.ProvideValue(serviceProvider);
            }

            BindingBase right;
            if (Color.TryParse(_toKey, out var rightColor))
            {
                var rightBrush = new ImmutableSolidColorBrush(rightColor);
                right = CompiledBinding.Create<IBrush, IBrush>(v=>v, rightColor);
            }
            else
            {
                var rgtExt = new DynamicResourceExtension(_toKey);
                right = rgtExt.ProvideValue(serviceProvider);
            }

            return new MultiBinding()
            {
                Bindings = new BindingBase[] { left, right },
                Converter = new DivideConverter(_relate)
            };
        }
    }

    class DivideConverter : IMultiValueConverter
    {
        public double Relate { get; }

        public DivideConverter(double relate)
        {
            Relate = relate;
        }

        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            Color colL;
            if (values[0] is ISolidColorBrush bl)
                colL = bl.Color;
            else if (values[0] is Color cl)
                colL = cl;
            else
                return AvaloniaProperty.UnsetValue;

            Color colR;
            if (values[1] is ISolidColorBrush br)
                colR = br.Color;
            else if (values[1] is Color cr)
                colR = cr;
            else
                return new ImmutableSolidColorBrush(colL);

            static byte Calc(byte l, byte r, double d)
                => (byte)(l * (1 - d) + r * d);

            return new SolidColorBrush(
                        Color.FromArgb(
                            Calc(colL.A, colR.A, Relate),
                            Calc(colL.R, colR.R, Relate),
                            Calc(colL.G, colR.G, Relate),
                            Calc(colL.B, colR.B, Relate)));
        }
    }
}

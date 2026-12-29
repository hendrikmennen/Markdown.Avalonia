
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Metadata;
using Avalonia.Rendering.Composition;
using Avalonia.Utilities;
using Avalonia.VisualTree;
using ColorTextBlock.Avalonia.Geometries;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace ColorTextBlock.Avalonia
{
    /// <summary>
    /// TextBlock to enables character-by-character decoration.
    /// </summary>
    // 文字ごとの装飾を可能とするTextBlock
    public class CTextBlock : Control, ITextPointerHandleable
    {
        /// <summary>
        /// Use for adjusting vertical position between CTextBlocks. e.g. between a list marker and a list item.
        /// </summary>
        // リストマーカーと項目の縦位置の調整といった、CTextBlock間で文字の位置調整に使用します。
        private static readonly StyledProperty<double> BaseHeightProperty =
            AvaloniaProperty.Register<CTextBlock, double>("BaseHeight");

        /// <summary>
        /// Use to indicate the height of each lines. If this value is NaN, the height is calculated by content.
        /// </summary>
        /// <seealso cref="LineHeight"/>
        // 一行の高さ指定の為に使用します。指定がない(NaN)の場合、コンテンツによって行の高さが決まります。
        public static readonly StyledProperty<double> LineHeightProperty =
            AvaloniaProperty.Register<CTextBlock, double>(nameof(LineHeight), defaultValue: Double.NaN);

        /// <summary>
        /// The minimum height of each line as a multiple of the font size. Not used if <see cref="LineHeight"/> is set.
        /// </summary>
        public static readonly StyledProperty<double> RelativeLineHeightProperty =
            AvaloniaProperty.Register<CTextBlock, double>(nameof(RelativeLineHeight), defaultValue: Double.NaN);

        /// <summary>
        /// The brush of a line below the text over the entire width, e.g. for headings.
        /// </summary>
        public static readonly StyledProperty<IBrush?> RuleBrushProperty =
            AvaloniaProperty.Register<CTextBlock, IBrush?>(nameof(RuleBrush));

        /// <summary>
        /// The space between the text and the line of <see cref="RuleBrush"/>.
        /// </summary>
        public static readonly StyledProperty<double> RuleSpacingProperty =
            AvaloniaProperty.Register<CTextBlock, double>(nameof(RuleSpacing));

        /// <summary>
        /// Line to line spacing.
        /// </summary>
        /// <seealso cref="LineSpacing"/>
        // 行間の幅
        public static readonly StyledProperty<double> LineSpacingProperty =
            AvaloniaProperty.Register<CTextBlock, double>(nameof(LineSpacing), defaultValue: 0);

        /// <summary>
        /// The brush of background.
        /// </summary>
        /// <seealso cref="Background"/>
        public static readonly StyledProperty<IBrush?> BackgroundProperty =
            Border.BackgroundProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// The brush of characters.
        /// </summary>
        /// <seealso cref="Foreground"/>
        public static readonly StyledProperty<IBrush?> ForegroundProperty =
            TextBlock.ForegroundProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// The font family of characters
        /// </summary>
        /// <seealso cref="FontFamily"/>
        public static readonly StyledProperty<FontFamily> FontFamilyProperty =
            TextBlock.FontFamilyProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// The font weight of characters
        /// </summary>
        /// <seealso cref="FontWeight"/>
        public static readonly StyledProperty<FontWeight> FontWeightProperty =
            TextBlock.FontWeightProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// The font size of characters
        /// </summary>
        /// <seealso cref="FontSize"/>
        public static readonly StyledProperty<double> FontSizeProperty =
            TextBlock.FontSizeProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// The font style of characters
        /// </summary>
        /// <seealso cref="FontStyle"/>
        public static readonly StyledProperty<FontStyle> FontStyleProperty =
            TextBlock.FontStyleProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// Use to indicate the vertical position of text within line.
        /// For example, it is used to align text to the top or to the bottom.
        /// </summary>
        /// <seealso cref="TextVerticalAlignment"/>
        // テキストを上揃えで描画するか下揃えで描画するか指定します。
        public static readonly StyledProperty<TextVerticalAlignment> TextVerticalAlignmentProperty =
            AvaloniaProperty.Register<CTextBlock, TextVerticalAlignment>(
                nameof(TextVerticalAlignment),
                defaultValue: TextVerticalAlignment.Base,
                inherits: true);

        /// <summary>
        /// Use to indicate the mode of text wrapping.
        /// </summary>
        /// <seealso cref="TextWrapping"/>
        public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
            AvaloniaProperty.Register<CTextBlock, TextWrapping>(nameof(TextWrapping), defaultValue: TextWrapping.Wrap);

        /// <summary>
        /// Contents to be displayed.
        /// </summary>
        /// <seealso cref="Content"/>
        public static readonly DirectProperty<CTextBlock, AvaloniaList<CInline>> ContentProperty =
            AvaloniaProperty.RegisterDirect<CTextBlock, AvaloniaList<CInline>>(
                nameof(Content),
                    o => o.Content,
                    (o, v) => o.Content = v);

        public static readonly StyledProperty<IBrush?> SelectionBrushProperty =
            SelectableTextBlock.SelectionBrushProperty.AddOwner<CTextBlock>();

        /// <summary>
        /// Horizontal text alignment.
        /// </summary>
        /// <seealso cref="TextAlignment"/>
        public static readonly StyledProperty<TextAlignment> TextAlignmentProperty =
            AvaloniaProperty.Register<CTextBlock, TextAlignment>(
                nameof(TextAlignment), defaultValue: TextAlignment.Left);

        static CTextBlock()
        {
            ClipToBoundsProperty.OverrideDefaultValue<CTextBlock>(true);

            AffectsRender<CTextBlock>(
                BackgroundProperty,
                TextBlock.ForegroundProperty,
                TextBlock.FontWeightProperty,
                TextBlock.FontSizeProperty,
                TextBlock.FontStyleProperty);
        }

        private double _computedBaseHeight;
        private AvaloniaList<CInline> _content;
        private Size _constraint;
        private Size _measured;
        private readonly List<CGeometry> _metries;
        private readonly List<LineInfo> _lines;
        private readonly List<CInlineUIContainer> _containers;
        private CGeometry? _entered;
        private CGeometry? _pressed;
        private string? _text;
        private bool _measureRequested;

        // Cached natural (unwrapped) width of the content. While the available
        // width stays >= this value (and the text is left-aligned), resizing the
        // control cannot change the wrapping, so the expensive text reflow in
        // UpdateGeometry can be skipped entirely. This is the main optimization
        // that keeps window resizing fast for large documents.
        private double _naturalWidth = double.NaN;
        private bool _isNaturalLayout;

        // Null = not yet computed. Cached result of whether the content
        // contains width-sensitive inlines (images / inline UI controls).
        private bool? _hasWidthSensitiveContent;

        private TextPointer? _beginSelect;
        private List<CGeometry> _intermediates = new();
        private TextPointer? _endSelect;


        public Selection? Selection =>
            _beginSelect is PhysicalTextPointer beginPhysical && _endSelect is PhysicalTextPointer endPhysical ?
                new Selection(beginPhysical.Index, endPhysical.Index) :
                null;

        /// <summary>
        /// The brush of background.
        /// </summary>
        public IBrush? Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        /// <summary>
        /// The brush of characters.
        /// </summary>
        public IBrush? Foreground
        {
            get { return GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        /// <summary>
        /// The font family of characters
        /// </summary>
        public FontFamily FontFamily
        {
            get { return GetValue(FontFamilyProperty); }
            set { SetValue(FontFamilyProperty, value); }
        }

        /// <summary>
        /// The font size of characters
        /// </summary>
        public double FontSize
        {
            get { return GetValue(FontSizeProperty); }
            set { SetValue(FontSizeProperty, value); }
        }

        /// <summary>
        /// The font style of characters
        /// </summary>
        public FontStyle FontStyle
        {
            get { return GetValue(FontStyleProperty); }
            set { SetValue(FontStyleProperty, value); }
        }

        /// <summary>
        /// The font weight of characters
        /// </summary>
        public FontWeight FontWeight
        {
            get { return GetValue(FontWeightProperty); }
            set { SetValue(FontWeightProperty, value); }
        }

        /// <summary>
        /// Use to indicate the mode of text wrapping.
        /// </summary>
        public TextWrapping TextWrapping
        {
            get { return GetValue(TextWrappingProperty); }
            set { SetValue(TextWrappingProperty, value); }
        }

        /// <summary>
        /// Horizontal text alignment.
        /// </summary>
        public TextAlignment TextAlignment
        {
            get { return GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        /// <summary>
        /// Use to indicate the vertical position of text within line.
        /// For example, it is used to align text to the top or to the bottom.
        /// </summary>
        public TextVerticalAlignment TextVerticalAlignment
        {
            get { return GetValue(TextVerticalAlignmentProperty); }
            set { SetValue(TextVerticalAlignmentProperty, value); }
        }

        /// <summary>
        /// Use to indicate the height of each lines. If this value is NaN, the height is calculated by content.
        /// </summary>
        public double LineHeight
        {
            get { return GetValue(LineHeightProperty); }
            set { SetValue(LineHeightProperty, value); }
        }

        /// <summary>
        /// The minimum height of each line as a multiple of the font size.
        /// </summary>
        public double RelativeLineHeight
        {
            get { return GetValue(RelativeLineHeightProperty); }
            set { SetValue(RelativeLineHeightProperty, value); }
        }

        /// <summary>
        /// The brush of a line below the text over the entire width.
        /// </summary>
        public IBrush? RuleBrush
        {
            get { return GetValue(RuleBrushProperty); }
            set { SetValue(RuleBrushProperty, value); }
        }

        /// <summary>
        /// The space between the text and the line below it.
        /// </summary>
        public double RuleSpacing
        {
            get { return GetValue(RuleSpacingProperty); }
            set { SetValue(RuleSpacingProperty, value); }
        }

        /// <summary>
        /// Line to line spacing.
        /// </summary>
        public double LineSpacing
        {
            get { return GetValue(LineSpacingProperty); }
            set { SetValue(LineSpacingProperty, value); }
        }

        /// <summary>
        /// Contents to be displayed.
        /// </summary>
        [Content]
        public AvaloniaList<CInline> Content
        {

            get => _content;
            set
            {
                var olds = _content;

                if (SetAndRaise(ContentProperty, ref _content, value))
                {
                    olds.CollectionChanged -= ContentCollectionChangedd;

                    DetachChildren(olds);
                    AttachChildren(_content);

                    _content.CollectionChanged += ContentCollectionChangedd;
                }
            }
        }

        /// <summary>
        /// Textual presentation of content.
        /// </summary>
        public string Text
        {
            get => _text ??= String.Join("", Content.Select(c => c.AsString()));
        }

        public IBrush? SelectionBrush
        {
            get => GetValue(SelectionBrushProperty);
            set => SetValue(SelectionBrushProperty, value);
        }


        public CTextBlock()
        {
            _content = new AvaloniaList<CInline>();
            _content.CollectionChanged += ContentCollectionChangedd;

            _metries = new List<CGeometry>();
            _lines = new List<LineInfo>();
            _containers = new List<CInlineUIContainer>();

            RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        }

        public CTextBlock(string text) : this()
        {
            _content.Add(new CRun() { Text = text });
        }

        public CTextBlock(params CInline[] inlines) : this((IEnumerable<CInline>)inlines)
        {
        }

        public CTextBlock(IEnumerable<CInline> inlines) : this()
        {
            _content.AddRange(inlines);
        }

        #region pointer event

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);

            if (_entered is not null)
            {
                _entered.OnMouseLeave?.Invoke(this);
                _entered = null;
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);

            Point point = e.GetPosition(this);

            if (_entered is not null)
            {
                var relX = point.X - _entered.Left;
                var relY = point.Y - _entered.Top;

                if (!isEntered(_entered))
                {
                    _entered.OnMouseLeave?.Invoke(this);
                    _entered = null;
                }
                else return;
            }

            foreach (CGeometry metry in _metries)
            {
                if (isEntered(metry))
                {
                    metry.OnMouseEnter?.Invoke(this);
                    _entered = metry;
                    break;
                }
            }

            bool isEntered(CGeometry metry)
            {
                var relX = point.X - metry.Left;
                var relY = point.Y - metry.Top;

                return 0 <= relX && relX <= metry.Width
                    && 0 <= relY && relY <= metry.Height;
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                Point point = e.GetPosition(this);

                foreach (CGeometry metry in _metries)
                {
                    if ((metry.OnMousePressed is not null || metry.OnMouseReleased is not null) && isEntered(metry))
                    {
                        metry.OnMousePressed?.Invoke(this);
                        _pressed = metry;
                        e.Handled = true;
                        return;
                    }
                }

                bool isEntered(CGeometry metry)
                {
                    var relX = point.X - metry.Left;
                    var relY = point.Y - metry.Top;

                    return 0 <= relX && relX <= metry.Width
                        && 0 <= relY && relY <= metry.Height;
                }
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);

            if (_pressed is not null && e.InitialPressMouseButton == MouseButton.Left)
            {
                e.Handled = true;
                _pressed.OnMouseReleased?.Invoke(this);

                Point point = e.GetPosition(this);
                var relX = point.X - _pressed.Left;
                var relY = point.Y - _pressed.Top;

                if (0 <= relX && relX <= _pressed.Width
                    && 0 <= relY && relY <= _pressed.Height)
                {
                    _pressed.OnClick?.Invoke(this);
                }

                _pressed = null;
            }
        }

        #endregion

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            switch (change.Property.Name)
            {
                case nameof(Content):
                case nameof(TextBlock.FontSize):
                case nameof(TextBlock.FontStyle):
                case nameof(TextBlock.FontWeight):
                case nameof(TextWrapping):
                case nameof(Bounds):
                case nameof(TextVerticalAlignment):
                case nameof(LineHeight):
                case nameof(RelativeLineHeight):
                case nameof(LineSpacing):
                case nameof(RuleSpacing):
                    OnMeasureSourceChanged();
                    break;

                case nameof(RuleBrush):
                    // Only the presence of the line changes the size
                    if (change.OldValue is null || change.NewValue is null)
                        OnMeasureSourceChanged();
                    InvalidateVisual();
                    break;

                case nameof(BaseHeightProperty):
                    if (_computedBaseHeight != GetValue(BaseHeightProperty))
                    {
                        _measureRequested = true;
                        InvalidateMeasure();
                        InvalidateArrange();
                    }
                    break;
            }
        }

        public void ObserveBaseHeightOf(CTextBlock target)
        {
            if (target is not null)
                this.Bind(BaseHeightProperty, target.GetBindingObservable(BaseHeightProperty));
        }

        private void ContentCollectionChangedd(object? sender, NotifyCollectionChangedEventArgs e)
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Reset:
                case NotifyCollectionChangedAction.Remove:
                    if (e.OldItems is not null)
                        DetachChildren(e.OldItems.Cast<CInline>());
                    break;

                case NotifyCollectionChangedAction.Replace:
                    if (e.OldItems is not null)
                        DetachChildren(e.OldItems.Cast<CInline>());

                    if (e.NewItems is not null)
                        AttachChildren(e.NewItems.Cast<CInline>());
                    break;

                case NotifyCollectionChangedAction.Add:
                    if (e.NewItems is not null)
                        AttachChildren(e.NewItems.Cast<CInline>());
                    break;
            }
        }

        /// <summary>
        /// Add CInline to LogicalChildren to inherit the value of AvaloniaProperty.
        /// And add Control, which is haved by CInlineUIContainer, to VisualChildren.
        /// </summary>
        private void AttachChildren(IEnumerable<CInline> newItems)
        {
            _hasWidthSensitiveContent = null;
            foreach (CInline item in newItems)
            {
                LogicalChildren.Add(item);
                AttachForVisual(item);
            }

            void AttachForVisual(CInline item)
            {
                if (item is CInlineUIContainer container)
                {
                    var content = container.Content;
                    if (content is null) return;

                    var visparent = content.GetVisualParent();
                    if (visparent is CTextBlock cblock)
                    {
                        cblock.VisualChildren.Remove(content);
                        cblock.LogicalChildren.Remove(content);
                    }
                    else if (visparent is object)
                    {
                        Debug.Print("Control has another parent");
                        return;
                    }

                    VisualChildren.Add(content);
                    LogicalChildren.Add(content);

                    _containers.Add(container);
                }
                else if (item is CSpan span)
                    foreach (var child in span.Content)
                        AttachForVisual(child);
            }
        }

        /// <summary>
        /// Remove CInline to LogicalChildren to inherit the value of AvaloniaProperty.
        /// And remove Control, which is haved by CInlineUIContainer, to VisualChildren.
        /// </summary>
        private void DetachChildren(IEnumerable<CInline> removeItems)
        {
            _hasWidthSensitiveContent = null;
            foreach (CInline item in removeItems)
            {
                LogicalChildren.Remove(item);
                DetachForVisual(item);
            }

            void DetachForVisual(CInline item)
            {
                if (item is CInlineUIContainer container)
                {
                    var content = container.Content;
                    if (content is null) return;

                    VisualChildren.Remove(content);
                    LogicalChildren.Remove(content);

                    _containers.Remove(container);
                }
                else if (item is CSpan span)
                    foreach (var child in span.Content)
                        DetachForVisual(child);
            }
        }

        internal void OnMeasureSourceChanged()
        {
            SetValue(BaseHeightProperty, default);
            _measureRequested = true;
            _naturalWidth = double.NaN;
            _isNaturalLayout = false;
            _hasWidthSensitiveContent = null;
            InvalidateMeasure();
            InvalidateArrange();
        }

        /// <summary>
        /// True when the content contains inlines whose size depends on the
        /// available width (images, inline UI controls). Such content must
        /// always be measured against the real available width, so the
        /// natural-width fast path (which measures with an infinite width)
        /// cannot be used for it. Cached and recomputed when content changes.
        /// </summary>
        private bool HasWidthSensitiveContent
            => _hasWidthSensitiveContent ??= ContainsWidthSensitive(Content);

        private static bool ContainsWidthSensitive(IEnumerable<CInline> inlines)
        {
            if (inlines is null)
                return false;

            foreach (CInline inline in inlines)
            {
                if (inline is CImage or CInlineUIContainer)
                    return true;

                if (inline is CSpan span && ContainsWidthSensitive(span.Content))
                    return true;
            }
            return false;
        }

        private void RepaintRequested()
        {
            InvalidateVisual();
        }

        /// <summary>
        /// Check to see if the arrangement size is different from the size of measuring.
        /// </summary>
        // 配置領域が寸法計算時に与えられた領域より広すぎるもしくは狭すぎないか確認します。
        protected override Size ArrangeOverride(Size finalSize)
        {
            if (_measured.Width > finalSize.Width)
            {
                finalSize = finalSize.WithWidth(Math.Ceiling(_measured.Width));
            }

            if (!AreClose(_constraint.Width, finalSize.Width))
                _measured = LayoutForWidth(new Size(finalSize.Width, Double.PositiveInfinity), force: false);

            // After the layout: aligned lines have no valid position while the width is unlimited
            foreach (var container in _containers)
            {
                var indicator = container.Indicator;
                if (indicator is null) continue;

                indicator.Control.Arrange(new Rect(indicator.Left, indicator.Top, indicator.Width, indicator.Height));
            }

            return finalSize;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            bool force = _measureRequested;
            _measureRequested = false;

            _measured = LayoutForWidth(availableSize, force);

            InvalidateArrange();

            return _measured;
        }

        /// <summary>
        /// Produces the layout for the given available width, reusing the
        /// previously computed geometry whenever the new width cannot affect
        /// wrapping. Returns the measured size.
        /// </summary>
        private Size LayoutForWidth(Size available, bool force)
        {
            if (force)
            {
                _naturalWidth = double.NaN;
                _isNaturalLayout = false;
            }

            // Width-sensitive content (images, inline UI controls) must always
            // be measured against the real available width. The natural-width
            // fast path measures with an infinite width, which would break
            // RelativeWidth / protrusion-fitting and async image loading, so it
            // is not used for such content.
            if (HasWidthSensitiveContent)
            {
                if (force
                    || _measured.Width == 0d
                    || !AreClose(available.Width, _constraint.Width))
                {
                    _constraint = available;
                    _measured = UpdateGeometry(naturalMode: false);
                }
                _isNaturalLayout = false;
                _naturalWidth = double.NaN;
                return _measured;
            }

            var noWrap = TextWrapping == TextWrapping.NoWrap;

            // Learn the natural (unwrapped) width once. It is reused across
            // subsequent measure/arrange passes (e.g. while resizing).
            if (double.IsNaN(_naturalWidth))
            {
                _constraint = available;
                _measured = UpdateGeometry(naturalMode: true);
                _naturalWidth = _measured.Width;
                _isNaturalLayout = true;
            }

            // For left-aligned text the horizontal offset is always 0, so as
            // long as the content fits without wrapping the natural layout is
            // valid regardless of the actual width. This is the fast path that
            // avoids re-running the text formatter while resizing.
            var fitsNaturally =
                TextAlignment == TextAlignment.Left
                && (noWrap || available.Width >= _naturalWidth);

            if (fitsNaturally)
            {
                _constraint = available;
                if (!_isNaturalLayout)
                {
                    _measured = UpdateGeometry(naturalMode: true);
                    _isNaturalLayout = true;
                }
                return _measured;
            }

            // Width hasn't actually changed: keep the existing constrained layout.
            if (!_isNaturalLayout
                && _measured.Width != 0d
                && AreClose(available.Width, _constraint.Width))
            {
                return _measured;
            }

            _constraint = available;
            _measured = UpdateGeometry(naturalMode: false);
            _isNaturalLayout = false;
            return _measured;
        }


        private static bool AreClose(double v1, double v2)
        {
            if (v1 == v2) return true;
            double eps = (Math.Abs(v1) + Math.Abs(v2) + 10.0) * 2.2204460492503131e-016;
            double diff = Math.Abs(v1 - v2);
            return diff < eps;
        }

        private Size UpdateGeometry(bool naturalMode)
        {
            _metries.Clear();
            _lines.Clear();

            double entireWidth = _constraint.Width;
            if (Double.IsInfinity(_constraint.Width) && Bounds.Width != 0)
                entireWidth = Bounds.Width;


            double width = 0;
            double height = 0;

            // measure & split by linebreak
            var reqHeight = GetValue(BaseHeightProperty);
            var entireLineHeight = Double.IsNaN(LineHeight) ? FontSize * RelativeLineHeight : LineHeight;
            {
                LineInfo? now = null;

                double remainWidth = entireWidth;

                var wrap = TextWrapping != TextWrapping.NoWrap && !naturalMode;

                for (var i = 0; i < Content.Count; ++i)
                {
                    CInline inline = Content[i];

                    // keeps e.g. a full stop on the same line as the code or link before it
                    var reserved = wrap && i + 1 < Content.Count ? GetClosingPunctuationWidth(Content[i + 1]) : 0d;

                    IEnumerable<CGeometry> inlineGeometry =
                        inline.Measure(
                            wrap ? Math.Max(0, entireWidth - reserved) : Double.PositiveInfinity,
                            wrap ? Math.Max(0, remainWidth - reserved) : Double.PositiveInfinity);

                    foreach (CGeometry metry in inlineGeometry)
                    {
                        if (now is null)
                        {
                            _lines.Add(now = new LineInfo());
                            if (_lines.Count == 1)
                                now.RequestBaseHeight = reqHeight;
                        }

                        if (now.Add(metry))
                        {
                            if (!Double.IsNaN(entireLineHeight))
                                now.OverwriteHeight(entireLineHeight);

                            width = Math.Max(width, now.Width);
                            height += now.Height;

                            now = null;
                            remainWidth = entireWidth;
                        }
                        else remainWidth -= metry.Width;
                    }
                }

                if (now is not null)
                {
                    if (!Double.IsNaN(entireLineHeight))
                        now.OverwriteHeight(entireLineHeight);

                    width = Math.Max(width, now.Width);
                    height += now.Height;
                }
            }

            if (_lines.Count > 0)
            {
                _computedBaseHeight = _lines[0].BaseHeight;
                SetValue(BaseHeightProperty, _lines[0].BaseHeight);
            }

            var lineSpc = LineSpacing;
            height += lineSpc * (_lines.Count - 1);

            if (RuleBrush is not null)
                height += RuleSpacing + RuleThickness;

            // set position
            {
                var topOffset = 0d;
                var leftOffset = 0d;

                foreach (LineInfo lineInf in _lines)
                {
                    lineInf.Top = topOffset;

                    switch (TextAlignment)
                    {
                        case TextAlignment.Left:
                            leftOffset = 0d;
                            break;
                        case TextAlignment.Center:
                            leftOffset = (entireWidth - lineInf.Width) / 2;
                            break;
                        case TextAlignment.Right:
                            leftOffset = entireWidth - lineInf.Width;
                            break;
                    }

                    foreach (CGeometry metry in lineInf.Metries)
                    {
                        metry.Left = leftOffset;
                        switch (metry.TextVerticalAlignment)
                        {
                            case TextVerticalAlignment.Top:
                                metry.Top = topOffset;
                                break;
                            case TextVerticalAlignment.Center:
                                metry.Top = topOffset + (lineInf.Height - metry.Height) / 2;
                                break;
                            case TextVerticalAlignment.Bottom:
                                metry.Top = topOffset + lineInf.Height - metry.Height;
                                break;
                            case TextVerticalAlignment.Base:
                                metry.Top = topOffset + lineInf.BaseHeight - metry.BaseHeight;
                                break;
                        }

                        leftOffset += metry.Width;

                        _metries.Add(metry);
                        metry.Arranged();
                    }

                    topOffset += lineInf.Height + lineSpc;
                }
            }

            foreach (CGeometry metry in _metries) metry.RepaintRequested += RepaintRequested;

            if (_beginSelect is PhysicalTextPointer beginPhysical && _endSelect is PhysicalTextPointer endPhysical)
            {
                Select(beginPhysical.Index, endPhysical.Index);
            }

            return new Size(width, height);
        }

        private const double RuleThickness = 1;

        private double GetClosingPunctuationWidth(CInline inline)
        {
            if (inline is not CRun { Text: { Length: > 0 } text })
                return 0;

            var count = 0;
            while (count < text.Length && ".,;:!?)]}\"'\u201D\u2019\u2026".IndexOf(text[count]) >= 0)
                ++count;

            // Longer sequences are no punctuation, and the width does not have to be exact
            return count is > 0 and <= 3 ? count * FontSize * 0.4 : 0;
        }

        public override void Render(DrawingContext context)
        {
            if (Background is not null)
            {
                context.FillRectangle(Background, new Rect(0, 0, Bounds.Width, Bounds.Height));
            }

            if (RuleBrush is not null)
            {
                context.FillRectangle(RuleBrush, new Rect(0, Bounds.Height - RuleThickness, Bounds.Width, RuleThickness));
            }

            IBrush select = SelectionBrush ?? Brushes.Cyan;
            List<Rect>? fillAfter = null;

            var bgnPhysical = _beginSelect as PhysicalTextPointer;
            var endPhysical = _endSelect as PhysicalTextPointer;
            if (bgnPhysical is not null && endPhysical is not null)
            {
                fillAfter = new List<Rect>();

                if (bgnPhysical > endPhysical)
                {
                    var inter = bgnPhysical;
                    bgnPhysical = endPhysical;
                    endPhysical = inter;
                }


                if (ReferenceEquals(bgnPhysical.Geometry, endPhysical.Geometry))
                {
                    var rct = new Rect(
                        bgnPhysical.Geometry.Left + bgnPhysical.Distance,
                        bgnPhysical.Geometry.Top,
                        endPhysical.Distance - bgnPhysical.Distance,
                        bgnPhysical.Geometry.Height);

                    TryRender(bgnPhysical.Geometry, rct);
                }
                else
                {
                    TryRender(bgnPhysical.Geometry, new Rect(bgnPhysical.Geometry.Left + bgnPhysical.Distance, bgnPhysical.Geometry.Top, bgnPhysical.Geometry.Width - bgnPhysical.Distance, bgnPhysical.Geometry.Height));

                    foreach (var inter in _intermediates)
                    {
                        TryRender(inter, new Rect(inter.Left, inter.Top, inter.Width, inter.Height));
                    }

                    TryRender(endPhysical.Geometry, new Rect(endPhysical.Geometry.Left, endPhysical.Geometry.Top, endPhysical.Distance, endPhysical.Geometry.Height));
                }

                void TryRender(CGeometry metry, Rect rct)
                {
                    if (metry is TextGeometry)
                    {
                        context.FillRectangle(select, rct);
                    }
                    else
                    {
                        fillAfter.Add(rct);
                    }
                }
            }

            foreach (var metry in _metries)
            {
                metry.Render(context);
            }

            if (fillAfter is not null)
            {
                if (select is ISolidColorBrush colorBrush)
                {
                    var selectFill = new SolidColorBrush(colorBrush.Color, .5);
                    foreach (var fillRct in fillAfter)
                    {
                        context.FillRectangle(selectFill, fillRct);
                    }
                }
                else
                {
                    foreach (var fillRct in fillAfter)
                    {
                        var pen = new Pen(select, 2);
                        var rct = new Rect(fillRct.Left - 1, fillRct.Top - 1, fillRct.Width + 2, fillRct.Height + 2);
                        context.DrawRectangle(pen, rct);
                    }
                }
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new CTextBlockAutomationPeer(this);
        }

        public void Select(int begin, int end)
        {
            int beginBack = begin;
            int endBack = end;

            TextPointer beginPointer = LogicalTextPointer.Home;
            TextPointer endPointer = LogicalTextPointer.End;
            for (var i = 0; i < _metries.Count; ++i)
            {
                var metry = _metries[i];
                var caretLength = metry.CaretLength;

                if (begin < caretLength || (i == _metries.Count - 1 && begin == caretLength))
                {
                    beginPointer = metry.CalcuatePointerFrom(begin).Wrap(this, beginBack - begin);
                    begin = Int32.MaxValue;
                }
                else begin -= caretLength;

                if (end < caretLength || (i == _metries.Count - 1 && end == caretLength))
                {
                    endPointer = metry.CalcuatePointerFrom(end).Wrap(this, endBack - end);
                    if (endPointer is PhysicalTextPointer endPhysical && endBack != endPhysical.Index)
                        throw new Exception();
                    end = Int32.MaxValue;
                }
                else end -= caretLength;
            }

            ComplementIntermediate(beginPointer, endPointer);
            InvalidateVisual();
        }

        public void Select(TextPointer begin, TextPointer end)
        {
            ComplementIntermediate(begin, end);
            InvalidateVisual();
        }

        private void ComplementIntermediate(TextPointer beginPointer, TextPointer endPointer)
        {
            bool bgn = false;
            bool end = false;

            _beginSelect = beginPointer;
            _endSelect = endPointer;
            _intermediates.Clear();

            var beginPhysical = _beginSelect as PhysicalTextPointer;
            var endPhysical = _endSelect as PhysicalTextPointer;

            if (beginPhysical is null || endPhysical is null)
                return;

            foreach (var metry in _metries)
            {
                bool hitB = false;
                bool hitE = false;
                bgn |= (hitB = ReferenceEquals(metry, beginPhysical.Geometry));
                end |= (hitE = ReferenceEquals(metry, endPhysical.Geometry));

                if (bgn && end) break;

                if (hitB | hitE) continue;

                if (bgn | end)
                {
                    _intermediates.Add(metry);
                }
            }
        }


        public void ClearSelection()
        {
            _beginSelect = null;
            _endSelect = null;
            _intermediates.Clear();
            InvalidateVisual();
        }

        public TextPointer CalcuatePointerFrom(double x, double y)
        {
            if (y < 0)
            {
                return GetBegin();
            }

            int indexAdd = 0;
            foreach (var line in _lines)
            {
                if (y <= line.Top + line.Height)
                {
                    foreach (var target in line.Metries)
                    {
                        if (x <= target.Left + target.Width)
                        {
                            return target.CalcuatePointerFrom(x, y)
                                         .Wrap(this, indexAdd);
                        }
                        else
                        {
                            indexAdd += target.CaretLength;
                        }
                    }
                }
                else
                {
                    indexAdd += line.Metries.Sum(t => t.CaretLength);
                }
            }

            return GetEnd();
        }

        public TextPointer CalcuatePointerFrom(int index)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));

            foreach (var metry in _metries)
            {
                var caretLength = metry.CaretLength;

                if (index < caretLength)
                {
                    return metry.CalcuatePointerFrom(index);
                }
                else index -= caretLength;
            }

            throw new ArgumentOutOfRangeException(nameof(index));
        }

        public TextPointer GetBegin()
        {
            if (_metries.Count != 0)
            {
                return _metries[0].GetBegin().Wrap(this, 0);
            }
            else
            {
                return LogicalTextPointer.Home;
            }
        }

        public TextPointer GetEnd()
        {
            if (_metries.Count != 0)
            {
                var pointer = _metries[_metries.Count - 1].GetEnd();

                int indexAdd = _metries.Take(_metries.Count - 1).Sum(t => t.CaretLength);
                return pointer.Wrap(this, indexAdd);
            }
            else
            {
                return LogicalTextPointer.End;
            }
        }

        public string GetSelectedText()
        {
            var bgnPhysical = _beginSelect as PhysicalTextPointer;
            var endPhysical = _endSelect as PhysicalTextPointer;

            if (bgnPhysical is null || endPhysical is null)
            {
                return string.Empty;
            }

            if (bgnPhysical > endPhysical)
            {
                var inter = bgnPhysical;
                bgnPhysical = endPhysical;
                endPhysical = inter;
            }

            if (ReferenceEquals(bgnPhysical.Geometry, endPhysical.Geometry))
            {
                if (bgnPhysical.Geometry is TextLineGeometry tlg)
                {
                    return tlg.Text.Substring(bgnPhysical.InternalIndex, endPhysical.InternalIndex - bgnPhysical.InternalIndex);
                }
                else return "";
            }
            else
            {
                var buffer = new StringBuilder();

                if (bgnPhysical.Geometry is TextLineGeometry btlg)
                    buffer.Append(btlg.Text.Substring(bgnPhysical.InternalIndex));

                foreach (var inter in _intermediates)
                {
                    if (inter is TextLineGeometry itlg)
                        buffer.Append(itlg.ToString());
                }

                if (endPhysical.Geometry is TextLineGeometry etlg)
                    buffer.Append(etlg.Text.Substring(etlg.Line.FirstTextSourceIndex, endPhysical.InternalIndex - etlg.Line.FirstTextSourceIndex));

                return buffer.ToString();
            }
        }
    }




    public class Selection
    {
        public int From { get; }
        public int To { get; }
        public Selection(int f, int t)
        {
            From = f;
            To = t;
        }
    }

    class LineInfo
    {
        public List<CGeometry> Metries = new();

        public double RequestBaseHeight;
        private double BaseHeight1;
        private double BaseHeight2;

        private double _height;
        private double _dheightTop;
        private double _dheightBtm;

        public double Top { get; internal set; }
        public double Width { private set; get; }
        public double Height => Math.Max(_height, _dheightTop + _dheightBtm);
        public double BaseHeight => Math.Max(RequestBaseHeight, (BaseHeight1 != 0 ? BaseHeight1 : BaseHeight2) + _leading);

        // the space above the text if the line is higher than its content
        private double _leading;

        public bool Add(CGeometry metry)
        {
            Metries.Add(metry);

            Width += metry.Width;

            switch (metry.TextVerticalAlignment)
            {
                case TextVerticalAlignment.Base:
                    Max(ref BaseHeight1, metry.BaseHeight);
                    Max(ref _dheightTop, metry.BaseHeight);
                    Max(ref _dheightBtm, metry.Height - metry.BaseHeight);
                    break;

                case TextVerticalAlignment.Top:
                    Max(ref BaseHeight1, metry.BaseHeight);
                    Max(ref _height, metry.Height);
                    break;

                case TextVerticalAlignment.Center:
                    Max(ref BaseHeight1, metry.Height / 2);
                    Max(ref _height, metry.Height);
                    break;

                case TextVerticalAlignment.Bottom:
                    Max(ref BaseHeight2, metry.BaseHeight);
                    Max(ref _height, metry.Height);
                    break;

                default:
                    Throw("sorry library manager forget to modify.");
                    break;
            }

            return metry.LineBreak;
        }

        /// <summary>
        /// Makes the line at least as high as specified. The text stays in the middle, higher content like images
        /// is not cut off.
        /// </summary>
        public void OverwriteHeight(double height)
        {
            var natural = Height;
            if (height <= natural)
                return;

            _leading = (height - natural) / 2;
            _height = height;
        }

        private static void Max(ref double v1, double v2) => v1 = Math.Max(v1, v2);
        private static void Throw(string msg) => throw new InvalidOperationException(msg);
    }
}

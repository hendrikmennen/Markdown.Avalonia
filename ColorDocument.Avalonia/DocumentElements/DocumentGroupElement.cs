using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using ColorTextBlock.Avalonia;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColorDocument.Avalonia.DocumentElements
{
    /// <summary>
    /// The document element for stacking child elements vertically.
    /// </summary>
    public class DocumentGroupElement : DocumentElement
    {
        private readonly Lazy<Control> _stack;
        private readonly EnumerableEx<DocumentElement> _children;
        private SelectionList? _prevSelection;
        private bool _virtualize;
        private double _virtualizationCacheLength = 2;
        private ProgressiveStackPanel? _virtualizingPanel;

        public override Control Control => _stack.Value;
        public override IEnumerable<DocumentElement> Children => _children;

        /// <summary>
        /// When set, the child blocks are hosted in a virtualizing panel so
        /// only the visible blocks are laid out. Must be set before <see cref="Control"/>
        /// is first accessed.
        /// </summary>
        public bool Virtualize
        {
            get => _virtualize;
            set
            {
                if (_stack.IsValueCreated)
                    throw new InvalidOperationException(
                        $"{nameof(Virtualize)} must be set before {nameof(Control)} is accessed.");
                _virtualize = value;
            }
        }

        /// <summary>
        /// Gets or sets the number of additional viewport lengths realized above
        /// and below the visible area. A larger buffer makes scrolling documents
        /// with differently-sized blocks smoother at the cost of realizing more
        /// controls. The default is 2.
        /// </summary>
        public double VirtualizationCacheLength
        {
            get => _virtualizationCacheLength;
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));

                _virtualizationCacheLength = value;
                if (_virtualizingPanel is not null)
                    _virtualizingPanel.CacheLength = value;
            }
        }

        /// <summary>
        /// The height assumed for blocks that were not laid out yet while <see cref="Virtualize"/> is enabled.
        /// Must be set before <see cref="Control"/> is first accessed.
        /// </summary>
        public double? EstimatedBlockHeight { get; set; }

        /// <summary>
        /// The average height of the blocks that were laid out while <see cref="Virtualize"/> is enabled.
        /// </summary>
        public double? AverageBlockHeight => _virtualizingPanel?.AverageBlockHeight;

        public DocumentGroupElement(IEnumerable<DocumentElement> children)
            : this(children, false)
        {
        }

        public DocumentGroupElement(IEnumerable<DocumentElement> children, bool virtualize)
        {
            _virtualize = virtualize;
            _stack = new Lazy<Control>(Create);
            _children = children.ToEnumerable();
        }

        private Control Create()
        {
            if (_virtualize)
                return CreateVirtualized();

            var panel = new StackPanel();
            panel.Orientation = Orientation.Vertical;
            ApplyEffects(panel);

            foreach (var child in _children)
            {
                var childControl = child.Control;
                panel.Children.Add(childControl);
                ApplyChildAlignment(childControl);
            }

            return panel;
        }

        private Control CreateVirtualized()
        {
            // Only the realized (visible) block controls are measured/arranged,
            // which keeps layout cheap during scrolling and window resizing for
            // very large documents. Note: text selection and header tracking can
            // only see realized blocks while virtualization is enabled.
            //
            // Each DocumentElement is mapped to its own (stable, lazily-built)
            // Control via the item template. Recycling is disabled so a realized
            // container is never reused for a different element.
            var items = new ItemsControl
            {
                ItemsPanel = new FuncTemplate<Panel?>(() =>
                    _virtualizingPanel = new ProgressiveStackPanel
                    {
                        CacheLength = _virtualizationCacheLength,
                        EstimatedBlockHeight = EstimatedBlockHeight,
                    }),
                ItemsSource = _children.ToList(),
                ItemTemplate = new FuncDataTemplate<DocumentElement>(
                    (element, _) =>
                    {
                        if (element is null)
                            return null;

                        var childControl = element.Control;
                        ApplyChildAlignment(childControl);
                        return childControl;
                    },
                    supportsRecycling: false),
            };
            ApplyEffects(items);

            return items;
        }

        private void ApplyChildAlignment(Control childControl)
        {
            if (!HorizontalAlignment.HasValue)
                return;

            switch (childControl)
            {
                case TextBlock tb:
                    tb.TextAlignment = Map(HorizontalAlignment.Value);
                    break;
                case CTextBlock ctb:
                    ctb.TextAlignment = Map(HorizontalAlignment.Value);
                    break;
                default:
                    childControl.HorizontalAlignment = HorizontalAlignment.Value;
                    break;
            }

            static TextAlignment Map(HorizontalAlignment ha) => ha switch
            {
                global::Avalonia.Layout.HorizontalAlignment.Left => TextAlignment.Left,
                global::Avalonia.Layout.HorizontalAlignment.Center => TextAlignment.Center,
                global::Avalonia.Layout.HorizontalAlignment.Right => TextAlignment.Right,
                _ => TextAlignment.Left,
            };
        }

        public override void Select(Point from, Point to)
        {
            var selection = SelectionUtil.SelectVertical(Control, _children, from, to);

            if (_prevSelection is not null)
            {
                foreach (var prev in _prevSelection)
                {
                    if (!selection.Any(current => ReferenceEquals(current, prev)))
                    {
                        prev.UnSelect();
                    }
                }
            }

            _prevSelection = selection;
        }

        public override void UnSelect()
        {
            foreach (var child in _children)
                child.UnSelect();
        }

        public override void ConstructSelectedText(StringBuilder builder)
        {
            if (_prevSelection is null)
                return;

            var preLen = builder.Length;

            foreach (var element in _prevSelection)
            {
                element.ConstructSelectedText(builder);

                if (preLen == builder.Length)
                    continue;

                if (builder[builder.Length - 1] != '\n')
                    builder.Append('\n');
            }
        }
    }
}

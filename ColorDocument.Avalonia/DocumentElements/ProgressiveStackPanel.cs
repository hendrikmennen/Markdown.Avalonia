using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;

namespace ColorDocument.Avalonia.DocumentElements
{
    /// <summary>
    /// Stacks blocks of very different heights. The ones around the visible area are laid out immediately and the others
    /// in small steps while the application is idle.
    /// <para>
    /// VirtualizingStackPanel estimates the height of the document from the visible blocks. The estimate changes with
    /// every image or code block that scrolls into view, so the thumb of the scroll bar changes its size and slips away
    /// from the pointer. Here the height is exact as soon as every block was measured once.
    /// </para>
    /// </summary>
    internal sealed class ProgressiveStackPanel : VirtualizingPanel
    {
        private const double InitialEstimate = 32;
        private static readonly TimeSpan IdleDelay = TimeSpan.FromMilliseconds(150);
        private static readonly TimeSpan StepDuration = TimeSpan.FromMilliseconds(8);

        private readonly List<Block> _blocks = new();
        private readonly DispatcherTimer _idleTimer;
        private IScrollAnchorProvider? _anchorProvider;
        private Rect _viewport;
        private double _width = double.NaN;
        private double _cacheLength = 2;
        private double _estimate = InitialEstimate;
        private (double Top, double Bottom) _laidOut;

        public ProgressiveStackPanel()
        {
            _idleTimer = new DispatcherTimer(DispatcherPriority.Background);
            _idleTimer.Tick += (_, _) => MeasureNextBlocks();
            EffectiveViewportChanged += OnEffectiveViewportChanged;
        }

        /// <summary>
        /// The number of viewports above and below the visible area that are laid out immediately.
        /// </summary>
        public double CacheLength
        {
            get => _cacheLength;
            set
            {
                _cacheLength = value;
                InvalidateMeasure();
            }
        }

        /// <summary>
        /// The height assumed for blocks that are not measured yet, e.g. the average of the previous version of the document.
        /// </summary>
        public double? EstimatedBlockHeight { get; set; }

        /// <summary>
        /// The average height of the measured blocks.
        /// </summary>
        public double? AverageBlockHeight
        {
            get
            {
                var sum = 0d;
                var count = 0;
                foreach (var block in _blocks)
                {
                    if (block.Container is null || !block.IsPlaced) continue;
                    sum += block.Container.DesiredSize.Height;
                    ++count;
                }

                return count > 0 ? sum / count : null;
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            while (_blocks.Count < Items.Count) _blocks.Add(new Block());

            _width = availableSize.Width;

            // Blocks above the visible area would move if the estimate changed later on
            if (EstimatedBlockHeight is { } expected)
                _estimate = expected;
            else if (_viewport.Top <= 0 && AverageBlockHeight is { } average)
                _estimate = average;

            var buffer = _viewport.Height * CacheLength;
            var start = _viewport.Top - buffer;
            var end = _viewport.Bottom + buffer;
            var top = 0d;
            var width = 0d;
            var isComplete = true;

            for (var i = 0; i < _blocks.Count; ++i)
            {
                var block = _blocks[i];
                var height = block.GetHeight(_estimate);

                if (top <= end && top + height >= start)
                {
                    Measure(i);
                    block.IsPlaced = true;
                    height = block.GetHeight(_estimate);
                }

                isComplete &= block.IsMeasuredFor(_width);
                if (block.Container is not null && block.IsMeasuredFor(_width))
                    width = Math.Max(width, block.Container.DesiredSize.Width);

                top += height;
            }

            _laidOut = (start, end);

            if (isComplete)
                _idleTimer.Stop();
            else if (!_idleTimer.IsEnabled)
                StartTimer(IdleDelay);

            return new Size(width, top);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var top = 0d;

            foreach (var block in _blocks)
            {
                var height = block.GetHeight(_estimate);

                if (block.IsPlaced && block.Container is { } container)
                {
                    // Blocks out of sight that were measured for another width keep it, a new layout would be expensive
                    var isCurrent = block.IsMeasuredFor(_width);
                    container.Arrange(new Rect(0, top, isCurrent ? finalSize.Width : container.Bounds.Width, height));

                    if (top < _viewport.Bottom && top + height > _viewport.Top)
                        _anchorProvider?.RegisterAnchorCandidate(container);
                    else
                        _anchorProvider?.UnregisterAnchorCandidate(container);
                }

                top += height;
            }

            return new Size(finalSize.Width, Math.Max(top, finalSize.Height));
        }

        private Control Measure(int index)
        {
            var block = _blocks[index];
            var container = block.Container ??= CreateContainer(index);
            container.Measure(new Size(_width, double.PositiveInfinity));
            block.MeasuredWidth = _width;
            return container;
        }

        private Control CreateContainer(int index)
        {
            var generator = ItemContainerGenerator!;
            var item = Items[index];
            var container = generator.NeedsContainer(item, index, out var recycleKey)
                ? generator.CreateContainer(item, index, recycleKey)
                : (Control)item!;

            generator.PrepareItemContainer(container, item, index);
            AddInternalChild(container);
            generator.ItemContainerPrepared(container, item, index);
            return container;
        }

        private void MeasureNextBlocks()
        {
            _idleTimer.Stop();
            if (double.IsNaN(_width) || !this.IsAttachedToVisualTree()) return;

            // The first step comes after the delay, so typing and resizing are not slowed down
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < _blocks.Count; ++i)
            {
                if (_blocks[i].IsMeasuredFor(_width)) continue;

                if (watch.Elapsed >= StepDuration)
                {
                    StartTimer(TimeSpan.FromMilliseconds(1));
                    return;
                }

                Measure(i);
            }

            // Only now, so the scroll bar changes once instead of with every step
            foreach (var block in _blocks)
                block.IsPlaced = true;
            InvalidateMeasure();
        }

        private void StartTimer(TimeSpan delay)
        {
            _idleTimer.Interval = delay;
            _idleTimer.Start();
        }

        private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
        {
            var width = _viewport.Width;
            _viewport = e.EffectiveViewport.Intersect(new Rect(0, 0, double.PositiveInfinity, double.PositiveInfinity));

            var isCovered = _viewport.Top >= _laidOut.Top && _viewport.Bottom <= _laidOut.Bottom;
            if (!isCovered || width != _viewport.Width)
                InvalidateMeasure();
            else
                InvalidateArrange();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _anchorProvider = this.FindAncestorOfType<IScrollAnchorProvider>();
            InvalidateMeasure();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _idleTimer.Stop();
            foreach (var block in _blocks)
                if (block.Container is not null)
                    _anchorProvider?.UnregisterAnchorCandidate(block.Container);
            _anchorProvider = null;
        }

        protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e)
        {
            base.OnItemsChanged(items, e);

            // The blocks of a document don't change, a new document has a new panel
            foreach (var block in _blocks)
            {
                if (block.Container is null) continue;
                _anchorProvider?.UnregisterAnchorCandidate(block.Container);
                RemoveInternalChild(block.Container);
                ItemContainerGenerator?.ClearItemContainer(block.Container);
            }

            _blocks.Clear();
            InvalidateMeasure();
        }

        protected override Control? ScrollIntoView(int index)
        {
            if (index < 0 || index >= _blocks.Count || double.IsNaN(_width)) return null;

            var container = Measure(index);
            _blocks[index].IsPlaced = true;
            InvalidateMeasure();
            UpdateLayout();
            container.BringIntoView();
            UpdateLayout();
            return container;
        }

        protected override Control? ContainerFromIndex(int index)
            => index >= 0 && index < _blocks.Count ? _blocks[index].Container : null;

        protected override int IndexFromContainer(Control container)
            => _blocks.FindIndex(b => ReferenceEquals(b.Container, container));

        protected override IEnumerable<Control> GetRealizedContainers()
            => _blocks.Where(b => b.Container is not null).Select(b => b.Container!);

        protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
        {
            var index = from is Control control ? IndexFromContainer(control) : -1;
            index = direction switch
            {
                NavigationDirection.First => 0,
                NavigationDirection.Last => _blocks.Count - 1,
                NavigationDirection.Next or NavigationDirection.Down => index + 1,
                NavigationDirection.Previous or NavigationDirection.Up => index - 1,
                _ => index
            };

            return ScrollIntoView(index);
        }

        private sealed class Block
        {
            public Control? Container;
            public double MeasuredWidth = double.NaN;

            /// <summary>False while the height is only known, but not used yet.</summary>
            public bool IsPlaced;

            public bool IsMeasuredFor(double width) => MeasuredWidth.Equals(width);

            // The desired size of the container is up to date even if e.g. an image finished loading
            public double GetHeight(double estimate) => IsPlaced && Container is not null ? Container.DesiredSize.Height : estimate;
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using ColorDocument.Avalonia;
using System;
using System.Collections.Generic;
using System.Text;

namespace ColorDocument.Avalonia.DocumentElements
{
    /// <summary>
    /// The top document element.
    /// </summary>
    public class DocumentRootElement : DocumentElement
    {
        private readonly DocumentGroupElement _stack;

        public override Control Control => _stack.Control;
        public override IEnumerable<DocumentElement> Children => _stack.Children;

        /// <summary>
        /// When set, the document blocks are hosted in a virtualizing panel so
        /// only the visible blocks are laid out. Must be set before <see cref="Control"/>
        /// is first accessed.
        /// </summary>
        public bool Virtualize
        {
            get => _stack.Virtualize;
            set => _stack.Virtualize = value;
        }

        /// <summary>
        /// Gets or sets the number of additional viewport lengths realized above
        /// and below the visible area while <see cref="Virtualize"/> is enabled. The default is 2.
        /// </summary>
        public double VirtualizationCacheLength
        {
            get => _stack.VirtualizationCacheLength;
            set => _stack.VirtualizationCacheLength = value;
        }

        public DocumentRootElement(IEnumerable<DocumentElement> child)
            : this(child, false)
        {
        }

        /// <inheritdoc cref="DocumentGroupElement.EstimatedBlockHeight"/>
        public double? EstimatedBlockHeight
        {
            get => _stack.EstimatedBlockHeight;
            set => _stack.EstimatedBlockHeight = value;
        }

        /// <inheritdoc cref="DocumentGroupElement.AverageBlockHeight"/>
        public double? AverageBlockHeight => _stack.AverageBlockHeight;

        public DocumentRootElement(IEnumerable<DocumentElement> child, bool virtualize)
        {
            _stack = new DocumentGroupElement(child, virtualize);
        }

        protected override void OnClassAdded(string className)
            =>_stack.Classes.Add(className);

        protected override void OnHorizontalAlignmentChanged(HorizontalAlignment alignment)
            =>_stack.HorizontalAlignment = alignment;   

        public override void Select(Point from, Point to)
        {
            _stack.Select(from, to);
        }

        public override void UnSelect()
        {
            _stack.UnSelect();
        }

        public override void ConstructSelectedText(StringBuilder builder)
        {
            _stack.ConstructSelectedText(builder);
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ColorTextBlock.Avalonia;

namespace ColorDocument.Avalonia.DocumentElements
{
    /// <summary>
    /// The document element for expression of blockquote.
    /// </summary>
    // 引用を表現するためのドキュメント要素
    public class BlockquoteElement : DocumentElement
    {
        private readonly BorderedDocumentGroupElement _wrapped;

        public override Control Control => _wrapped.Control;
        public override IEnumerable<DocumentElement> Children => _wrapped.Children;

        public BlockquoteElement(IEnumerable<DocumentElement> child)
        {
            _wrapped = new BorderedDocumentGroupElement(child);
            Classes.Add(ClassNames.BlockquoteClass);
        }

        /// <summary>
        /// Creates an alert like "&gt; [!NOTE]" of GitHub.
        /// </summary>
        /// <param name="child">The content without the title.</param>
        /// <param name="alertType">The type in the notation of the title, e.g. Note.</param>
        public BlockquoteElement(IEnumerable<DocumentElement> child, string alertType)
            : this(new[] { CreateTitle(alertType) }.Concat(child))
        {
            Classes.Add(ClassNames.AlertClass);
            Classes.Add(ClassNames.AlertClass + alertType);
        }

        private static DocumentElement CreateTitle(string alertType)
        {
            // The style of the type sets the geometry
            var icon = new PathIcon();
            icon.Classes.Add(ClassNames.AlertIconClass);

            return new CTextBlockElement(
                new CInline[]
                {
                    new CInlineUIContainer(icon) { TextVerticalAlignment = TextVerticalAlignment.Center },
                    new CRun { Text = alertType }
                },
                ClassNames.AlertTitleClass);
        }

        protected override void OnClassAdded(string className)
            => _wrapped.Classes.Add(className);

        protected override void OnHorizontalAlignmentChanged(HorizontalAlignment alignment)
            => _wrapped.HorizontalAlignment = alignment;

        public override void Select(Point from, Point to)
        {
            _wrapped.Select(from, to);
        }

        public override void UnSelect()
        {
            _wrapped.UnSelect();
        }

        public override void ConstructSelectedText(StringBuilder builder)
        {
            _wrapped.ConstructSelectedText(builder);
        }
    }
}

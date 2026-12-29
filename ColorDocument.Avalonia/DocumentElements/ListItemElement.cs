using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using ColorDocument.Avalonia;
using System;
using System.Collections.Generic;
using System.Text;

namespace ColorDocument.Avalonia.DocumentElements
{
    public class ListItemElement : DocumentElement
    {
        private readonly DocumentGroupElement _stack;

        internal string MarkerText { get; set; } = string.Empty;

        public override Control Control => _stack.Control;
        public override IEnumerable<DocumentElement> Children => _stack.Children;

        /// <summary>
        /// Whether the task is done, null if the item is not a task.
        /// </summary>
        public bool? IsChecked { get; }

        public ListItemElement(IEnumerable<DocumentElement> contents) : this(contents, null)
        {
        }

        public ListItemElement(IEnumerable<DocumentElement> contents, bool? isChecked)
        {
            _stack = new DocumentGroupElement(contents);
            _stack.Classes.Add(ClassNames.ListItemClass);
            IsChecked = isChecked;
        }

        protected override void OnClassAdded(string className)
            => _stack.Classes.Add(className);

        protected override void OnHorizontalAlignmentChanged(HorizontalAlignment alignment)
            => _stack.HorizontalAlignment = alignment;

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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ColorTextBlock.Avalonia;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColorDocument.Avalonia.DocumentElements
{
    public class ListBlockElement : DocumentElement
    {
        private readonly TextMarkerStyle _marker;
        private readonly int _orderedListStart;
        private Lazy<Grid> _control;
        private EnumerableEx<ListItemElement> _items;
        private SelectionList? _prevSelection;

        public override Control Control => _control.Value;
        public override IEnumerable<DocumentElement> Children => _items;

        public ListBlockElement(TextMarkerStyle marker, IEnumerable<ListItemElement> items, int orderedListStart = 1)
        {
            _marker = marker;
            _orderedListStart = orderedListStart;
            _control = new Lazy<Grid>(() => CreateList(GetMarker()));
            _items = items.ToEnumerable();
            IncrementDepth(_items);
        }

        /// <summary>
        /// Creates a bullet list whose marker depends on the nesting level.
        /// </summary>
        public static ListBlockElement CreateBulletList(IEnumerable<ListItemElement> items)
        {
            var list = new ListBlockElement(TextMarkerStyle.Disc, items) { _markerByDepth = true };
            return list;
        }

        // The number of lists around this one. Lists are created from the inside out, so each list tells the ones in it.
        private int _depth;
        private bool _markerByDepth;

        private static void IncrementDepth(IEnumerable<DocumentElement> elements)
        {
            foreach (var element in elements)
            {
                if (element is ListBlockElement list)
                    ++list._depth;

                IncrementDepth(element.Children);
            }
        }

        public override void Select(Point from, Point to)
        {
            var selection = SelectionUtil.SelectVertical(Control, _items, from, to);

            if (_prevSelection is not null)
            {
                foreach (var ps in _prevSelection)
                {
                    if (!selection.Any(cs => ReferenceEquals(cs, ps)))
                    {
                        ps.UnSelect();
                    }
                }
            }

            _prevSelection = selection;
        }

        public override void UnSelect()
        {
            foreach (var c in _items)
                c.UnSelect();
        }

        private TextMarkerStyle GetMarker()
        {
            if (!_markerByDepth)
                return _marker;

            return _depth switch
            {
                0 => TextMarkerStyle.Disc,
                1 => TextMarkerStyle.Circle,
                _ => TextMarkerStyle.Box
            };
        }

        private static CTextBlock CreateMarker(ListItemElement item, string text)
        {
            if (item.IsChecked is not { } isChecked)
                return new CTextBlock(text);

            var box = new Border();
            box.Classes.Add(ClassNames.TaskMarkerClass);
            if (isChecked)
            {
                box.Classes.Add(ClassNames.TaskMarkerCheckedClass);
                box.Child = new PathIcon { Data = Geometry.Parse("M6.2 11.6 2.6 8l1.1-1.1 2.5 2.5 6.1-6.1 1.1 1.1z") };
            }

            return new CTextBlock(new CInlineUIContainer(box)
            {
                TextVerticalAlignment = TextVerticalAlignment.Center
            });
        }

        private Grid CreateList(TextMarkerStyle marker)
        {
            var grid = new Grid();
            grid.Classes.Add(ClassNames.ListClass);
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            int index = 0;
            foreach (var item in _items)
            {
                // the small circle has the size of the disc
                var markerText = _markerByDepth && marker == TextMarkerStyle.Circle ?
                    "\u25e6" :
                    marker.CreateMakerText(index + _orderedListStart);
                var markerTxt = CreateMarker(item, markerText);
                var itemCtrl = item.Control;

                item.MarkerText = item.IsChecked switch
                {
                    true => "[x]",
                    false => "[ ]",
                    null => markerText
                };

                // adjust baseline
                if (FindFirstFrom(itemCtrl) is { } controlTxt)
                    markerTxt.ObserveBaseHeightOf(controlTxt);

                grid.RowDefinitions.Add(new RowDefinition());

                markerTxt.TextAlignment = TextAlignment.Right;
                markerTxt.TextWrapping = TextWrapping.NoWrap;
                markerTxt.Classes.Add(ClassNames.ListMarkerClass);
                Grid.SetRow(markerTxt, index);
                Grid.SetColumn(markerTxt, 0);
                grid.Children.Add(markerTxt);

                Grid.SetRow(itemCtrl, index);
                Grid.SetColumn(itemCtrl, 1);
                grid.Children.Add(itemCtrl);

                ++index;
            }

            ApplyEffects(grid);
            return grid;

            static CTextBlock? FindFirstFrom(Control ctrl)
            {
                if (ctrl is Panel pnl)
                {
                    foreach (var chld in pnl.Children)
                    {
                        var res = FindFirstFrom(chld);
                        if (res != null) return res;
                    }
                }
                if (ctrl is CTextBlock ctxt)
                {
                    return ctxt;
                }
                return null;
            }
        }

        public override void ConstructSelectedText(StringBuilder builder)
        {
            if (_prevSelection is null)
                return;

            foreach (var para in _prevSelection.Cast<ListItemElement>())
            {
                builder.Append(para.MarkerText).Append(' ');

                var listElmTxt = para.GetSelectedText().Replace("\r\n", "\n").Replace('\r', '\n');
                builder.Append(listElmTxt);

                if (!listElmTxt.EndsWith("\n"))
                    builder.Append('\n');
            }
        }
    }
}

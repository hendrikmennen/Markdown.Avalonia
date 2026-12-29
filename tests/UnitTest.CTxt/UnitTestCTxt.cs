using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ColorTextBlock.Avalonia;
using Markdown.Avalonia;
using NUnit.Framework;
using System;
using System.Linq;
using System.Reflection;
using UnitTest.Base;
using UnitTest.Base.Utils;

namespace UnitTest.CTxt
{
    public class UnitTestCTxt : UnitTestBase
    {
        [Test]
        [RunOnUI]
        public void SelectingEmptyBlock_DoesNotThrowOnRender()
        {
            // An empty block (e.g. an empty table cell) has no geometries, so its
            // begin/end pointers carry none either.
            var ctxt = new CTextBlock();
            ctxt.Measure(new Size(100, 100));
            ctxt.Arrange(new Rect(0, 0, 100, 20));

            ctxt.Select(ctxt.GetBegin(), ctxt.GetEnd());

            Assert.DoesNotThrow(() => new MetryHolder(ctxt, 100, 20));
            Assert.AreEqual(string.Empty, ctxt.GetSelectedText());
        }

        [Test]
        [RunOnUI]
        public void GivenTest_drawableSomeMds()
        {
            foreach (var mdname in Util.GetTextNames().Where(nm => nm.EndsWith(".md")))
            {
                var text = Util.LoadText(mdname);
                var markdown = new Markdown.Avalonia.Markdown();
                var control = markdown.Transform(text);

                var theme = new Avalonia.Themes.Simple.SimpleTheme();
                control.Styles.Add(theme);

                control.Styles.Add(MarkdownStyle.SimpleTheme);
                control.Resources.Add("FontSizeNormal", 16d);

                var info = new MetryHolder(control, 500, 10000);
            }
        }

        #region virtualization

        private static string BigMarkdown(int paragraphs)
            => string.Join(
                "\n\n",
                Enumerable.Range(0, paragraphs)
                          .Select(i => $"Paragraph number {i} with some words to wrap and fill width."));

        private string RichMarkdown(int repeats)
        {
            var path = System.IO.Path.Combine(AssetPath, "Texts", "MainWindow.md");
            var doc = System.IO.File.ReadAllText(path);
            return string.Join("\n\n", Enumerable.Repeat(doc, repeats));
        }

        private static int CountRealizedTextBlocks(Control root)
            => root.GetVisualDescendants().OfType<CTextBlock>().Count();

        private static void RunVirtualizationLayout(Window win)
        {
            for (int i = 0; i < 6; ++i)
            {
                win.Measure(new Size(400, 300));
                win.Arrange(new Rect(0, 0, 400, 300));
                Dispatcher.UIThread.RunJobs();
            }
        }

        // Keeps the UI thread running, so that timers and layout do their work
        private static void PumpUI(int milliseconds)
        {
            var frame = new DispatcherFrame();
            DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(milliseconds));
            Dispatcher.UIThread.PushFrame(frame);
        }

        [Test]
        [RunOnUI]
        public void Virtualization_realizes_only_visible_blocks()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                Markdown = BigMarkdown(2000)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            int realized = CountRealizedTextBlocks(viewer);
            TestContext.Progress.WriteLine($"Virtualized realized CTextBlocks = {realized} (of 2000)");

            Assert.That(realized, Is.GreaterThan(0), "Some blocks should be realized.");
            Assert.That(realized, Is.LessThan(200), "Virtualization should realize only a small subset.");

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Virtualization_rich_content_scroll_render_does_not_crash()
        {
            // Regression test for the silent crash (InvalidCastException Color->IBrush)
            // that occurred while scrolling a virtualized document up and down when
            // block controls were hosted via a DataTemplate. The blocks must be used
            // as their own item containers instead.
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                SelectionEnabled = true,
                Markdown = RichMarkdown(60)
            };

            var win = new Window { Width = 500, Height = 400, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            var inner = viewer.GetVisualDescendants().OfType<ScrollViewer>().First();

            void RenderOnce()
            {
                var rtb = new RenderTargetBitmap(new PixelSize(500, 400), new Vector(96, 96));
                win.Measure(new Size(500, 400));
                win.Arrange(new Rect(0, 0, 500, 400));
                rtb.Render(viewer);
                rtb.Dispose();
            }

            // Scroll all the way down and back up, rendering at each step. This
            // repeatedly un-realizes and re-realizes block controls.
            for (double y = 0; y < inner.Extent.Height; y += 350)
            {
                inner.Offset = new Vector(0, y);
                RunVirtualizationLayout(win);
                RenderOnce();
            }
            for (double y = inner.Extent.Height; y >= 0; y -= 350)
            {
                inner.Offset = new Vector(0, y);
                RunVirtualizationLayout(win);
                RenderOnce();
            }

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Virtualization_scroll_realizes_blocks_at_new_position()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                Markdown = BigMarkdown(2000)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            var inner = viewer.GetVisualDescendants().OfType<ScrollViewer>().First();

            CTextBlock? FirstVisibleBlock() =>
                viewer.GetVisualDescendants().OfType<CTextBlock>()
                      .Where(t => t.TranslatePoint(new Point(0, t.Bounds.Height), inner) is { Y: > 0 })
                      .OrderBy(t => t.TranslatePoint(default, inner)!.Value.Y)
                      .FirstOrDefault();

            var top = FirstVisibleBlock();
            inner.Offset = new Vector(0, 10000);
            RunVirtualizationLayout(win);
            var scrolled = FirstVisibleBlock();

            Assert.That(scrolled, Is.Not.Null.And.Not.SameAs(top), "Scrolling should realize the blocks at the new position.");
            Assert.That(scrolled!.TranslatePoint(default, inner)!.Value.Y, Is.LessThan(20), "The visible area should be filled.");

            // Scroll back to the top and ensure previously seen blocks re-realize cleanly.
            Assert.DoesNotThrow(() =>
            {
                inner.Offset = new Vector(0, 0);
                RunVirtualizationLayout(win);
            });

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Virtualization_buffers_blocks_to_stabilize_scrolling()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                Markdown = BigMarkdown(2000)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            var inner = viewer.GetVisualDescendants().OfType<ScrollViewer>().First();
            var document = viewer.GetVisualDescendants().OfType<ItemsControl>().Single();
            inner.Offset = new Vector(0, 10000);
            RunVirtualizationLayout(win);

            Assert.Multiple(() =>
            {
                Assert.That(viewer.VirtualizationCacheLength, Is.EqualTo(2));
                Assert.That(
                    document.GetRealizedContainers().Count(),
                    Is.GreaterThan(40),
                    "The blocks around the visible area should be buffered at both positions.");
                Assert.That(
                    CountRealizedTextBlocks(viewer),
                    Is.LessThan(200),
                    "Buffering must retain the main benefit of virtualization.");
            });

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Virtualization_measures_remaining_blocks_while_idle()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                Markdown = RichMarkdown(40)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            var inner = viewer.GetVisualDescendants().OfType<ScrollViewer>().First();
            var document = viewer.GetVisualDescendants().OfType<ItemsControl>().Single();
            for (int i = 0; i < 500 && document.GetRealizedContainers().Count() < document.ItemCount; ++i)
            {
                PumpUI(10);
                RunVirtualizationLayout(win);
            }

            PumpUI(50);
            RunVirtualizationLayout(win);

            var height = inner.Extent.Height;
            Assert.That(document.GetRealizedContainers().Count(), Is.EqualTo(document.ItemCount));

            // The scroll bar keeps its size from now on
            for (double y = 0; y < height; y += 300)
            {
                inner.Offset = new Vector(0, y);
                RunVirtualizationLayout(win);
                Assert.That(inner.Extent.Height, Is.EqualTo(height).Within(1));
            }

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Virtualization_cache_length_can_be_updated_without_rebuilding_document()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = true,
                VirtualizationCacheLength = 0,
                Markdown = BigMarkdown(2000)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            var inner = viewer.GetVisualDescendants().OfType<ScrollViewer>().First();
            var document = viewer.GetVisualDescendants().OfType<ItemsControl>().Single();
            inner.Offset = new Vector(0, 10000);
            RunVirtualizationLayout(win);
            var withoutBuffer = document.GetRealizedContainers().Count();

            viewer.VirtualizationCacheLength = 2;
            inner.Offset = new Vector(0, 10001);
            RunVirtualizationLayout(win);
            var withBuffer = document.GetRealizedContainers().Count();

            Assert.Multiple(() =>
            {
                Assert.That(viewer.GetVisualDescendants().OfType<ItemsControl>().Single(), Is.SameAs(document));
                Assert.That(withBuffer, Is.GreaterThan(withoutBuffer));
            });

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void NonVirtualized_realizes_all_blocks()
        {
            var viewer = new MarkdownScrollViewer
            {
                EnableVirtualization = false,
                Markdown = BigMarkdown(2000)
            };

            var win = new Window { Width = 400, Height = 300, Content = viewer };
            win.Show();
            RunVirtualizationLayout(win);

            int realized = CountRealizedTextBlocks(viewer);
            TestContext.Progress.WriteLine($"Non-virtualized realized CTextBlocks = {realized} (of 2000)");

            Assert.That(realized, Is.EqualTo(2000), "Without virtualization, all blocks are realized.");

            win.Close();
        }

        [Test]
        [RunOnUI]
        public void Selection_does_not_throw_when_virtualized()
        {
            var engine = new Markdown.Avalonia.Markdown();
            var doc = (ColorDocument.Avalonia.DocumentElements.DocumentRootElement)
                engine.TransformElement(BigMarkdown(2000));
            doc.Virtualize = true;

            var win = new Window
            {
                Width = 400,
                Height = 300,
                Content = new ScrollViewer { Content = doc.Control }
            };
            win.Show();
            RunVirtualizationLayout(win);

            // Drag-select across the whole (mostly virtualized) document.
            Assert.DoesNotThrow(() =>
            {
                doc.Select(new Point(0, 0), new Point(400, 100000));
                var _ = doc.GetSelectedText();
            });

            win.Close();
        }

        #endregion
    }

    class MetryHolder : AvaloniaObject
    {
        private static readonly Vector Dpi = new(250, 250);

        public Bitmap Image { get; set; }

        public MetryHolder(Control ctxt, int width = 400, int height = 1000)
        {
            var reqSz = new Size(width, height);
            ctxt.Measure(reqSz);
            ctxt.Arrange(new Rect(0, 0, width, ctxt.DesiredSize.Height == 0 ? height : ctxt.DesiredSize.Height));
            ctxt.Measure(reqSz);

            var newReqSz = new Size(
                ctxt.DesiredSize.Width == 0 ? reqSz.Width : ctxt.DesiredSize.Width,
                ctxt.DesiredSize.Height == 0 ? reqSz.Height : ctxt.DesiredSize.Height);
            ctxt.Arrange(new Rect(0, 0, newReqSz.Width, newReqSz.Height));

            var bitmap = new RenderTargetBitmap(PixelSize.FromSizeWithDpi(newReqSz, Dpi), Dpi);

            using (var context = bitmap.CreateDrawingContext())
            {
                RenderHelper(ctxt, context);
            }
            Image = bitmap;
        }

        private void RenderHelper(Visual vis, DrawingContext ctx)
        {
            var sz = new Rect(vis.Bounds.Size);
            var bnd = vis.Bounds;

            using (ctx.PushTransform(Matrix.CreateTranslation(vis.Bounds.Position)))
            //using (ctx.PushOpacity(vis.Opacity))
            using (vis.OpacityMask != null ? ctx.PushOpacityMask(vis.OpacityMask, sz) : default)
            {
                vis.Render(ctx);

                var childrenProp = typeof(Visual).GetProperties(BindingFlags.NonPublic | BindingFlags.Instance)
                                            .Where(fld => fld.Name == "VisualChildren")
                                            .First();

                var visualChildrenObj = childrenProp.GetValue(vis) 
                                        ?? throw new NullReferenceException("Failed to get a value: VisualChildren");

                var children = (IAvaloniaList<Visual>)visualChildrenObj;
                foreach (var child in children)
                    RenderHelper(child, ctx);
            }
        }
    }
}
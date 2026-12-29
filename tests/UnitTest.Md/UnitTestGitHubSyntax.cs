using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using ColorTextBlock.Avalonia;
using NUnit.Framework;
using System.Linq;
using UnitTest.Base.Utils;

namespace UnitTest.Md
{
    /// <summary>
    /// Lists, tasks and alerts in the way GitHub shows them.
    /// Part of the same class, as the application can only be started once.
    /// </summary>
    public partial class UnitTestMd
    {
        private static Control Transform(string text) => new Markdown.Avalonia.Markdown().Transform(text);

        private static T[] Find<T>(Control root, string className) where T : Control
            => root.GetLogicalDescendants().OfType<T>().Where(c => c.Classes.Contains(className)).ToArray();

        private static string[] Markers(Control root)
            => Find<CTextBlock>(root, "ListMarker").Select(m => m.Text).ToArray();

        [Test]
        [RunOnUI]
        public void OrderedList_startsWithItsFirstNumber()
            => Assert.That(Markers(Transform("3. third\n4. fourth\n")), Is.EqualTo(new[] { "3.", "4." }));

        [Test]
        [RunOnUI]
        public void BulletList_hasMarkerOfItsDepth()
        {
            // Without the extension of the list syntax, which gives each kind of marker a meaning
            var engine = new Markdown.Avalonia.Markdown();
            engine.Plugins.Plugins.Add(new Markdown.Avalonia.ChatAISetup());
            var root = engine.Transform("- one\n    - two\n        - three\n- four\n");

            Assert.That(Markers(root), Is.EquivalentTo(new[] { "\u2022", "\u25e6", "\u25aa", "\u2022" }));
        }

        [Test]
        [RunOnUI]
        public void TaskList_hasCheckBoxes()
        {
            var boxes = Find<Border>(Transform("- [x] done\n- [ ] open\n- no task\n"), "TaskMarker");

            Assert.That(boxes.Select(b => b.Classes.Contains("Checked")), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        [RunOnUI]
        public void TaskList_canBeArranged()
        {
            // The markers are aligned to the right in a column that is measured with an unlimited width
            var control = Transform("- [x] done\n- [ ] open\n");
            control.Measure(new Size(300, double.PositiveInfinity));

            Assert.DoesNotThrow(() => control.Arrange(new Rect(control.DesiredSize)));
        }

        [TestCase("NOTE", "Note")]
        [TestCase("tip", "Tip")]
        [TestCase("IMPORTANT", "Important")]
        [TestCase("WARNING", "Warning")]
        [TestCase("CAUTION", "Caution")]
        [RunOnUI]
        public void Alert_hasTitleAndType(string marker, string type)
        {
            var root = Transform($"> [!{marker}]\n> Content.\n");

            Assert.That(Find<Border>(root, "Alert" + type), Has.Length.EqualTo(1));
            Assert.That(Find<CTextBlock>(root, "AlertTitle").Single().Text, Does.Contain(type));
            Assert.That(root.GetLogicalDescendants().OfType<CTextBlock>().Select(t => t.Text), Has.None.Contains("[!"));
        }

        [TestCase("> [!OTHER]\n> Content.\n")]
        [TestCase("> [!NOTE] with text\n> Content.\n")]
        [RunOnUI]
        public void Quote_withOtherMarker_isNoAlert(string text)
            => Assert.That(Find<Border>(Transform(text), "Alert"), Is.Empty);

        [Test]
        [RunOnUI]
        public void FullStop_staysBehindCode()
        {
            static CInline[] Words() => new CInline[]
            {
                new CRun { Text = "Some words before " },
                new CCode(new CInline[] { new CRun { Text = "code" } })
            };

            var words = new CTextBlock(Words());
            words.Measure(new Size(2000, double.PositiveInfinity));

            // Wide enough for the code but not for the full stop, so both have to move to the second line
            var sentence = new CTextBlock(Words().Append(new CRun { Text = ". And more words" }));
            sentence.Measure(new Size(words.DesiredSize.Width + 1, double.PositiveInfinity));

            Assert.That(sentence.DesiredSize.Width, Is.LessThan(words.DesiredSize.Width));
        }
    }
}

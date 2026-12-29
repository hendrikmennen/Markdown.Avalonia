using ApprovalTests;
using ApprovalTests.Reporters;
using NUnit.Framework;
using UnitTest.Base;
using UnitTest.Base.Utils;
using XamlUtils;

namespace UnitTest.MdSyntax
{
    [UseReporter(typeof(DiffReporter))]
    public class UnitTestMdSyntax : UnitTestBase
    {
        [Test]
        [RunOnUI]
        public void Transform_givenMixing2_generatesExpectedResult()
        {
            var text = Util.LoadText("Mixing2.md");
            var markdown = new Markdown.Avalonia.Markdown();
            markdown.AssetPathRoot = AssetPath;

            var result = markdown.Transform(text);
            Approvals.Verify(BrokenXamlWriter.AsXaml(result));
        }

        [Test]
        [RunOnUI]
        public void Transform_givenCodes_generatesExpectedResult()
        {
            var text = Util.LoadText("Codes.md");
            var markdown = new Markdown.Avalonia.Markdown();
            markdown.AssetPathRoot = AssetPath;

            var result = markdown.Transform(text);
            Approvals.Verify(BrokenXamlWriter.AsXaml(result));
        }
    }
}

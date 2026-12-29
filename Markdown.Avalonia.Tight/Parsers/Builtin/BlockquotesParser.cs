using ColorDocument.Avalonia;
using ColorDocument.Avalonia.DocumentElements;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Markdown.Avalonia.Parsers.Builtin
{
    internal class BlockquotesParser : BlockParser2
    {
        private static readonly Regex _blockquoteFirst = new(@"
            ^
            ([>].*)
            (\n[>].*)*
            [\n]*
            ", RegexOptions.Multiline | RegexOptions.IgnorePatternWhitespace | RegexOptions.Compiled);

        // The type stands alone on the first line
        private static readonly Regex _alert = new(
            @"\A\s*\[!(?<type>NOTE|TIP|IMPORTANT|WARNING|CAUTION)\][ \t]*(?:\n|\z)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private bool _supportTextAlignment;

        public BlockquotesParser(bool supportTextAlignment) : base(_blockquoteFirst, "BlockquotesEvaluator")
        {
            _supportTextAlignment = supportTextAlignment;
        }

        public override IEnumerable<DocumentElement>? Convert2(string text, Match firstMatch, ParseStatus status, IMarkdownEngine2 engine, out int parseTextBegin, out int parseTextEnd)
        {
            parseTextBegin = firstMatch.Index;
            parseTextEnd = firstMatch.Index + firstMatch.Length;

            // trim '>'
            var trimmedTxt = string.Join(
                    "\n",
                    firstMatch.Value.Trim().Split('\n')
                        .Select(txt =>
                        {
                            if (txt.Length <= 1) return string.Empty;
                            var trimmed = txt.Substring(1);
                            if (trimmed.FirstOrDefault() == ' ') trimmed = trimmed.Substring(1);
                            return trimmed;
                        })
                        .ToArray()
            );

            var newStatus = new ParseStatus(true & _supportTextAlignment);

            var alert = _alert.Match(trimmedTxt);
            if (alert.Success)
            {
                var type = alert.Groups["type"].Value;
                type = type.Substring(0, 1).ToUpperInvariant() + type.Substring(1).ToLowerInvariant();
                var content = engine.ParseGamutElement(trimmedTxt.Substring(alert.Length) + "\n", newStatus);

                return new[] { new BlockquoteElement(content, type) };
            }

            var blocks = engine.ParseGamutElement(trimmedTxt + "\n", newStatus);

            return new[] { new BlockquoteElement(blocks) };
        }
    }
}

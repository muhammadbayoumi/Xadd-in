using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace mbi.Tests.Web
{
    public class PageRuleTests
    {
        private const string Policy = """<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:">""";
        private static readonly string Source = Path.Combine(PageBuild.AppFolder, "src");
        private static readonly string ProductWords = string.Join("|",
            Directory.EnumerateDirectories(Path.Combine(PageBuild.AppFolder, "../../../modules"))
                .Select(folder => Regex.Escape(Path.GetFileName(folder)))
                .Concat(new[] { "rebarx", "stationx", "pile", "bar", "ductx", "duct", "pumpx", "pump", "fitting" }));

        // A :has() on something that holds a drawing. For each node that comes or goes in the drawing the browser then styles again all
        // that the rule can reach: with 500 piles a key came 0.2 s late (#2514). A :has() that looks at children alone and styles only
        // the element itself costs nothing. Anywhere else a data- attribute says the same.
        private const string WideHas = @"(?:(?<![\w.#-])(?:html|body|:root|\*)|\.(?:frame|pane|pane-content|drawings|drawing-column|drawing-part)(?![\w-]))" +
            @"(?:\[[^\]]*\]|:(?!has\b)[\w-]+(?:\([^()]*\))?)*:(?:(?:is|where|not)\()*has\((?!\s*>[^{},]*\)\s*[,{])";

        public static IEnumerable<object[]> SourceFiles() =>
            Directory.EnumerateFiles(Source, "*", SearchOption.AllDirectories)
                .Select(path => new[] { Path.GetRelativePath(Source, path).Replace('\\', '/') });

        [Theory]
        [MemberData(nameof(SourceFiles))]
        public void The_source_keeps_the_rules(string file)
        {
            Assert.Empty(Faults(file, File.ReadAllText(Path.Combine(Source, file))));
        }

        [Theory]
        [InlineData("a.css", "p { color: #fff; }", "a colour value")]
        [InlineData("a.ts", "x = '#1A2b3C';", "a colour value")]
        [InlineData("a.css", "p { color: #11223344; }", "a colour value")]
        [InlineData("a.css", "p { color: rgb(0 0 0); }", "a colour function")]
        [InlineData("a.css", "p { border: 1px solid white; }", "a colour name")]
        [InlineData("a.tsx", "<path fill=\"grey\"/>", "a colour name")]
        [InlineData("a.css", "@media (prefers-color-scheme: dark) { }", "the computer's own light or dark")]
        [InlineData("a.css", ".frame:has(> .over-press) .top, .b { top: 0; }", "a :has() that restyles every drawing")]
        [InlineData("a.css", "@container (min-width: 700px) { .frame[data-expanded] .drawings:has(.drawing-column) { top: 0; } }", "a :has() that restyles every drawing")]
        [InlineData("a.css", ".pane:not([hidden]):has(svg) { top: 0; }", "a :has() that restyles every drawing")]
        [InlineData("a.css", "body:has(dialog[open]) { top: 0; }", "a :has() that restyles every drawing")]
        [InlineData("a.ts", "// see https://example.invalid", "an address")]
        [InlineData("a.ts", "x = 'http://www.w3.org/2000/svg';", "an address")]
        [InlineData("a.ts", "// a pile's row", "a product's word")]
        [InlineData("a.css", "/* RebarX */", "a product's word")]
        [InlineData("a.ts", "if (page === 'ducts') { }", "a product's word")]
        [InlineData("a.ts", "// PumpX's own", "a product's word")]
        [InlineData("a.tsx", "<span>Move to title bar</span> // a bar", "a product's word")]
        [InlineData("a.ts", "import { x } from 'lodash';", "another package")]
        [InlineData("a.ts", "import 'react-dom/server';", "another package")]
        [InlineData("a.ts", "await import(\"lodash\");", "another package")]
        [InlineData("drawing/a.ts", "import { useState } from 'react';", "a part that needs the page")]
        [InlineData("controls/a.js", "import { post } from '../host';", "a part that needs the page")]
        [InlineData("body/table/a.ts", "import { useState } from 'react';", "a part that needs the page")]
        [InlineData("body/table/a.ts", "import { post } from '../../host';", "a part that needs the page")]
        [InlineData("body/table/a.ts", "import { post } from './../../host';", "a part that needs the page")]
        [InlineData("body/table/a.css", "@import \"../body.css\";", "a part that needs the page")]
        [InlineData("body/table/a.tsx", "", "a kind of file that has no place here")]
        [InlineData("a.tsx", "<p dangerouslySetInnerHTML={x}/>", "text put in as HTML")]
        [InlineData("a.ts", "window.chrome.webview.postMessage({});", "the window's port")]
        [InlineData("a.html", Policy + "<script>x()</script>", "a script inside the page")]
        [InlineData("a.html", Policy + "<script src=\"a.js\">x()</script>", "a script inside the page")]
        [InlineData("a.html", Policy + "<style>p{}</style>", "a style inside the page")]
        [InlineData("a.html", Policy + "<p style=\"top:0\">", "a style inside the page")]
        [InlineData("a.html", Policy + "<p onclick=\"x()\">", "a handler inside the page")]
        [InlineData("a.html", "<p></p>", "another policy")]
        [InlineData("a.js", "", "a kind of file that has no place here")]
        [InlineData("drawing/a.tsx", "", "a kind of file that has no place here")]
        [InlineData("controls/a.ts", "", "a kind of file that has no place here")]
        public void A_broken_rule_is_found(string file, string text, string fault)
        {
            Assert.Equal(new[] { fault }, Faults(file, text));
        }

        [Theory]
        [InlineData("a.css", "#words, .tan { color: var(--red); fill: transparent; stroke: currentColor; white-space: pre; }")]
        [InlineData("a.css", "/* .frame:has(b) c */ .pane[hidden]:has(> [data-alone]:not([hidden])) { top: 0; } .menu:has(svg) button, .panel:has(b) { top: 0; }")]
        [InlineData("a.tsx", "import { useState } from 'react'; import { a } from './drawing/a'; const id = '#words'; // the scrollbar")]
        [InlineData("host.ts", "window.chrome.webview.postMessage({});")]
        [InlineData("a.ts", "// The product's own words")]
        [InlineData("a.tsx", "<span>Move to title bar</span>")]
        [InlineData("drawing/a.ts", "import { b } from './b';")]
        [InlineData("controls/a.js", "import { b } from './b.js';")]
        [InlineData("body/table/a.ts", "import type { A } from '../messages'; import { shapes } from '../../lucide'; import { b } from './b';")]
        [InlineData("a.html", Policy + "<script type=\"module\" src=\"main.js\"></script>\n<p>Words</p>")]
        public void What_keeps_the_rules_is_left_alone(string file, string text)
        {
            Assert.Empty(Faults(file, text));
        }

        [Fact]
        public async Task The_built_page_names_no_address_but_React_s_own()
        {
            var addresses = Directory.EnumerateFiles(await PageBuild.PageAsync())
                .SelectMany(path => Regex.Matches(File.ReadAllText(path), """https?://[^/'"`\s]*/(errors/)?""", RegexOptions.IgnoreCase))
                .Select(match => match.Value).Distinct().OrderBy(value => value, StringComparer.Ordinal);
            Assert.Equal(new[] { "http://www.w3.org/", "https://react.dev/errors/" }, addresses);
        }

        // .NET writes Gray only, and CSS takes grey as well.
        private static readonly string Colours = string.Join("|", Enum.GetValues<KnownColor>()
            .Where(name => name != KnownColor.Transparent && !Color.FromKnownColor(name).IsSystemColor)).Replace("Gray", "Gr[ae]y");

        private const RegexOptions IgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static IEnumerable<string> Faults(string file, string text)
        {
            bool drawing = file.StartsWith("drawing/", StringComparison.Ordinal);
            bool controls = file.StartsWith("controls/", StringComparison.Ordinal);
            // The table stands alone but for the types of its messages and the shapes of the icons.
            bool table = file.StartsWith("body/table/", StringComparison.Ordinal);
            string extension = Path.GetExtension(file);
            bool allowed = controls ? extension is ".css" or ".js"
                         : drawing || table ? extension is ".css" or ".ts"
                         : extension is ".css" or ".html" or ".ts" or ".tsx";
            if (!allowed)
            {
                yield return "a kind of file that has no place here";
                yield break;
            }

            bool script = extension is ".ts" or ".tsx" or ".js";
            if ((drawing || controls || table) && extension == ".css" && Regex.IsMatch(text, "@import", RegexOptions.IgnoreCase)) yield return "a part that needs the page";
            bool Has(string pattern) => Regex.IsMatch(text, pattern, IgnoreCase);
            if (Has(@"#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})\b")) yield return "a colour value";
            if (Has(@"\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color|color-mix)\(")) yield return "a colour function";
            if (extension == ".css" && Regex.IsMatch(text, @":[^;{}]*(?<![\w-])(" + Colours + @")(?![\w-])[^;{}]*[;}]",
                                                      IgnoreCase | RegexOptions.Singleline))
                yield return "a colour name";
            if (script && Has(@"(['""`])(" + Colours + @")\1")) yield return "a colour name";
            if (extension == ".css" && Regex.IsMatch(Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline), WideHas, RegexOptions.Singleline))
                yield return "a :has() that restyles every drawing";
            if (Has("prefers-color-scheme")) yield return "the computer's own light or dark";
            if (Has("https?:")) yield return "an address";
            // Windows' own word for the top row is no product's bar.
            if (Has(@"\b(?<!\btitle )(?:" + ProductWords + @")s?\b")) yield return "a product's word";

            if (script)
            {
                var imports = Regex.Matches(text, @"\b(?:from|import)\s*\(?\s*(['""`])(.+?)\1", IgnoreCase)
                    .Select(match => match.Groups[2].Value).ToArray();
                if (imports.Any(name => !name.StartsWith('.') && !Regex.IsMatch(name, @"^react(?:-dom(?:/client)?)?$", IgnoreCase)))
                    yield return "another package";
                if ((drawing || controls || table) && imports.Any(name => (!name.StartsWith("./", StringComparison.Ordinal) || name.Contains("..")) && !(table && name is "../messages" or "../../lucide")))
                    yield return "a part that needs the page";
                if (Has(@"innerHTML|outerHTML|insertAdjacentHTML|createContextualFragment|document\.write"))
                    yield return "text put in as HTML";
                if (file != "host.ts" && Has(@"chrome\.webview")) yield return "the window's port";
            }

            if (extension == ".html")
            {
                if (Has(@"<script(?![^>]*\ssrc=)|<script[^>]*>\s*[^\s<]")) yield return "a script inside the page";
                if (Has(@"<style|<[^>]*\sstyle\s*=")) yield return "a style inside the page";
                if (Has(@"<[^>]*\son\w+\s*=")) yield return "a handler inside the page";
                if (!text.Contains(Policy, StringComparison.Ordinal)) yield return "another policy";
            }
        }
    }
}

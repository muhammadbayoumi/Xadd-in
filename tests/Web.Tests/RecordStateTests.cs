using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace mbi.Tests.Web
{
    /// <summary>
    /// Which topic of a record is open on the page (#2754): <c>record.ts</c> alone, run by Node with a stand-in for the window's
    /// port, since the page draws no topic yet.
    /// </summary>
    public class RecordStateTests
    {
        // Each step is written as the open topic after it, "-" for no record, then the topics it posted and how often it told.
        private static async Task<string[]> Run(string steps)
        {
            string page = "import { record, onRecord, takeRecord, takeTopic, leaveRecord, open } from './body/record/record'; " +
                "const sent = []; let told = 0; onRecord(() => told++); " +
                "globalThis.window = { chrome: { webview: { postMessage: m => sent.push(m.page + '/' + m.table + '/' + m.topic) } } }; " +
                "const say = (opening, ids = 'abc', page = 'settings') => takeRecord({ page: 'p' + page, id: 't', of: { project: 'p', page }, " +
                "opening, undo: false, redo: false, topics: [...ids].map(id => ({ id })) } as any); " +
                "const at = (page: string) => ({ project: 'p', page, tab: '' } as any); " +
                "const step = (run: () => void) => { sent.length = told = 0; run(); console.log((record()?.topic ?? '-') + '|' + sent + '|' + told); }; " +
                steps;
            string printed = await PageBuild.Node("-e", "import('esbuild').then(async ({ build }) => { " +
                "const text = (await build({ stdin: { contents: " + JsonSerializer.Serialize(page) + ", resolveDir: 'src', loader: 'ts' }, " +
                "bundle: true, write: false, format: 'iife' })).outputFiles[0].text; (0, eval)(text); })");
            return printed.Split('\n').Select(line => line.Trim()).ToArray();
        }

        [Fact]
        public async Task Only_the_user_posts_a_topic_and_only_another_one() =>
            Assert.Equal(new[] { "a||1", "b|psettings/t/b|1", "b||0", "b||0", "a||1", "a||0", "a||0", "-||1", "-||0" }, await Run(
                "step(() => say('a')); step(() => open('b')); step(() => open('b')); step(() => open('missing')); " +
                "step(() => takeTopic({ page: 'psettings', topic: 'a' })); step(() => takeTopic({ page: 'other', topic: 'b' })); " +
                "step(() => takeTopic({ page: 'psettings', topic: 'missing' })); " +
                "step(() => leaveRecord(null)); step(() => open('b'));"));

        // A record that was on its way when the user opened a topic names the one before it.
        [Fact]
        public async Task The_open_topic_stays_while_its_page_is_open() =>
            Assert.Equal(new[] { "a||1", "b|psettings/t/b|1", "b||1", "b||0", "c||1", "b||1" }, await Run(
                "step(() => say('a')); step(() => open('b')); step(() => say('a')); step(() => leaveRecord(at('settings'))); " +
                "step(() => say('c', 'ac')); step(() => say('b', 'abc', 'other'));"));

        // Back can come to an earlier visit of the page than the last one.
        [Fact]
        public async Task A_page_that_was_left_opens_the_topic_the_window_names() =>
            Assert.Equal(new[] { "a||1", "b|psettings/t/b|1", "-||1", "a||1" }, await Run(
                "step(() => say('a')); step(() => open('b')); step(() => leaveRecord(at('start'))); step(() => say('a'));"));
    }
}

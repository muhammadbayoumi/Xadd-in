using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class FindingsView : IDisposable
    {
        private readonly TabSource frame;
        private readonly PageSelections selections;
        private readonly Action<string> send;
        private readonly Action<Action> later;
        private readonly Dictionary<string, int> ids = new Dictionary<string, int>();
        private int next;
        private FrameProject owner, requested;
        private FindingsBody body;
        private FindingsShown shown;
        private FindingSet noted;
        private string tab, last, note, focus;
        private bool running;

        internal FindingsView(TabSource frame, PageSelections selections, Action<string> send, Action<Action> later)
        {
            this.frame = frame;
            this.selections = selections;
            this.send = send;
            this.later = later;
            frame.BodyShown += Follow;
            frame.Settled += Settled;
            selections.AtFinding += At;
        }

        internal void Ready() => last = null;

        private void Settled()
        {
            if (owner != null && (frame.ProjectKey != owner.Project.Key || !frame.Shows(tab))) Leave();
            if (requested != null && (frame.ProjectKey != requested.Project.Key || frame.TabId == null)) requested = null;
        }

        private void Leave()
        {
            if (owner != null) owner.Project.Findings.Changed -= Changed;
            owner = null;
            body = null;
            shown = null;
            tab = last = null;
            running = false;
            ids.Clear();
        }

        private void Follow(FrameProject project, string id, PageData data)
        {
            if (id != frame.TabId) return;
            if (owner != project || tab != id || !(data is FindingsBody)) Leave();
            if (data is FindingsBody list)
            {
                if (owner == null)
                {
                    owner = project;
                    tab = id;
                    owner.Project.Findings.Changed += Changed;
                }
                body = list;
                Write(requested == owner ? focus : null);
            }
            requested = null;
        }

        private void At(FrameProject project, Finding finding)
        {
            if (owner == project && frame.Shows(tab)) Write(finding.Key);
            else
            {
                requested = project;
                focus = finding.Key;
            }
        }

        private void Changed(object sender, FindingsChanged change)
        {
            running = false;
            if (noted == change.Previous && FindingRows.Same(change)) noted = change.Current;
            Write();
        }

        private JsonText Row(FindingRow row)
        {
            var finding = row.Finding;
            // Keep keys off the wire, and never reuse a number for another issue after the tab reopens.
            if (!ids.TryGetValue(finding.Key, out int id))
            {
                id = ++next;
                ids.Add(finding.Key, id);
            }
            var item = new JsonText().Add("id", id).Add("kind", finding.Severity.ToString().ToLowerInvariant())
                .Add("name", row.Name).Add("title", finding.Title).Add("lines", row.Lines)
                .Add("last", row.LastLines).Add("spoken", row.Spoken).Add("go", row.GoesTo);
            if (row.GoesTo && body.Action?.Invoke(finding) is string action)
                item.Add("action", action).Add("place", row.Place ?? string.Empty);
            return item;
        }

        private static void Text(JsonText item, string key, string value)
        {
            if (value == null) item.AddNull(key);
            else item.Add(key, value);
        }

        // The product words the list. Where that fails, the other listeners to the checks still hear them, and the frame still settles.
        private void Write(string at = null)
        {
            try { Tell(at); }
            catch (Exception problem) { Throw(problem); }
        }

        private void Throw(Exception problem) => later(() => ExceptionDispatchInfo.Capture(problem).Throw());

        private void Tell(string at)
        {
            if (owner == null) return;
            var set = owner.Project.Findings.Current;
            if (set != noted) { noted = null; note = null; }
            var options = body.Options;
            var words = options.Words;
            shown = FindingsShown.Of(set, body.Place, options);
            var message = WebMessages.Message(WebMessages.Findings).Add("project", owner.Project.Key)
                .Add("tab", tab).Add("rows", shown.Rows.Select(Row));
            if (shown.Failed == null) message.AddNull("failed");
            else
            {
                var failed = new JsonText().Add("text", shown.Failed);
                Text(failed, "again", options.CheckAgain == null ? null : words.CheckAgain);
                Text(failed, "off", running ? words.CheckingAgain : null);
                message.Add("failed", failed);
            }
            if (shown.IsChecking) message.Add("checking", new JsonText().Add("name", FindingsShown.CheckingName)
                .Add("slow", words.NoAnswer).Add("after", FindingsShown.AnswerWaitMs));
            else message.AddNull("checking");
            Text(message, "empty", shown.Empty);
            Text(message, "note", note);
            if (body.Notice?.Invoke() is string notice) message.Add("notice", notice);

            // Focus belongs to one request. Compare only what stays on the page.
            string content = message.ToString();
            bool focused = at != null && shown.Rows.Any(r => r.Finding.Key == at);
            if (!focused && last == content) return;
            last = content;
            if (focused) message.Add("at", ids[at]);
            else message.AddNull("at");
            send(message.ToString());
        }

        internal FrameAnswer Receive(PageMessage message)
        {
            if (message.Name != WebMessages.Choose || message.Text("tab").Length == 0) return FrameAnswer.NotMine;
            if (!frame.BringUpToDate()) return FrameAnswer.Dropped;
            if (body == null || message.Text("tab") != tab) return FrameAnswer.NotMine;
            if (shown == null || !frame.Shows(tab) || message.Text("project") != owner.Project.Key) return FrameAnswer.Dropped;
            string value = message.Text("value");
            switch (message.Text("what"))
            {
                case "finding":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id)) return FrameAnswer.Dropped;
                    var row = shown.Rows.FirstOrDefault(r => ids[r.Finding.Key] == id);
                    if (row == null || !row.GoesTo) return FrameAnswer.Dropped;
                    Go(owner, body, row.Finding);
                    break;
                case "again" when shown.Failed != null && !running && body.Options.CheckAgain != null:
                    var check = body.Options.CheckAgain;
                    running = true;
                    Write();
                    try { check(); }
                    catch
                    {
                        running = false;
                        Write();
                        throw;
                    }
                    break;
                case "close":
                    note = null;
                    noted = null;
                    Write();
                    break;
                default:
                    return FrameAnswer.Dropped;
            }
            return FrameAnswer.Done;
        }

        // Opening a page can close the pane before Go returns.
        private void Go(FrameProject project, FindingsBody list, Finding finding)
        {
            var set = project.Project.Findings.Current;
            PagePlace place = null;
            try { place = list.GoTo(finding); }
            catch (Exception problem) { Throw(problem); }
            var outcome = selections.Go(project, place, detached: frame.Detached, finding: finding);
            note = null;
            try { if (outcome != TableGoTo.Shown) note = list.Unreached(finding, outcome); }
            catch (Exception problem) { Throw(problem); }
            noted = note == null ? null : set;
            Write();
        }

        /// <summary>Stops following the tab and its project.</summary>
        public void Dispose()
        {
            frame.BodyShown -= Follow;
            frame.Settled -= Settled;
            selections.AtFinding -= At;
            Leave();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Xunit;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace mbi.Tests.Web
{
    /// <summary>
    /// One Microsoft Edge with no window, driven over its debugging port. Each page test runs in a tab of its own, so a test
    /// cannot disturb the next one. A test class takes one Edge with <c>IClassFixture&lt;Browser&gt;</c>.
    /// </summary>
    public sealed class Browser : IAsyncLifetime
    {
        /// <summary>The address the page and the files of the tests have. Its name ends in .invalid, so it is never a real address.</summary>
        private const string Site = "https://mbi-window.invalid/";

        /// <summary>The address every file of the tests has, under the site's folder of the tests.</summary>
        private const string Files = Site + "tests/";

        /// <summary>The address of the page's sources, so that a test can open one control alone, as the browser reads it.</summary>
        public const string Sources = Site + "source/";

        /// <summary>
        /// The folder of the JavaScript files in the repository: the first folder above the test's own that holds the solution.
        /// They are read from there, and not from the build output.
        /// </summary>
        public static readonly string TestFolder = Path.Combine(Repository(), "tests", "Web.Tests", "js");

        /// <summary>
        /// The folder of the window's committed page, its three files. It is built in batches (issue 1969), so between two of them it
        /// is older than its sources: a tab is given the page of <see cref="PageBuild.PageAsync"/>, never this one.
        /// </summary>
        public static readonly string CommittedPage = Path.Combine(Repository(), "platform", "mbi.window.web", "page");

        /// <summary>What the name of every profile's folder starts with.</summary>
        internal const string ProfileName = "mbi-web-tests-";

        /// <summary>
        /// What the owner's file of a profile ends with. It stands beside the folder, has its name, and is held open as long as its
        /// browser lives. Windows lets it go when the run ends in any way.
        /// </summary>
        internal const string OwnerName = ".owner";

        /// <summary>The folder the picture of a failed test is written to.</summary>
        public static readonly string PictureFolder = Path.Combine(AppContext.BaseDirectory, "pictures");

        // What a command, or the load of a page, gets as its limit when none is given.
        private static readonly TimeSpan Answer = TimeSpan.FromSeconds(20);
        private const string Ended = "Edge has ended.";

        // Whoever waits for an answer or an event, by what its message names: a command's id, or an event's method and tab.
        private readonly Dictionary<object, TaskCompletionSource<JsonObject>> waiting = new Dictionary<object, TaskCompletionSource<JsonObject>>();
        private readonly SemaphoreSlim sending = new SemaphoreSlim(1);
        private readonly object gate = new object();

        // The first error of a tab that no promise carried, as a listener or a timer threw it, by the tab's session.
        private readonly Dictionary<string, string> uncaught = new Dictionary<string, string>();

        private ClientWebSocket socket;
        private int nextId;
        private FileStream owner;
        private volatile bool ending;
        private bool ended;
        private Exception cause;

        /// <summary>Edge's process.</summary>
        internal Process Process { get; private set; }

        /// <summary>The folder Edge keeps its own files in. It is new for each Edge.</summary>
        internal string Profile { get; private set; }

        /// <summary>Builds the page from its sources, once for a test run, and starts Edge, so that every test of a class shares one.</summary>
        public async Task InitializeAsync()
        {
            await PageBuild.PageAsync();
            await Start(Program());
        }

        /// <summary>Starts the Edge whose program is <paramref name="edge"/>, and reads from it.</summary>
        internal async Task Start(string edge)
        {
            if (edge == null)
                throw new InvalidOperationException("The page tests need Microsoft Edge, and its App Paths registry entry names no program on this computer.");
            RemoveOldProfiles();
            Profile = Directory.CreateTempSubdirectory(ProfileName).FullName;
            owner = new FileStream(Profile + OwnerName, FileMode.Create, FileAccess.Write, FileShare.None);
            try
            {
                Process = Process.Start(new ProcessStartInfo(edge, new[]
                {
                    "--headless=new", "--remote-debugging-port=0", "--user-data-dir=" + Profile, "--no-first-run", "--disable-extensions",
                    "--disable-background-networking", "--log-level=3",
                    // Keep all four. With Edge's own checks on, Edge now and then took a page and never opened it: 5 of 16 runs,
                    // and none of 16 without them.
                    "--disable-features=msSmartScreenProtection", "--disable-client-side-phishing-detection",
                    "--disable-component-update", "--no-default-browser-check",
                    // Without these, Edge started by an administrator starts itself again under another process id. CI runs as one.
                    "--do-not-de-elevate", "--edge-skip-compat-layer-relaunch",
                    // Without it a tab behind another runs only when the computer has nothing else to do, and a case that puts a second
                    // tab in front waited seconds for its own page.
                    "--disable-renderer-backgrounding",
                    "about:blank",
                }));
                await ConnectAsync();
            }
            catch
            {
                // Nothing stays behind of an Edge that did not come as far as its socket. The first error is the one that goes
                // out: a second one, of the ending or of the folder, does not take its place.
                try
                {
                    if (Process != null)
                        await EndAsync();
                    await DeleteAsync();
                }
                catch (Exception)
                {
                }
                throw;
            }
        }

        /// <summary>
        /// Runs the test <paramref name="name"/> of <paramref name="file"/> in a tab of its own. A test that fails fails here
        /// with its error and a picture of its tab.
        /// </summary>
        public async Task Run(string file, string name, TimeSpan? limit = null)
        {
            string target = (string)(await Command("Target.createTarget", new JsonObject { ["url"] = "about:blank" }))["targetId"];
            string session = (string)(await Command("Target.attachToTarget", new JsonObject { ["targetId"] = target, ["flatten"] = true }))["sessionId"];
            bool passed = false;
            try
            {
                await Command("Page.enable", session: session);
                await Command("Fetch.enable", session: session);
                // Without Runtime.enable the binding's events never come.
                await Command("Runtime.enable", session: session);
                await Command("Runtime.addBinding", new JsonObject { ["name"] = "toBrowser" }, session);
                // So a tab has the same size on every computer.
                await Command("Emulation.setDeviceMetricsOverride",
                              new JsonObject { ["width"] = 1200, ["height"] = 900, ["deviceScaleFactor"] = 1, ["mobile"] = false }, session);

                Task<JsonObject> loaded = Event("Page.loadEventFired", session);
                await Command("Page.navigate", new JsonObject { ["url"] = Files + "run.html" }, session);
                await loaded;

                string failure = null;
                try
                {
                    JsonObject answer = await Command("Runtime.evaluate", new JsonObject
                    {
                        ["expression"] = $"import('./run.js').then(run => run.run({JsonSerializer.Serialize(file)}, {JsonSerializer.Serialize(name)}))",
                        ["awaitPromise"] = true,
                    }, session, limit);
                    if (answer["exceptionDetails"] != null)
                        failure = TextOf(answer["exceptionDetails"]);
                }
                catch (TimeoutException)
                {
                    failure = $"The test did not end in {(int)(limit ?? Answer).TotalSeconds} seconds.";
                }
                catch (InvalidOperationException e) when (e.Message != Ended)
                {
                    // Such as a page that went to another address. An Edge that ended goes out as it is.
                    failure = e.Message;
                }
                // Edge is being ended for the whole class: what this test met on the way is no fault of its own.
                if (ending)
                    throw new InvalidOperationException(Ended, cause);
                // A listener or a timer of the test may have thrown meanwhile. That fails a test whose own promise kept its
                // word, and is often the cause where the body then waited for what never came.
                string thrown;
                lock (gate)
                    uncaught.TryGetValue(session, out thrown);
                if (thrown != null)
                    failure = failure == null ? thrown : failure + Environment.NewLine + "Thrown outside the test's promise: " + thrown;
                if (failure != null)
                {
                    string picture = await PictureAsync(session, file, name);
                    Assert.Fail($"{file}, '{name}': {failure}{Environment.NewLine}{picture}");
                }
                passed = true;
            }
            finally
            {
                lock (gate)
                    uncaught.Remove(session);
                // The failure of the closing is let out only when nothing else is on its way out, so it takes no other's place.
                try
                {
                    await Command("Target.closeTarget", new JsonObject { ["targetId"] = target });
                }
                catch (Exception e) when (!passed && (e is InvalidOperationException || e is TimeoutException))
                {
                }
            }
        }

        /// <summary>
        /// Ends Edge and removes its folder. Windows can hold that folder after Edge has gone, and then a later run
        /// removes it. It does nothing when no process was started.
        /// </summary>
        public async Task DisposeAsync()
        {
            if (Process == null)
                return;
            try
            {
                await EndAsync();
            }
            finally
            {
                socket?.Dispose();
                await DeleteAsync();
            }
        }

        /// <summary>
        /// Removes the folders that Windows kept from earlier runs. Only a folder beside its owner's file is one of this class, and
        /// only when nobody holds that file has its browser gone: a run beside this one keeps its folder, however long it takes.
        /// </summary>
        internal static void RemoveOldProfiles()
        {
            foreach (string file in Directory.EnumerateFiles(Path.GetTempPath(), ProfileName + "*" + OwnerName))
            {
                try
                {
                    using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.Delete))
                    {
                        string folder = file.Substring(0, file.Length - OwnerName.Length);
                        if (Directory.Exists(folder))
                            Directory.Delete(folder, true);
                        // Last, so that a folder that is still held keeps its file, and a later run comes back to it.
                        File.Delete(file);
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // In use, or still held by Windows, or a run beside this one is removing it.
                }
            }
        }

        /// <summary>Edge's program as its App Paths entry names it, or null when this computer has none.</summary>
        internal static string Program()
        {
            const string entry = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe";
            using (RegistryKey machine = Registry.LocalMachine, user = Registry.CurrentUser)
            {
                foreach (RegistryKey root in new[] { machine, user })
                {
                    using (RegistryKey key = root.OpenSubKey(entry))
                    {
                        string program = key?.GetValue(null) as string;
                        if (program != null && File.Exists(program))
                            return program;
                    }
                }
            }
            return null;
        }

        private static string Repository()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "mbiXaddin.slnx")))
                folder = folder.Parent;
            if (folder == null)
                throw new InvalidOperationException("No folder above the test's own holds mbiXaddin.slnx.");
            return folder.FullName;
        }

        // Waits for the file Edge writes its port to, then connects to it and reads from it.
        private async Task ConnectAsync()
        {
            // With port 0 Edge picks a port and writes this file: the port, then a path. For a moment it is missing, locked or
            // half written, so an IOException is passed over until there are two lines.
            string[] lines = null;
            for (var watch = Stopwatch.StartNew(); lines == null; await Task.Delay(50))
            {
                if (watch.Elapsed >= Answer)
                    throw new TimeoutException("Edge wrote no port in 20 seconds.");
                try
                {
                    lines = File.ReadAllLines(Path.Combine(Profile, "DevToolsActivePort"));
                    lines = lines.Length < 2 ? null : lines;
                }
                catch (IOException)
                {
                }
            }
            socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri("ws://127.0.0.1:" + lines[0] + lines[1]), CancellationToken.None);
            _ = ReadAsync();
        }

        // Sends one command to Edge, with the tab's session when it is for one tab, and gives its result.
        internal async Task<JsonObject> Command(string method, JsonObject parameters = null, string session = null, TimeSpan? limit = null)
        {
            var id = Interlocked.Increment(ref nextId);
            var message = new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters ?? new JsonObject() };
            if (session != null)
                message["sessionId"] = session;

            TaskCompletionSource<JsonObject> done = Enlist(id);
            try
            {
                await SendAsync(message);
                return await Within(done.Task, limit ?? Answer, method);
            }
            catch (TimeoutException) when (ending)
            {
                throw new InvalidOperationException(Ended, cause);
            }
            finally
            {
                Remove(id);
            }
        }

        // Gives the next event of that method in that tab.
        private async Task<JsonObject> Event(string method, string session)
        {
            object key = method + " " + session;
            TaskCompletionSource<JsonObject> done = Enlist(key);
            try
            {
                return await Within(done.Task, Answer, method);
            }
            finally
            {
                Remove(key);
            }
        }

        // Puts a waiter on the list before there is a look at whether Edge has ended, or one can slip between the two.
        private TaskCompletionSource<JsonObject> Enlist(object key)
        {
            var done = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gate)
            {
                waiting.Add(key, done);
                if (ended)
                    done.TrySetException(new InvalidOperationException(Ended, cause));
            }
            return done;
        }

        // Takes a waiter off the list, and gives it.
        private TaskCompletionSource<JsonObject> Remove(object key)
        {
            lock (gate)
            {
                waiting.TryGetValue(key, out TaskCompletionSource<JsonObject> done);
                waiting.Remove(key);
                return done;
            }
        }

        private static async Task<JsonObject> Within(Task<JsonObject> task, TimeSpan limit, string what)
        {
            using (var cancel = new CancellationTokenSource(limit))
            {
                try
                {
                    return await task.WaitAsync(cancel.Token);
                }
                catch (OperationCanceledException)
                {
                    throw new TimeoutException($"Edge did not answer {what} in {(int)limit.TotalSeconds} seconds.");
                }
            }
        }

        private async Task SendAsync(JsonObject message)
        {
            // Made here, before the try below. A text that is no good UTF-16, as half of a surrogate pair, throws here, and
            // is then the error of the test that asked. In the try it would be taken for a dead socket, and Edge would end
            // for the whole class.
            byte[] bytes = Encoding.UTF8.GetBytes(message.ToJsonString());
            // A ClientWebSocket takes one send at a time.
            await sending.WaitAsync();
            try
            {
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception e) when (e is WebSocketException || e is InvalidOperationException || e is OperationCanceledException)
            {
                End();
                throw new InvalidOperationException(Ended, e);
            }
            finally
            {
                sending.Release();
            }
        }

        // Reads until the socket closes or fails. Then Edge has ended, and whoever waits is told so at once.
        private async Task ReadAsync()
        {
            try
            {
                var buffer = new byte[1 << 16];
                for (;;)
                {
                    using (var message = new MemoryStream())
                    {
                        ValueWebSocketReceiveResult part;
                        do
                        {
                            // One answer can come in several parts.
                            part = await socket.ReceiveAsync(new Memory<byte>(buffer), CancellationToken.None);
                            if (part.MessageType == WebSocketMessageType.Close)
                                return;
                            message.Write(buffer, 0, part.Count);
                        }
                        while (!part.EndOfMessage);
                        Take(Encoding.UTF8.GetString(message.ToArray()));
                    }
                }
            }
            catch (Exception e)
            {
                cause = e;
            }
            finally
            {
                End();
            }
        }

        // Tells whoever waits at once, and each one that comes later sees the flag.
        private void End()
        {
            List<TaskCompletionSource<JsonObject>> all;
            lock (gate)
            {
                ended = true;
                all = waiting.Values.ToList();
                waiting.Clear();
            }
            foreach (TaskCompletionSource<JsonObject> done in all)
                done.TrySetException(new InvalidOperationException(Ended, cause));
        }

        // Takes one message of Edge: the answer to a command, or an event of a tab.
        private void Take(string text)
        {
            JsonObject message = JsonNode.Parse(text).AsObject();
            if (message["id"] is JsonValue id)
            {
                TaskCompletionSource<JsonObject> answer = Remove((int)id);
                if (message["error"] != null)
                    // Once Edge is being ended, a tab or a session that it no longer knows is only a sign of that.
                    answer?.TrySetException(new InvalidOperationException(ending ? Ended : (string)message["error"]["message"]));
                else
                    answer?.TrySetResult(message["result"]?.AsObject() ?? new JsonObject());
                return;
            }

            string method = (string)message["method"], session = (string)message["sessionId"];
            JsonObject parameters = message["params"]?.AsObject() ?? new JsonObject();
            lock (gate)
            {
                // An error that no promise carries. The first of a tab is the one that fails its test.
                if (method == "Runtime.exceptionThrown" && !uncaught.ContainsKey(session))
                    uncaught[session] = TextOf(parameters["exceptionDetails"]);
                if (waiting.TryGetValue(method + " " + session, out TaskCompletionSource<JsonObject> listener))
                    listener.TrySetResult(parameters);
            }
            // Not awaited: the reader has to read their answers.
            if (method == "Fetch.requestPaused")
                _ = ServeAsync(session, parameters);
            if (method == "Runtime.bindingCalled")
                _ = ForwardAsync(session, (string)parameters["payload"]);
        }

        // What a tab asks for: the files of the tests and of the page, and nothing else. There is no web server.
        private async Task ServeAsync(string session, JsonObject request)
        {
            try
            {
                var answer = new JsonObject { ["requestId"] = (string)request["requestId"] };
                string file = FileOf((string)request["request"]["url"]);
                if (file == null)
                {
                    answer["errorReason"] = "BlockedByClient";
                    await Command("Fetch.failRequest", answer, session);
                    return;
                }
                bool there = File.Exists(file);
                byte[] bytes = there ? await BytesAsync(file) : null;
                if (there && bytes == null)
                {
                    // Held by another program for two seconds: the page is told now, and not left waiting.
                    answer["errorReason"] = "Failed";
                    await Command("Fetch.failRequest", answer, session);
                    return;
                }
                answer["responseCode"] = there ? 200 : 404;
                // A module with another type than text/javascript does not run.
                answer["responseHeaders"] = new JsonArray(new JsonObject { ["name"] = "Content-Type", ["value"] = TypeOf(file) });
                answer["body"] = there ? Convert.ToBase64String(bytes) : "";
                await Command("Fetch.fulfillRequest", answer, session);
            }
            catch (Exception e) when (e is InvalidOperationException || e is TimeoutException)
            {
            }
        }

        // The file's bytes, read with whatever share another program leaves: an editor, a build or a virus scanner can have
        // the file open for writing. Null when it could not be read for two seconds.
        private static async Task<byte[]> BytesAsync(string file)
        {
            for (var watch = Stopwatch.StartNew(); ; await Task.Delay(50))
            {
                try
                {
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        return copy.ToArray();
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (watch.Elapsed >= TimeSpan.FromSeconds(2))
                        return null;
                }
            }
        }

        // The file an address stands for: the tests' files under TestFolder, the page's sources, the page as they build it, an
        // empty text for a path that leaves its folder, or null for any other address.
        private static string FileOf(string address)
        {
            string folder, path;
            if (address.StartsWith(Files, StringComparison.Ordinal))
            {
                folder = TestFolder;
                path = address.Substring(Files.Length);
            }
            else if (address.StartsWith(Sources, StringComparison.Ordinal))
            {
                folder = Path.Combine(PageBuild.AppFolder, "src");
                path = address.Substring(Sources.Length);
            }
            else if (address.StartsWith(Site, StringComparison.Ordinal))
            {
                folder = PageBuild.BuiltPage;
                path = address.Substring(Site.Length);
            }
            else
                return null;
            string file = Path.GetFullPath(Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar)));
            return file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? file : "";
        }

        private static string TypeOf(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".html": return "text/html";
                case ".js": return "text/javascript";
                case ".css": return "text/css";
                default: return "application/octet-stream";
            }
        }

        // What a test asks the browser for: the command goes to the test's own tab, and the test is told how it went.
        private async Task ForwardAsync(string session, string payload)
        {
            try
            {
                JsonObject asked = JsonNode.Parse(payload).AsObject();
                string refusal = null;
                JsonObject result = null;
                try
                {
                    // A clone: a node that is still part of the message asked cannot sit in a second one.
                    result = await Command((string)asked["method"], asked["fields"]?.DeepClone().AsObject(), session);
                }
                catch (Exception e) when (e is InvalidOperationException || e is TimeoutException)
                {
                    refusal = e.Message;
                }
                await Command("Runtime.evaluate",
                              new JsonObject { ["expression"] = $"fromBrowser({(int)asked["id"]}, {JsonSerializer.Serialize(refusal)}, {JsonSerializer.Serialize(result)})" }, session);
            }
            catch (Exception e) when (e is InvalidOperationException || e is TimeoutException)
            {
            }
        }

        // What a test failed with. Only a missing exceptionDetails means passed: throw undefined has neither part, and fails too.
        private static string TextOf(JsonNode details)
        {
            JsonObject exception = details["exception"]?.AsObject();
            JsonNode value = exception?["description"] ?? exception?["value"];
            if (value == null)
                return "undefined";
            try
            {
                return value.GetValueKind() == JsonValueKind.String ? (string)value : value.ToJsonString();
            }
            catch (InvalidOperationException)
            {
                // A text with half of a surrogate pair is no .NET text: it is given as Edge wrote it. An exception here would
                // leave the reader, and Edge would end for the whole class.
                return value.GetValue<JsonElement>().GetRawText();
            }
        }

        // Takes a picture of the tab while it still exists, and gives the line that names it. Whatever goes wrong with the
        // picture is a line of its own: the test's own error is on its way out, and must not be hidden by it.
        private async Task<string> PictureAsync(string session, string file, string name)
        {
            char[] letters = (file + " " + name + ".png").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray();
            string path = Path.Combine(PictureFolder, new string(letters));
            try
            {
                JsonObject shot = await Command("Page.captureScreenshot", session: session, limit: TimeSpan.FromSeconds(3));
                Directory.CreateDirectory(PictureFolder);
                File.WriteAllBytes(path, Convert.FromBase64String((string)shot["data"]));
                return "Picture: " + path;
            }
            catch (TimeoutException)
            {
                return "No picture: the page no longer answers.";
            }
            catch (Exception e) when (e is InvalidOperationException || e is IOException || e is UnauthorizedAccessException)
            {
                return "No picture: " + e.Message;
            }
        }

        // Asks Edge to end, and ends it itself when it does not. Windows ends the parts of Edge with it.
        private async Task EndAsync()
        {
            ending = true;
            // Not killed at once: Windows can keep the files of a killed Edge locked for 10 seconds and more, and its folder stays.
            try
            {
                if (socket != null)
                    await Command("Browser.close", limit: TimeSpan.FromSeconds(5));
            }
            catch (Exception e) when (e is InvalidOperationException || e is TimeoutException)
            {
            }
            if (!await ExitsIn(TimeSpan.FromSeconds(5)))
            {
                try
                {
                    // By its process id only, never by its name: the user's own Edge is open.
                    Process.Kill(entireProcessTree: true);
                }
                catch (AggregateException)
                {
                    // One of them had just gone by itself.
                }
                await ExitsIn(TimeSpan.FromSeconds(20));
            }
        }

        private async Task<bool> ExitsIn(TimeSpan limit)
        {
            using (var cancel = new CancellationTokenSource(limit))
            {
                try
                {
                    await Process.WaitForExitAsync(cancel.Token);
                    return true;
                }
                catch (OperationCanceledException)
                {
                    return false;
                }
            }
        }

        // Windows can keep the files locked with no process left that holds them: 2 seconds on a quiet computer, and over 30 on a
        // busy one (#2049). There is nothing more to end then, so after 10 seconds the folder is left to RemoveOldProfiles.
        private async Task DeleteAsync()
        {
            await DeleteAsync(Profile);
            owner?.Dispose();
            if (!Directory.Exists(Profile))
                File.Delete(Profile + OwnerName);
        }

        private static async Task DeleteAsync(string folder)
        {
            for (var watch = Stopwatch.StartNew(); ; await Task.Delay(100))
            {
                try
                {
                    Directory.Delete(folder, true);
                    return;
                }
                catch (DirectoryNotFoundException) when (!Directory.Exists(folder))
                {
                    // It is gone already: after a Start that failed, xunit still disposes the browser. A folder inside it that
                    // went meanwhile gives the same exception, and then the next turn deletes the rest.
                    return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (watch.Elapsed >= TimeSpan.FromSeconds(10))
                        return;
                }
            }
        }
    }
}

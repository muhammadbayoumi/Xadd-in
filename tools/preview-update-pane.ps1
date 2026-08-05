# preview-update-pane.ps1 -- opens the REAL mandatory-update task pane in a window, so you can look at
# it without publishing a manifest with isRequired:true and forcing an update on yourself.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\preview-update-pane.ps1
#
# Windows PowerShell, NOT pwsh 7. The add-in is .NET Framework 4.8; pwsh 7 runs on .NET 8 and would
# both compile this harness against the wrong reference assemblies and fail to load the DLL.
#
# It loads SimpleUpdateView out of the compiled mbiXaddin.dll by reflection -- it is the same control
# Excel shows, not a copy of it. Build the project first (Debug or Release); the script finds the DLL.
#
# Pick a pane height and a release-notes case on the left; the pane redraws on the right. The status
# line reports what the content actually needs versus what is visible, and whether a scrollbar is up.
#
# ASCII-only on purpose: Windows PowerShell 5.1 reads .ps1 as ANSI when there is no BOM, and non-ASCII
# inside string literals turns into mojibake that breaks the parser with misleading errors.

# -Screenshot <path> renders the window to a PNG and exits instead of opening it. Useful for pasting
# the pane into a message, and for checking the harness still works without a display.
#
# -Notes / -Height pick the starting case. In screenshot mode they decide what gets captured, so a
# specific case can be reproduced from a command line instead of described in words.
#   -Notes  0 none | 1 short | 2 the real 1.0.1.73 notes | 3 eight bullets
#   -Height 380 | 420 | 490 | 700
param(
    [string]$Screenshot,
    [ValidateRange(0, 3)][int]$Notes = 2,
    [ValidateSet(380, 420, 490, 700)][int]$Height = 490
)

$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSEdition -eq 'Core') {
    Write-Host ''
    Write-Host '  Run this with Windows PowerShell, not pwsh 7.' -ForegroundColor Yellow
    Write-Host '  The add-in targets .NET Framework 4.8; pwsh 7 runs on .NET 8 and cannot load it.' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '    powershell.exe -ExecutionPolicy Bypass -File tools\preview-update-pane.ps1' -ForegroundColor Cyan
    Write-Host ''
    exit 1
}

$root = Split-Path -Parent $PSScriptRoot
$candidates = @(
    (Join-Path $root 'mbiXaddin\bin\Debug\mbiXaddin.dll'),
    (Join-Path $root 'mbiXaddin\bin\Release\mbiXaddin.dll')
)
$dll = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $dll) {
    Write-Host ''
    Write-Host '  mbiXaddin.dll not found. Build the project first, then run this again.' -ForegroundColor Yellow
    Write-Host '  Looked in:' -ForegroundColor DarkGray
    $candidates | ForEach-Object { Write-Host ("    " + $_) -ForegroundColor DarkGray }
    Write-Host ''
    exit 1
}

$dllDir = Split-Path -Parent $dll
$built = (Get-Item $dll).LastWriteTime

Write-Host ''
Write-Host ('  using ' + $dll) -ForegroundColor DarkGray
Write-Host ('  built ' + $built) -ForegroundColor DarkGray

# A preview of a stale DLL is worse than no preview: it looks authoritative and shows old code. Any
# source file newer than the build means you would be judging something you are no longer running.
$newer = Get-ChildItem (Join-Path $root 'mbiXaddin') -Recurse -Filter *.cs -File |
         Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and $_.LastWriteTime -gt $built }

if ($newer) {
    Write-Host ''
    Write-Host ('  STALE: ' + $newer.Count + ' source file(s) are newer than this build.') -ForegroundColor Yellow
    $newer | Sort-Object LastWriteTime -Descending | Select-Object -First 5 |
        ForEach-Object { Write-Host ('    ' + $_.Name + '  ' + $_.LastWriteTime) -ForegroundColor DarkGray }
    Write-Host ''
    Write-Host '  Rebuild first, or you are previewing code you are not running:' -ForegroundColor Yellow
    Write-Host '    Build the mbiXaddin project in Visual Studio (Debug), then run this again.' -ForegroundColor Cyan
    Write-Host ''
    exit 1
}

Write-Host ''

$source = @'
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

public static class UpdatePanePreview
{
    static string _dir;
    static Type _resultType;
    static Type _viewType;

    static Panel _stage;
    static Label _status;
    static ComboBox _notes;
    static ComboBox _height;
    static TextBox _version;
    static Control _pane;

    // The pane width UpdatePromptService actually requests when it opens the view.
    const int PaneWidth = 350;

    static string _shot;
    static int _notesIndex;
    static int _heightIndex;

    public static void Run(string dir, string screenshotPath, int notesIndex, int heightIndex)
    {
        _dir = dir;
        _shot = screenshotPath;
        _notesIndex = notesIndex;
        _heightIndex = heightIndex;
        var t = new System.Threading.Thread(delegate() { RunCore(); });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
        t.Join();
    }

    static void RunCore()
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
        {
            string p = Path.Combine(_dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Assembly asm = Assembly.LoadFrom(Path.Combine(_dir, "mbiXaddin.dll"));
        _resultType = asm.GetType("mbiXaddin.Infrastructure.Update.UpdateCheckResult", true);
        _viewType = asm.GetType("mbiXaddin.UI.TaskPane.Views.SimpleUpdateView", true);

        var form = new Form();
        form.Text = "Mandatory-update pane - live preview";
        form.ClientSize = new Size(760, 760);
        form.StartPosition = FormStartPosition.CenterScreen;
        form.BackColor = Color.FromArgb(243, 243, 243);
        form.Font = new Font("Segoe UI", 9F);

        // ---- left: controls ----
        var side = new Panel();
        side.Dock = DockStyle.Left;
        side.Width = 300;
        side.Padding = new Padding(16);

        int y = 16;
        y = AddHeading(side, "Release notes the server sent", y);
        _notes = new ComboBox();
        _notes.DropDownStyle = ComboBoxStyle.DropDownList;
        _notes.SetBounds(16, y, 260, 24);
        _notes.Items.AddRange(new object[] {
            "(none - server sent nothing)",
            "short - one line",
            "real - the 1.0.1.73 notes",
            "very long - eight bullets"
        });
        _notes.SelectedIndex = _notesIndex;
        _notes.SelectedIndexChanged += delegate { Rebuild(); };
        side.Controls.Add(_notes);
        y += 40;

        y = AddHeading(side, "Task pane height", y);
        _height = new ComboBox();
        _height.DropDownStyle = ComboBoxStyle.DropDownList;
        _height.SetBounds(16, y, 260, 24);
        _height.Items.AddRange(new object[] {
            "380 - short pane (content did not fit before)",
            "420 - short pane (content did not fit before)",
            "490 - typical 1366x768 laptop",
            "700 - tall monitor"
        });
        _height.SelectedIndex = _heightIndex;
        _height.SelectedIndexChanged += delegate { Rebuild(); };
        side.Controls.Add(_height);
        y += 40;

        y = AddHeading(side, "Version the server offers", y);
        _version = new TextBox();
        _version.SetBounds(16, y, 260, 24);
        _version.Text = "1.0.1.75";
        _version.TextChanged += delegate { Rebuild(); };
        side.Controls.Add(_version);
        y += 44;

        var note = new Label();
        note.SetBounds(16, y, 260, 300);
        note.ForeColor = Color.FromArgb(90, 90, 90);
        note.Text =
            "What to look for:\r\n\r\n" +
            "1. The heading reads the SAME words as the ribbon button you are told to click.\r\n\r\n" +
            "2. The instruction wraps inside the card instead of losing its last letters.\r\n\r\n" +
            "3. The sentence explaining that every feature is disabled shows in ALL four notes cases, " +
            "including when the server sent notes.\r\n\r\n" +
            "4. At 380 and 420 a scrollbar appears rather than cutting the notes off.";
        side.Controls.Add(note);

        _status = new Label();
        _status.Dock = DockStyle.Bottom;
        _status.Height = 56;
        _status.Padding = new Padding(16, 8, 8, 8);
        _status.ForeColor = Color.FromArgb(40, 40, 40);
        side.Controls.Add(_status);

        // ---- right: the real control ----
        _stage = new Panel();
        _stage.Dock = DockStyle.Fill;
        _stage.Padding = new Padding(24);
        _stage.BackColor = Color.FromArgb(230, 230, 230);

        form.Controls.Add(_stage);
        form.Controls.Add(side);

        if (!string.IsNullOrEmpty(_shot))
        {
            // Show and pump once so layout actually runs -- an unshown control never lays out, and
            // every measurement below would read zero.
            form.Show();
            Application.DoEvents();
            Rebuild();
            Application.DoEvents();
            using (var bmp = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                bmp.Save(_shot);
            }
            Console.WriteLine("  saved " + _shot);
            Console.WriteLine("  " + _status.Text.Replace("\r\n", " | "));
            form.Close();
            return;
        }

        Rebuild();
        Application.Run(form);
    }

    static int AddHeading(Control parent, string text, int y)
    {
        var l = new Label();
        l.SetBounds(16, y, 260, 20);
        l.Text = text;
        l.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        parent.Controls.Add(l);
        return y + 22;
    }

    static string NotesFor(int index)
    {
        if (index == 0) return null;
        if (index == 1) return "- One small fix.";
        if (index == 2)
            return "- The Egypt and Gulf ribbon tabs are hidden for now.\r\n" +
                   "- Two data-button states that were showing the wrong icon now have their own.\r\n" +
                   "- Icon preloading accepts a whole folder, not only single files.";
        string s = "";
        for (int i = 1; i <= 8; i++)
            s += "- Change number " + i + " in this release, written long enough to wrap onto a second line.\r\n";
        return s.TrimEnd();
    }

    static int HeightFor(int index)
    {
        int[] h = { 380, 420, 490, 700 };
        return h[index];
    }

    static void Rebuild()
    {
        if (_pane != null)
        {
            _stage.Controls.Remove(_pane);
            _pane.Dispose();
            _pane = null;
        }

        object result = Activator.CreateInstance(_resultType);
        _resultType.GetProperty("NewVersion").SetValue(result, _version.Text, null);
        string notes = NotesFor(_notes.SelectedIndex);
        if (notes != null)
            _resultType.GetProperty("ReleaseNotes").SetValue(result, notes, null);

        // logger is null on purpose: the view must not need one to render.
        var view = (UserControl)Activator.CreateInstance(_viewType, new object[] { result, null });
        int paneHeight = HeightFor(_height.SelectedIndex);
        view.SetBounds(24, 24, PaneWidth, paneHeight);
        view.BorderStyle = BorderStyle.FixedSingle;

        _stage.Controls.Add(view);
        _pane = view;
        view.PerformLayout();
        Application.DoEvents();

        // Measure the inner stack, not the outer panel: a Dock=Fill AutoSize panel is pinned to the
        // client height and always reports that it fits while its children are cut off inside it.
        //
        // Deliberately NOT counting the view's bottom Padding. Padding is breathing room, and clipping
        // it hides nothing a reader needs. Counting it produced a confident "CONTENT HIDDEN" on a 420px
        // pane whose every line was in fact fully visible -- the overflow was exactly the 24px padding.
        // A measurement that cries wolf is worse than none, because it gets acted on.
        int content = 0;
        if (view.Controls.Count > 0)
        {
            Control stack = view.Controls[0];
            foreach (Control c in stack.Controls)
                content = Math.Max(content, c.Bottom + c.Margin.Bottom);
            content += stack.Top - view.AutoScrollPosition.Y;
        }

        int visible = view.ClientSize.Height;
        bool scroll = view.VerticalScroll.Visible;
        bool reachable = content <= visible || scroll;

        _status.Text =
            "content needs " + content + " px, visible " + visible + " px\r\n" +
            "scrollbar: " + (scroll ? "yes" : "no") + "   -   " +
            (reachable ? "all content reachable" : "CONTENT HIDDEN WITH NO WAY TO REACH IT");
        _status.ForeColor = reachable ? Color.FromArgb(20, 100, 40) : Color.FromArgb(170, 30, 30);
    }
}
'@

Add-Type -TypeDefinition $source -ReferencedAssemblies 'System.Windows.Forms', 'System.Drawing' | Out-Null

$heightIndex = @{ 380 = 0; 420 = 1; 490 = 2; 700 = 3 }[$Height]
[UpdatePanePreview]::Run($dllDir, $Screenshot, $Notes, $heightIndex)

# Compiles, on net8.0 and with no UI, the layers of section 5 from today's files. A file that fails for a missing type is dropped and listed.
# Run: python -X utf8 noui.py <an empty folder> <the repository>
import glob, os, re, subprocess, sys

W, R = sys.argv[1] + "/", sys.argv[2]
P, U = R + "/platform/mbi.platform/", R + "/modules/rebarx/mbi.rebarx.ui/"
CORE = R + "/modules/rebarx/mbi.rebarx.core/mbi.rebarx.core.csproj"
WINDOW = R + "/platform/mbi.window.core/mbi.window.core.csproj"
os.makedirs(W, exist_ok=True)


def src(p): return open(p, encoding="utf-8-sig").read()


def files(d):
    found = (f.replace("\\", "/") for f in glob.glob(d + "**/*.cs", recursive=True))
    return sorted(f for f in found if "/obj/" not in f and "/bin/" not in f)


def write(name, text):
    open(W + name, "w", encoding="utf-8").write(text)
    return W + name


# Task 1: the Validator with no dispatcher. One lock covers a change, a start, a stop and a result; Changed is raised after it.
v = src(P + "Validation/Validator.cs")
for a, b in ((", IShellDispatcher dispatcher,", ","), ("            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));\n", ""),
             ("private readonly IShellDispatcher _dispatcher;", "private readonly object _gate = new object();"),
             ("done => _dispatcher.Post(() => Finish(run, snapshot, stageOne, done))", "done =>\n            {\n                FindingsChanged changed;\n                lock (_gate) changed = Finish(run, snapshot, stageOne, done);\n"
              "                if (changed != null) Changed?.Invoke(this, changed);\n            }"),
             ("private void Finish(", "private FindingsChanged Finish("), ("return;   // Dispose and", "return null;   // Dispose and"),
             ("            Changed?.Invoke(this, changed);\n        }\n", "            return changed;\n        }\n")):
    assert v.replace("\r\n", "\n").count(a) == 1, a
    v = v.replace("\r\n", "\n").replace(a, b)
for head in ("        public void Start()\n        {\n", "        public void Dispose()\n        {\n", "        private void OnModelChanged(object sender, ModelChange change)\n        {\n",
             "                _wait = null;\n                Run();\n"):
    assert v.count(head) == 1, head
    if head.endswith("Run();\n"):
        v = v.replace(head, "                lock (_gate) { _wait = null; Run(); }\n")
        continue
    body = v.index(head) + len(head)
    end = v.index("\n        }\n", body)
    v = v[:body] + "            lock (_gate)\n            {\n" + v[body:end] + "\n            }" + v[end:]
validator = write("Validator.cs", v)
# Two names that window files hold today, for the project, and two for the pages. Stand-ins for this proof only.
project_names = write("project_names.cs", """namespace mbi.rebarx.ui
{
    internal static class RebarXContent { internal static string SectionOf(string tableId) => null; }
    internal static class RebarXModule { internal static System.Version Version => null; }
}
""")
page_names = write("page_names.cs", """namespace mbi.rebarx.ui
{
    internal static class TableEditor { public const string GeneralNumberFormat = "0.##########"; public const string WholeNumberFormat = "0"; }
}
""")


# TableHeaders is internal to mbi.platform today, and the pages read it.
visible = write("visible.cs", '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("mbi.rebarx.ui")]\n'
                '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("mbi.rebarx.pages")]\n'
                '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("mbi.drawing.core")]')


def build(folder, assembly, items, refs, extra, exe=False):
    os.makedirs(W + folder, exist_ok=True)
    body = "".join(f'<Compile Include="{f}" />' for f in items) + "".join(f'<ProjectReference Include="{x}" />' for x in refs) + extra
    path = f"{W}{folder}/{folder}.csproj"
    open(path, "w", encoding="utf-8").write(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
        "<EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings>"
        f"<AssemblyName>{assembly}</AssemblyName>{'<OutputType>Exe</OutputType>' if exe else ''}</PropertyGroup><ItemGroup>{body}</ItemGroup></Project>")
    out = subprocess.run(["dotnet", "build", path, "-v", "q", "-nologo", "-clp:NoSummary"], capture_output=True, text=True,
                         encoding="utf-8", errors="replace").stdout
    return sorted(set(re.findall(r"^(.*?\.cs)\((\d+),\d+\): error (\w+): (.*?) \[", out, re.M))), " error " in out, out


def layer(folder, assembly, items, fixed=(), refs=(), extra=""):
    items, dropped = list(items), {}
    while True:
        errors, failed, out = build(folder, assembly, list(fixed) + items, refs, extra)
        bad = {}
        for f, line, code, text in errors:
            bad.setdefault(f.replace("\\", "/").lower(), f"{code} line {line}: {text[:90]}")
        cut = [i for i in items if i.lower() in bad]
        if not cut:
            state = "FAILED " + str(list(bad.items())[:4]) + out[-300:] if failed else "0 errors"
            print(f"{folder}: {len(items)} files, {sum(src(f).count(chr(10)) for f in items)} lines, {state}")
            for f, why in dropped.items(): print("   left out:", f.replace(P, "").replace(U, ""), why)
            return items
        for i in cut: dropped[i] = bad[i.lower()]
        items = [i for i in items if i not in cut]


editing = [f for f in files(P + "Editing/") + files(P + "Validation/") if not f.endswith("/Validation/Validator.cs")]
five = [P + x for x in ("Hosting/IContentHasher.cs", "Modules/IModuleLog.cs", "Modules/ResultSheetsWrite.cs", "EntityRef.cs", "TableEntities.cs")]
layer("project", "mbi.project.core", [validator] + editing + five, [visible])
errors, failed, out = build("order", "order", [os.path.join(os.path.dirname(os.path.abspath(__file__)), "order.cs")], [W + "project/project.csproj"], "", exe=True)
print("order of the checks, with no dispatcher:", errors[:4] or (out[-300:] if failed else ""))
if not failed: print(subprocess.run(["dotnet", glob.glob(W + "order/bin/*/net8.0/order.dll")[0]], capture_output=True, text=True).stdout.rstrip())
drawing = [f for f in files(P + "Drawing/") if "System.Windows.Forms" not in src(f)]
print("   Drawing/ holds", len(files(P + "Drawing/")), "files")
layer("drawing", "mbi.drawing.core", drawing, [visible], [W + "project/project.csproj"])
data = [P + "Window/" + x for x in ("RecordSection.cs", "Table/TableEditorParts.cs")]
data = [f if os.path.exists(f) else next(g for g in files(P + "Window/") if g.endswith("/" + f.rsplit("/", 1)[1])) for f in data]
pages = [U + "RebarXDerived.cs", U + "RebarXSettings.cs"]
window = r"System\.Windows\.Forms|mbi\.window\.core|WorkbookRef|IWorkbookTable|IResultSheets"
half = [f for f in files(U) if f not in pages and not re.search(window, src(f))]
approved = f'<EmbeddedResource Include="{U}Settings/Approved.xml" LogicalName="RebarX.Settings.Approved.xml" />'
print("   mbi.rebarx.ui holds", len(files(U)), "files")
kept = layer("rebarx_project", "mbi.rebarx.ui", half, [project_names, visible], [W + "project/project.csproj", W + "drawing/drawing.csproj", CORE], approved)
layer("rebarx_pages", "mbi.rebarx.pages", data + pages, [page_names], [W + "project/project.csproj", W + "drawing/drawing.csproj", W + "rebarx_project/rebarx_project.csproj", CORE, WINDOW])
print("   stay for the pages and the view to share:", " ".join(f.replace(U, "") for f in files(U) if f not in kept + pages))

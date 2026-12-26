# Which files of mbi.platform/Drawing and of mbi.rebarx.ui build on net8.0 with no UI. It drops each file that fails for a missing type and lists them.
# Run: python -X utf8 noui.py <an empty folder> <the repository> names   (without 'names': with none of the four small names moved)
import glob,os,re,subprocess,sys
S,R=sys.argv[1:3]; tf='net8.0'; P=R+'/platform/mbi.platform/'; U=R+'/modules/rebarx/mbi.rebarx.ui/'; W=S+'/'
os.makedirs(W,exist_ok=True)
def src(p): return open(p,encoding='utf-8-sig').read()
def files(d): return sorted(f.replace('\\','/') for f in glob.glob(d+'**/*.cs',recursive=True) if '/obj/' not in f.replace('\\','/') and '/bin/' not in f.replace('\\','/'))
base=[f for f in files(P+'Editing/')+files(P+'Validation/') if not f.endswith('/Validation/Validator.cs')]+[W+'Validator.cs']+[P+x for x in ('Hosting/IContentHasher.cs','Modules/IModuleLog.cs','Modules/IUiDispatcher.cs','Modules/ResultSheetsWrite.cs','EntityRef.cs','TableEntities.cs')]
# Task 1 gives the Validator IUiDispatcher in place of IShellDispatcher.
open(W+'Validator.cs','w',encoding='utf-8').write(src(P+'Validation/Validator.cs').replace('IShellDispatcher','IUiDispatcher'))
open(W+'names.cs','w',encoding='utf-8').write('''// The four small names that hold seven results files and two more back. Stand-ins for the compile proof only.
namespace mbi.rebarx.ui
{
    internal static class RebarXContent { internal static string SectionOf(string tableId) => null; }
    internal static class RebarXModule { internal static System.Version Version => null; }
    internal static class TableEditor { public const string GeneralNumberFormat = "0.##########"; public const string WholeNumberFormat = "0"; }
}
''')
def build(name,items,refs,extra=''):
    asm={'platform':'mbi.platform','rebarx':'mbi.rebarx.ui'}[name]
    d=W+name+'/'; os.makedirs(d,exist_ok=True)
    open(d+name+'.csproj','w',encoding='utf-8').write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>'+tf+'</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings><AssemblyName>'+asm+'</AssemblyName></PropertyGroup><ItemGroup>'+''.join(f'<Compile Include="{f}" />' for f in items)+''.join(f'<ProjectReference Include="{x}" />' for x in refs)+extra+'</ItemGroup></Project>')
    o=subprocess.run(['dotnet','build',d+name+'.csproj','-v','q','-nologo','-clp:NoSummary'],capture_output=True,text=True,encoding='utf-8',errors='replace').stdout
    return sorted(set(re.findall(r'^(.*?\.cs)\((\d+),\d+\): error (\w+): (.*?) \[',o,re.M))),o
def shake(name,items,fixed,refs,extra=''):
    dropped={}
    for turn in range(12):
        errs,o=build(name,fixed+items,refs,extra)
        if not errs: print(f'{name}: {len(items)} files build, {len(dropped)} dropped', 'OK' if ' error ' not in o else o[-600:]); return items,dropped
        bad={}
        for f,l,c,m in errs:
            f=f.replace('\\','/'); bad.setdefault(next((i for i in items if i.lower()==f.lower()),f),f'{c} line {l}: {m[:110]}')
        cut=[i for i in items if i in bad]
        if not cut: print(name,'stuck',list(bad.items())[:5]); return items,dropped
        for i in cut: dropped[i]=bad[i]
        items=[i for i in items if i not in bad]
draw=[f for f in files(P+'Drawing/') if not re.search(r'System\.Windows\.Forms',src(f))]+[f for f in files(P+'Window/') if not re.search(r'System\.Windows\.Forms|mbi\.window\.core',src(f))]
print('drawing and window folders, candidates:',len(draw))
kept,d1=shake('platform',draw,base,[])
for k,v in d1.items(): print('  dropped',k.replace(P,''),v)
print('  from Drawing:',len([f for f in kept if '/Drawing/' in f]),'from Window:',' '.join(os.path.basename(f) for f in kept if '/Window/' in f))
print('  lines moved:',sum(src(f).count('\n') for f in kept))
allu=files(U); ui=[f for f in allu if not re.search(r'System\.Windows\.Forms|mbi\.window\.core|WorkbookRef|IWorkbookTable|IResultSheets',src(f))]
print('rebarx.ui:',len(allu),'candidates:',len(ui))
k2,d2=shake('rebarx',ui,[W+'names.cs'] if len(sys.argv)>3 else [],[W+'platform/platform.csproj',R+'/modules/rebarx/mbi.rebarx.core/mbi.rebarx.core.csproj'],f'<EmbeddedResource Include="{U}Settings/Approved.xml" LogicalName="RebarX.Settings.Approved.xml" />')
for k,v in d2.items(): print('  dropped',k.replace(U,''),v)
print('  lines moved:',sum(src(f).count('\n') for f in k2)); print('  stay:',' '.join(f.replace(U,'') for f in allu if f not in k2))

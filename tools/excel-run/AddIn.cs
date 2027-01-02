using System;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.rebarx.ui;

namespace mbi.excelrun
{
    /// <summary>
    /// The add-in's own classes for Excel's workbooks, made from the build as ModuleBridge makes them. They are internal to mbiXaddin.dll, so their constructors are
    /// called by reflection; what they give is the platform's public interfaces, and those are used from there on.
    /// </summary>
    internal sealed class AddIn : IDisposable
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly object _services, _app;
        private readonly Assembly _addin;
        private object _books;

        /// <param name="app">Excel's application object; null for a check without Excel.</param>
        /// <param name="log">Takes what the add-in logs.</param>
        internal AddIn(object app, Action<string> log)
        {
            _app = app;
            Log = new ModuleLog(log);
            _addin = Assembly.LoadFrom(Path.Combine(Program.Build, "mbiXaddin.dll"));
            ConstructorInfo services = Of("ShellHostServices").GetConstructors(All).Single();
            Type[] asks = services.GetParameters().Select(p => p.ParameterType).ToArray();
            object logger = new Logger(asks[0], log).GetTransparentProxy();
            Type application = asks[1].GetGenericArguments()[0], state = asks[2].GetGenericArguments()[0];
            Delegate gives = Expression.Lambda(asks[1], Expression.Convert(Expression.Constant(app, typeof(object)), application)).Compile();
            _services = services.Invoke(new[] { logger, gives, Expression.Lambda(asks[2], Expression.Constant(null, state)).Compile() });

            object Excels(string name)
            {
                ConstructorInfo one = Of(name).GetConstructors(All).Single();
                Type asksFor = one.GetParameters()[0].ParameterType;
                return one.Invoke(new[] { Expression.Lambda(asksFor, Expression.Constant(_services, _services.GetType())).Compile(), logger, Thread.CurrentThread.ManagedThreadId });
            }
            Store = (IWorkbookTableStore)Excels("ExcelTableStore");
            Results = new Asks((IResultSheets)Excels("ExcelResultSheets"));
            Scheduler = (IValidationScheduler)Get(_services, "Scheduler");
            Hasher = (IContentHasher)Get(_services, "Hasher");

            Product = ProductOf(Log);
        }

        /// <summary>RebarX's product, made as the add-in makes it.</summary>
        internal static IProduct ProductOf(IModuleLog log)
        {
            var module = new RebarXModule();
            module.Initialize(new Host(log));
            return module.Product;
        }

        internal IModuleLog Log { get; }
        internal IWorkbookTableStore Store { get; }
        internal Asks Results { get; }
        internal IValidationScheduler Scheduler { get; }
        internal IContentHasher Hasher { get; }
        internal IProduct Product { get; }

        private Type Of(string name) => _addin.GetType("mbiXaddin.PlatformBridge." + name, throwOnError: true);

        private static object Get(object of, string name)
        {
            for (Type type = of.GetType(); type != null; type = type.BaseType)
            {
                PropertyInfo property = type.GetProperty(name, All | BindingFlags.DeclaredOnly);
                if (property != null) return property.GetValue(of);
                FieldInfo field = type.GetField(name, All | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(of);
            }
            throw new StopException(of.GetType().Name + " has no " + name + " in this build.");
        }

        /// <summary>What <see cref="Books"/> and <see cref="CellsOfActive"/> need of the build, looked for without Excel.</summary>
        internal string Missing()
        {
            MethodInfo books = _services.GetType().GetMethod("BooksOf", All);
            if (books == null || books.GetParameters().Length != 3) return "ShellHostServices.BooksOf(format, store, results)";
            if (books.ReturnType.GetProperty("Books", All) == null) return "ExcelBooks.Books";
            object anchors = Get(_services, "ExcelAnchors");
            return anchors.GetType().GetMethod("ForActiveWorkbook", All, null, Type.EmptyTypes, null) == null ? "ExcelAnchorSource.ForActiveWorkbook()" : null;
        }

        /// <summary>Excel's workbooks as the window works with them, with the signals of Excel's events.</summary>
        internal ISpreadsheet Books
        {
            get
            {
                if (_app == null) throw new StopException("There is no Excel in a check.");
                if (_books == null) _books = _services.GetType().GetMethod("BooksOf", All).Invoke(_services, new object[] { Product.Format, Store, (IResultSheets)Results });
                return (ISpreadsheet)Get(_books, "Books");
            }
        }

        /// <summary>The tables of the workbook in front, as the add-in reads and writes them.</summary>
        internal ITableStore CellsOfActive()
        {
            object anchors = Get(_services, "ExcelAnchors");
            var workbook = (WorkbookRef)anchors.GetType().GetMethod("ForActiveWorkbook", All, null, Type.EmptyTypes, null).Invoke(anchors, null);
            return Store.StoreFor(workbook);
        }

        public void Dispose()
        {
            // An Excel that was ended answers none of these, and why it was ended must not go under in that.
            void Try(Action act) { try { act(); } catch (Exception e) when (!(e is StopException)) { } }
            Try(() => (_books as IDisposable)?.Dispose());
            Try(() => _services.GetType().GetMethod("EndSignals", All)?.Invoke(_services, null));
            Try(() => { object anchors = Get(_services, "ExcelAnchors"); anchors.GetType().GetMethod("ReleaseAll", All)?.Invoke(anchors, null); });
        }

        /// <summary>The add-in's own writer of results, which also keeps what it was last asked for: that is what the workbook has to hold then.</summary>
        internal sealed class Asks : IResultSheets
        {
            private readonly IResultSheets _writer;
            internal Asks(IResultSheets writer) => _writer = writer;
            internal ResultSheetSet Last { get; private set; }
            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
            {
                Last = set;
                return _writer.Write(workbook, set, inputFingerprint, agreed);
            }
        }

        // The add-in's logger is an interface of its own assembly, so a proxy stands for it. Only its words are kept.
        private sealed class Logger : RealProxy
        {
            private readonly Action<string> _log;

            internal Logger(Type kind, Action<string> log) : base(kind) => _log = log;

            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                if (call.MethodName.StartsWith("LogW", StringComparison.Ordinal) || call.MethodName.StartsWith("LogE", StringComparison.Ordinal) || call.MethodName.StartsWith("LogC", StringComparison.Ordinal))
                    _log(call.MethodName.Substring(3) + ": " + string.Join(" ", call.Args.Where(a => a != null).Select(a => a.ToString())));
                Type gives = ((MethodInfo)call.MethodBase).ReturnType;
                return new ReturnMessage(gives == typeof(string) ? "" : null, null, 0, call.LogicalCallContext, call);
            }
        }

        private sealed class ModuleLog : IModuleLog
        {
            private readonly Action<string> _log;
            internal ModuleLog(Action<string> log) => _log = log;
            public void Info(string message) { }
            public void Warning(string message) => _log("Warning: " + message);
            public void Error(string message, Exception exception) => _log("Error: " + message + " " + exception);
        }

        // RebarX asks it for its log alone where only its product is wanted.
        private sealed class Host : IModuleHost
        {
            internal Host(IModuleLog log) => Log = log;
            public IModuleLog Log { get; }
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion => new Version(1, 0);
            public IShell Shell => null;
            public bool TryGetService<T>(out T service) where T : class { service = null; return false; }
        }
    }
}

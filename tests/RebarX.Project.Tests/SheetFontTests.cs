using System;
using System.Reflection;
using System.Runtime.Loader;
using mbi.rebarx.ui.drawing;
using RebarX.Tests;
using Xunit;

namespace RebarX.Project.Tests
{
    /// <summary>
    /// Who gives the sheets' font (#2486). What is given stays for the process, so each test loads the project half anew. On .NET 8 alone: .NET Framework
    /// has no such load, and the code is the same.
    /// </summary>
    public sealed class SheetFontTests
    {
        private static readonly object[] NoError = { null };

        // The class as a new process finds it.
        private static Type Fresh()
        {
            var context = new AssemblyLoadContext("a host of its own", isCollectible: true);
            return context.LoadFromAssemblyPath(typeof(SheetFont).Assembly.Location).GetType(typeof(SheetFont).FullName, true);
        }

        private static object Call(Type font, string name, params object[] arguments)
        {
            try
            {
                return font.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, arguments);
            }
            catch (TargetInvocationException e)
            {
                throw e.InnerException;
            }
        }

        // A host that forgets it hears of it at the first sheet. Measured without it, the sheets would be others, and nobody told.
        [Fact]
        public void A_sheet_before_the_font_was_given_is_refused_out_loud()
        {
            Type font = Fresh();
            Assert.Contains("has not given the sheets' font", Assert.Throws<InvalidOperationException>(() => Call(font, "Read", (object[])NoError.Clone())).Message);
            Assert.Throws<ArgumentNullException>(() => Call(font, "From", new object[] { null }));
        }

        [Fact]
        public void It_is_read_when_first_asked_for_once_and_from_the_first_host()
        {
            Type font = Fresh();
            int first = 0, second = 0;
            Call(font, "From", new Func<byte[]>(() => { first++; return SheetFontOfWindows.Read(); }));
            Call(font, "From", new Func<byte[]>(() => { second++; return SheetFontOfWindows.Read(); }));
            Assert.Equal((0, 0), (first, second));
            object read = Call(font, "Read", (object[])NoError.Clone());
            Assert.NotNull(read);
            Assert.Same(read, Call(font, "Read", (object[])NoError.Clone()));
            Assert.Equal((1, 0), (first, second));
        }

        // A machine without the font is no fault of the host's: the caller hears why, and it is tried again the next time.
        [Fact]
        public void A_file_that_cannot_be_read_gives_the_reason_and_is_tried_again()
        {
            Type font = Fresh();
            bool isThere = false;
            Call(font, "From", new Func<byte[]>(() => isThere ? SheetFontOfWindows.Read() : throw new System.IO.FileNotFoundException("segoeui.ttf")));
            var error = (object[])NoError.Clone();
            Assert.Null(Call(font, "Read", error));
            Assert.IsType<System.IO.FileNotFoundException>(error[0]);
            Assert.False((bool)Call(font, "HasMissing", new object[] { new[] { "A\U0001D11E" } }));
            isThere = true;
            Assert.NotNull(Call(font, "Read", error));
            Assert.Null(error[0]);
        }
    }
}

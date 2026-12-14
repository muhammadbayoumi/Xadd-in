using System;
using System.Linq;
using mbiXaddin.Core.Modules;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The words of the module failure dialogs, as the owner approved them in the Module tab study (#180 rows 41 and
    /// 42; merge gate finding S2 on #354). They were decided in a file no test project compiles, and they were not
    /// these words. Every approved word is typed here as a literal, and so is every refusal. Only the product's
    /// name comes from Identity.Product, its one source.
    /// </summary>
    public class ModuleFailureCopyTests
    {
        private const string StationX = "StationX";

        private const ModuleFailureDialogKind StartFailed = ModuleFailureDialogKind.StartFailed;
        private const ModuleFailureDialogKind OpenFailed = ModuleFailureDialogKind.OpenFailed;
        private const ModuleFailureDialogKind UnknownKind = (ModuleFailureDialogKind)99;

        private const ModuleStartFailureCause Other = ModuleStartFailureCause.Other;
        private const ModuleStartFailureCause UnknownCause = (ModuleStartFailureCause)99;

        [Fact]
        public void Title_says_which_failure_it_is_and_names_the_module()
        {
            Assert.Equal("Couldn't start StationX", ModuleFailureCopy.Title(StartFailed, StationX));
            Assert.Equal("Couldn't open StationX", ModuleFailureCopy.Title(OpenFailed, StationX));
        }

        [Fact]
        public void The_failure_for_the_session_names_its_cause_then_says_to_restart_Excel_and_reinstall()
        {
            Assert.Equal(
                "Some of its files are missing or damaged. Restart Excel. If this keeps happening, reinstall "
                + mbiXaddin.Core.Identity.Product + ".",
                ModuleFailureCopy.Body(StartFailed, ModuleStartFailureCause.FilesMissingOrDamaged, StationX));
            Assert.Equal(
                "Its files don't match this version of " + mbiXaddin.Core.Identity.Product
                + ". Restart Excel. If this keeps happening, reinstall " + mbiXaddin.Core.Identity.Product + ".",
                ModuleFailureCopy.Body(StartFailed, ModuleStartFailureCause.FilesOfAnotherVersion, StationX));
            Assert.Equal(
                "Restart Excel. If this keeps happening, reinstall " + mbiXaddin.Core.Identity.Product + ".",
                ModuleFailureCopy.Body(StartFailed, Other, StationX));
        }

        [Fact]
        public void A_failed_open_says_to_select_the_module_again_whatever_the_cause()
        {
            const string expected = "Select StationX to try again. If this keeps happening, restart Excel.";

            foreach (ModuleStartFailureCause cause in (ModuleStartFailureCause[])Enum.GetValues(typeof(ModuleStartFailureCause)))
                Assert.Equal(expected, ModuleFailureCopy.Body(OpenFailed, cause, StationX));

            Assert.Equal(expected, ModuleFailureCopy.Body(OpenFailed, UnknownCause, StationX));
        }

        [Fact]
        public void None_has_no_words()
        {
            Assert.Equal("kind", OutOfRange(() => ModuleFailureCopy.Title(ModuleFailureDialogKind.None, StationX)).ParamName);
            Assert.Equal("kind", OutOfRange(() => ModuleFailureCopy.Body(ModuleFailureDialogKind.None, Other, StationX)).ParamName);
        }

        [Fact]
        public void A_kind_outside_the_enum_is_refused()
        {
            Assert.Equal("kind", OutOfRange(() => ModuleFailureCopy.Title(UnknownKind, StationX)).ParamName);
            Assert.Equal("kind", OutOfRange(() => ModuleFailureCopy.Body(UnknownKind, Other, StationX)).ParamName);
        }

        [Fact]
        public void A_cause_outside_the_enum_is_refused_by_the_failure_for_the_session()
        {
            Assert.Equal("cause", OutOfRange(() => ModuleFailureCopy.Body(StartFailed, UnknownCause, StationX)).ParamName);
        }

        [Fact]
        public void A_null_name_is_refused()
        {
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Title(StartFailed, null)).ParamName);
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Body(StartFailed, Other, null)).ParamName);
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Body(OpenFailed, Other, null)).ParamName);
        }

        [Fact]
        public void The_name_is_checked_first_then_the_kind_then_the_cause()
        {
            // Each call gives two bad arguments: the one checked first is the one thrown.
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Title(UnknownKind, null)).ParamName);
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Body(UnknownKind, Other, null)).ParamName);
            Assert.Equal("displayName", NullName(() => ModuleFailureCopy.Body(StartFailed, UnknownCause, null)).ParamName);
            Assert.Equal("kind", OutOfRange(() => ModuleFailureCopy.Body(UnknownKind, UnknownCause, StationX)).ParamName);
        }

        [Fact]
        public void Every_string_holds_ASCII_only()
        {
            // Each apostrophe is U+0027, so a curly quote or an ellipsis typed into the words fails here.
            string[] six =
            {
                ModuleFailureCopy.Title(StartFailed, StationX),
                ModuleFailureCopy.Title(OpenFailed, StationX),
                ModuleFailureCopy.Body(StartFailed, ModuleStartFailureCause.FilesMissingOrDamaged, StationX),
                ModuleFailureCopy.Body(StartFailed, ModuleStartFailureCause.FilesOfAnotherVersion, StationX),
                ModuleFailureCopy.Body(StartFailed, Other, StationX),
                ModuleFailureCopy.Body(OpenFailed, Other, StationX),
            };

            foreach (string text in six)
                Assert.True(text.All(c => c < 0x80), "A character at or above U+0080 in \"" + text + "\"");
        }

        [Fact]
        public void The_enums_keep_their_order()
        {
            Assert.Equal(new[] { "None", "StartFailed", "OpenFailed" }, Enum.GetNames(typeof(ModuleFailureDialogKind)));
            Assert.Equal(
                new[] { "Other", "FilesMissingOrDamaged", "FilesOfAnotherVersion" },
                Enum.GetNames(typeof(ModuleStartFailureCause)));
        }

        private static ArgumentOutOfRangeException OutOfRange(Action call)
            => Assert.Throws<ArgumentOutOfRangeException>(call);

        private static ArgumentNullException NullName(Action call)
            => Assert.Throws<ArgumentNullException>(call);
    }
}

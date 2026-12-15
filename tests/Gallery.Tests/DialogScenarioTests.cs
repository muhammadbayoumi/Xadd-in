using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.gallery;
using mbiXaddin.Infrastructure.UI;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The dialog each scenario builds is the one its case describes, and the picture is taken once its fade-in
    /// has finished. DialogCaseGuardTests holds the cases and their routes to DialogHelper; this holds the built
    /// ModernDialog to the route, which is what the picture shows.
    /// </summary>
    public class DialogScenarioTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        public static IEnumerable<object[]> CaseNames() => DialogCases.All.Select(c => new object[] { c.Name });

        private static DialogCase Case(string name) => DialogCases.All.Single(c => c.Name == name);

        private static Scenario ScenarioOf(DialogCase dialogCase) =>
            ScenarioCatalog.All.Single(s => s.Surface == DialogScenarios.Surface && s.State == dialogCase.Name);

        [Theory]
        [MemberData(nameof(CaseNames))]
        public void Each_scenario_builds_the_dialog_its_route_describes(string name)
        {
            DialogCase dialogCase = Case(name);
            DialogRoute route = DialogRoute.For(dialogCase);
            Scenario scenario = ScenarioOf(dialogCase);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]);
                try
                {
                    var dialog = Assert.IsType<ModernDialog>(form);
                    Assert.Equal(
                        $"{name}: {dialogCase.Title} | {dialogCase.Message} | {route.Icon}, {route.Buttons}, {route.DefaultButton}, rtl {route.IsRtl}",
                        $"{name}: {Field<string>(dialog, "_title")} | {Field<string>(dialog, "_message")} | "
                        + $"{Field<MessageBoxIcon>(dialog, "_icon")}, {Field<MessageBoxButtons>(dialog, "_buttons")}, "
                        + $"{Field<MessageBoxDefaultButton>(dialog, "_defaultButton")}, rtl {Field<bool>(dialog, "_isRtl")}");
                    Assert.Equal(route.IsRtl ? RightToLeft.Yes : RightToLeft.No, dialog.RightToLeft);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            });
        }

        /// <summary>
        /// FluentDialog fades in from Opacity 0 after Shown. A predicate that is already true before any message
        /// was pumped, or a settle that returns before the fade ends, would let the capture copy a half-drawn
        /// dialog and call it settled.
        /// </summary>
        [Theory]
        [MemberData(nameof(CaseNames))]
        public void Each_scenario_settles_only_once_its_dialog_has_faded_in(string name)
        {
            Scenario scenario = ScenarioOf(Case(name));

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, scenario.Sizes[0]);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    Assert.False(scenario.IsSettled(form), $"{name}: settled before any message was pumped (Opacity {form.Opacity}).");

                    Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound), $"{name}: it did not settle.");
                    Assert.Equal(1.0, form.Opacity);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            });
        }

        /// <summary>
        /// A private field of the shipped dialog, read the way DialogScenarios sets its buzz switch: a rename
        /// fails here by name instead of passing.
        /// </summary>
        private static T Field<T>(object instance, string name)
        {
            FieldInfo field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(instance.GetType().Name, name);
            return (T)field.GetValue(instance);
        }
    }
}

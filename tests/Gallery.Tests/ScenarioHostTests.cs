using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// What the harness itself promises, on made-up scenarios: a scenario settles only when its own predicate
    /// says so, within the bound; and an exception a surface throws inside a window message reaches the step
    /// that ran the message, instead of WinForms' own error dialog.
    /// </summary>
    public class ScenarioHostTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        /// <summary>Far more than any of these steps takes, and far less than a test run waiting on a dialog.</summary>
        private static readonly TimeSpan FailFast = TimeSpan.FromSeconds(10);

        private static Scenario MadeUp(string state, Func<Form> open, Func<Form, bool> isSettled)
        {
            return new Scenario("Made-up surface", state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                open, isSettled, form => new Marker[0]);
        }

        /// <summary>
        /// The checks count only once Shown has arrived, and only a pump delivers it: a settle that never pumps
        /// never sees this predicate turn true.
        /// </summary>
        [Fact]
        public void A_scenario_settles_when_its_predicate_turns_true_and_not_before()
        {
            int checks = 0;
            bool shown = false;
            Scenario scenario = MadeUp("Settles on the third check after Shown", () =>
            {
                var form = new Form();
                form.Shown += (sender, e) => shown = true;
                return form;
            }, form => shown && ++checks >= 3);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);

                    Assert.True(ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound));
                    Assert.Equal(3, checks);
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        [Fact]
        public void A_scenario_that_never_settles_is_reported_once_the_bound_has_passed()
        {
            int checks = 0;
            Scenario scenario = MadeUp("Never settles", () => new Form(), form =>
            {
                checks++;
                return false;
            });
            TimeSpan bound = TimeSpan.FromMilliseconds(200);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    var watch = Stopwatch.StartNew();

                    Assert.False(ScenarioHost.Settle(scenario, form, bound));
                    Assert.True(watch.Elapsed >= bound, $"Settle gave up after {watch.ElapsedMilliseconds} ms, before its bound.");
                    Assert.True(checks >= 1, "Settle never asked the scenario whether it had settled.");
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        /// <summary>
        /// Load runs inside Show, Shown on the first pump after it, FormClosing inside Close: each is a window
        /// message, which WinForms catches itself. Unanswered, its error dialog would hold the test until the STA
        /// bound and lose the cause; in a session with no desktop it would drop the exception and pass.
        /// </summary>
        [Theory]
        [InlineData("Load")]
        [InlineData("Shown")]
        [InlineData("FormClosing")]
        public void An_exception_a_surface_throws_in_a_window_message_reaches_the_step_that_ran_it(string handler)
        {
            string message = "thrown in " + handler;
            Scenario scenario = MadeUp("Throws in " + handler, () => Throwing(handler, message), form => true);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    var watch = Stopwatch.StartNew();
                    var thrown = Assert.Throws<InvalidOperationException>(() =>
                    {
                        ScenarioHost.ShowAt(form, OffScreen, null);
                        ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                        ScenarioHost.Close(form);
                    });

                    Assert.Equal(message, thrown.Message);
                    Assert.True(watch.Elapsed < ScenarioHost.SettleBound,
                        $"The exception arrived after {watch.ElapsedMilliseconds} ms, not inside the settle bound.");
                }
                finally
                {
                    ScenarioHost.Close(form);
                }
                Assert.True(form.IsDisposed, "The surface was not disposed after its exception.");
            }, FailFast);
        }

        /// <summary>
        /// A check that the surface rendered draws it into a bitmap, which sends it a paint message: a Paint that
        /// throws there reaches Draw, as one in Load reaches ShowAt. The Paint throws only once armed, after the
        /// surface settled, so a paint the desktop sends while it settles does not throw first.
        /// </summary>
        [Fact]
        public void An_exception_a_surface_throws_while_it_is_drawn_reaches_Draw()
        {
            const string message = "thrown in Paint";
            bool armed = false;
            Scenario scenario = MadeUp("Throws in Paint", () =>
            {
                var form = new Form();
                form.Paint += (sender, e) =>
                {
                    if (armed) throw new InvalidOperationException(message);
                };
                return form;
            }, form => true);

            Sta.Run(() =>
            {
                Form form = ScenarioHost.Build(scenario, ScenarioSize.Content);
                try
                {
                    ScenarioHost.ShowAt(form, OffScreen, null);
                    ScenarioHost.Settle(scenario, form, ScenarioHost.SettleBound);
                    armed = true;

                    var thrown = Assert.Throws<InvalidOperationException>(() => ScenarioHost.Draw(form).Dispose());
                    Assert.Equal(message, thrown.Message);
                }
                finally
                {
                    armed = false;
                    ScenarioHost.Close(form);
                }
            }, FailFast);
        }

        private static Form Throwing(string handler, string message)
        {
            var form = new Form();
            switch (handler)
            {
                case "Load":
                    form.Load += (sender, e) => throw new InvalidOperationException(message);
                    break;
                case "Shown":
                    form.Shown += (sender, e) => throw new InvalidOperationException(message);
                    break;
                case "FormClosing":
                    form.FormClosing += (sender, e) => throw new InvalidOperationException(message);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(handler), handler, "No such handler in this test.");
            }
            return form;
        }
    }
}

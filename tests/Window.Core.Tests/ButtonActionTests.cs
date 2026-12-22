using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The one model the owner chose on 2026-12-10 (#262, option B; #306, issuecomment-7575978973): a button's place
    /// takes what the shell design's ActionDescriptor adds. That is the reason a button cannot act, an emphasis, a
    /// confirm text, a shortcut, and work that runs in the background with progress and Cancel. The ids and glyphs
    /// are the study's, standing for any button.
    /// </summary>
    public class ButtonActionTests
    {
        private static readonly Action Nothing = () => { };

        // An async void method, given as a job by its name. No test calls it.
        private static async void WritesLater()
        {
            await Task.Yield();
        }

        private static ArgumentException RefusalOf(Action reflected)
        {
            var thrown = Assert.Throws<TargetInvocationException>(reflected);
            return Assert.IsType<ArgumentException>(thrown.InnerException);
        }

        [Fact]
        public void A_button_whose_use_is_not_decided_says_so()
        {
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            var help = new ButtonSlot(ButtonScope.Fixed, "g4.help", "circle-help", (ButtonAction)null);

            foreach (var slot in new[] { usage, help })
            {
                Assert.Equal(ButtonState.Inactive, slot.State);
                Assert.Equal(InactiveReason.NotDecided, slot.Reason);
                Assert.Null(slot.ReasonText);
                Assert.Null(slot.Action);
                Assert.False(slot.Press());
            }
        }

        [Fact]
        public void A_job_that_cannot_act_now_says_so_in_its_own_words()
        {
            bool can = false;
            int pressed = 0;
            var retry = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw",
                new ButtonAction(() => pressed++, () => can, () => "Waiting for Excel"));

            Assert.Equal(ButtonState.Inactive, retry.State);
            Assert.Equal(InactiveReason.CannotActNow, retry.Reason);
            Assert.Equal("Waiting for Excel", retry.ReasonText);
            Assert.False(retry.Press());
            Assert.Equal(0, pressed);

            can = true;

            Assert.Equal(ButtonState.Active, retry.State);
            Assert.Equal(InactiveReason.None, retry.Reason);
            Assert.Null(retry.ReasonText);
            Assert.True(retry.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_job_that_cannot_act_now_without_words_still_says_why()
        {
            // Back at the first page: the history says it cannot move, and gives no words of its own.
            var history = new NavigationHistory();
            var back = new ButtonPart("A1", id => id == NavigationButtons.BackId ? NavigationButtons.Back(history) : null)[NavigationButtons.BackId];
            var slot = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw", new ButtonAction(Nothing, () => false));

            Assert.Equal(InactiveReason.CannotActNow, back.Reason);
            Assert.Null(back.ReasonText);
            Assert.Equal(InactiveReason.CannotActNow, slot.Reason);
            Assert.Null(slot.ReasonText);
        }

        [Fact]
        public void Blank_words_count_as_no_words()
        {
            foreach (string blank in new[] { "", "   ", "\t" })
            {
                var retry = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw",
                    new ButtonAction(Nothing, () => false, () => blank));

                Assert.Equal(InactiveReason.CannotActNow, retry.Reason);
                Assert.Null(retry.ReasonText);
            }
        }

        [Fact]
        public void The_words_are_asked_only_while_the_job_cannot_act()
        {
            bool can = true;
            int asked = 0;
            var retry = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw",
                new ButtonAction(Nothing, () => can, () => { asked++; return "Waiting for Excel"; }));

            Assert.Null(retry.ReasonText);
            Assert.Equal(0, asked);

            can = false;

            Assert.Equal("Waiting for Excel", retry.ReasonText);
            Assert.Equal(1, asked);
        }

        [Fact]
        public void A_button_that_is_not_drawn_has_no_reason()
        {
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            var retry = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw",
                new ButtonAction(Nothing, () => false, () => "Waiting for Excel"));

            usage.Hide();
            retry.Hide();
            Assert.Equal(InactiveReason.None, usage.Reason);
            Assert.Null(usage.ReasonText);
            Assert.Equal(InactiveReason.None, retry.Reason);
            Assert.Null(retry.ReasonText);

            usage.Show();
            retry.Show();
            Assert.Equal(InactiveReason.NotDecided, usage.Reason);
            Assert.Equal(InactiveReason.CannotActNow, retry.Reason);
            Assert.Equal("Waiting for Excel", retry.ReasonText);

            usage.LeaveOut();
            retry.LeaveOut();
            Assert.Equal(InactiveReason.None, usage.Reason);
            Assert.Null(usage.ReasonText);
            Assert.Equal(InactiveReason.None, retry.Reason);
            Assert.Null(retry.ReasonText);
        }

        [Fact]
        public void Words_without_a_condition_are_refused()
        {
            Assert.Equal("whyNot", Assert.Throws<ArgumentException>(
                () => new ButtonAction(Nothing, null, () => "Waiting for Excel")).ParamName);
            Assert.Equal("whyNot", Assert.Throws<ArgumentException>(
                () => new ButtonAction((t, p) => Task.CompletedTask, null, () => "Waiting for Excel")).ParamName);
        }

        [Fact]
        public void An_action_needs_its_job()
        {
            Assert.Equal("run", Assert.Throws<ArgumentNullException>(() => new ButtonAction((Action)null)).ParamName);
            Assert.Equal("work", Assert.Throws<ArgumentNullException>(
                () => new ButtonAction((Func<CancellationToken, IProgress<double>, Task>)null)).ParamName);
        }

        [Fact]
        public void A_job_that_returns_a_task_fails_the_build()
        {
            // An async lambda, or a call that returns a task, binds to these three, and using one fails the build.
            // Reached without the compiler, as here by reflection, each refuses its job as well.
            Func<Task> waits = () => Task.CompletedTask;
            ConstructorInfo action = typeof(ButtonAction).GetConstructor(new[] { typeof(Func<Task>), typeof(Func<bool>),
                typeof(Func<string>), typeof(ButtonEmphasis), typeof(ConfirmRequest), typeof(ButtonShortcut) });
            ConstructorInfo place = typeof(ButtonSlot).GetConstructor(new[] { typeof(ButtonScope), typeof(string),
                typeof(string), typeof(Func<Task>), typeof(Func<bool>) });
            MethodInfo put = typeof(ButtonSlot).GetMethod("Put",
                new[] { typeof(string), typeof(string), typeof(Func<Task>), typeof(Func<bool>) });

            foreach (MethodBase refuser in new MethodBase[] { action, place, put })
            {
                Assert.NotNull(refuser);
                var obsolete = refuser.GetCustomAttribute<ObsoleteAttribute>();
                Assert.True(obsolete != null && obsolete.IsError, refuser + " must fail the build.");
            }

            var slot = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null, Nothing);
            Assert.Equal("run", RefusalOf(
                () => action.Invoke(new object[] { waits, null, null, ButtonEmphasis.Secondary, null, null })).ParamName);
            Assert.Equal("press", RefusalOf(
                () => place.Invoke(new object[] { ButtonScope.PerProduct, "rebarx.write-schedule", null, waits, null })).ParamName);
            Assert.Equal("press", RefusalOf(
                () => put.Invoke(slot, new object[] { "rebarx.codes", "book-open", waits, null })).ParamName);
            Assert.Equal("rebarx.write-schedule", slot.Id);
        }

        [Fact]
        public void A_job_that_is_an_async_method_is_refused()
        {
            // An async method given as a job, through a variable or by its name, is async void, which the build lets
            // through: the press would end at its first wait, and a failure after it would end the process.
            Action awaits = async () => await Task.Yield();
            Action awaitsFirst = awaits;
            awaitsFirst += Nothing;

            foreach (Action job in new Action[] { awaits, WritesLater, awaitsFirst })
            {
                Assert.Equal("run", Assert.Throws<ArgumentException>(() => new ButtonAction(job)).ParamName);
                Assert.Equal("press", Assert.Throws<ArgumentException>(
                    () => new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null, job)).ParamName);

                var slot = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null, Nothing);
                Assert.Equal("press", Assert.Throws<ArgumentException>(
                    () => slot.Put("rebarx.codes", "book-open", job)).ParamName);
                Assert.Equal("rebarx.write-schedule", slot.Id);
            }
        }

        [Fact]
        public void An_action_carries_its_emphasis_confirm_and_shortcut()
        {
            var settingsKey = new ButtonShortcut(ConsoleKey.OemComma, ConsoleModifiers.Control);
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", new ButtonAction(Nothing, shortcut: settingsKey));
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(Nothing, emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));

            Assert.Equal(ButtonEmphasis.Secondary, settings.Emphasis);
            Assert.Null(settings.Confirm);
            Assert.Equal(settingsKey, settings.Shortcut);

            Assert.Equal(ButtonEmphasis.Destructive, delete.Emphasis);
            Assert.Equal("Delete it?", delete.Confirm.Title);
            Assert.Null(delete.Shortcut);
        }

        [Fact]
        public void An_action_has_no_emphasis_confirm_text_or_shortcut_unless_given()
        {
            var plain = new ButtonAction(Nothing);
            var work = new ButtonAction((t, p) => Task.CompletedTask);

            foreach (var action in new[] { plain, work })
            {
                Assert.Equal(ButtonEmphasis.Secondary, action.Emphasis);
                Assert.Null(action.Confirm);
                Assert.Null(action.Shortcut);
            }

            Assert.False(plain.RunsInBackground);
            Assert.True(work.RunsInBackground);
            Assert.Equal(ButtonEmphasis.Secondary, default(ButtonEmphasis));
        }

        [Fact]
        public void A_button_whose_use_is_not_decided_carries_no_emphasis_confirm_text_or_shortcut()
        {
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");

            Assert.Equal(ButtonEmphasis.Secondary, usage.Emphasis);
            Assert.Null(usage.Confirm);
            Assert.Null(usage.Shortcut);
        }

        [Fact]
        public void An_emphasis_that_is_not_one_of_the_three_is_refused()
        {
            Assert.Equal("emphasis", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonAction(Nothing, emphasis: (ButtonEmphasis)3)).ParamName);
            Assert.Equal("emphasis", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonAction((t, p) => Task.CompletedTask, emphasis: (ButtonEmphasis)(-1))).ParamName);
        }

        [Fact]
        public void A_confirm_request_refuses_a_blank_question_message_or_label()
        {
            Assert.Equal("title", Assert.Throws<ArgumentException>(() => new ConfirmRequest("", null, "Delete")).ParamName);
            Assert.Equal("title", Assert.Throws<ArgumentException>(() => new ConfirmRequest("  ", null, "Delete")).ParamName);
            Assert.Equal("title", Assert.Throws<ArgumentException>(() => new ConfirmRequest(null, null, "Delete")).ParamName);
            Assert.Equal("message", Assert.Throws<ArgumentException>(() => new ConfirmRequest("Delete it?", " ", "Delete")).ParamName);
            Assert.Equal("label", Assert.Throws<ArgumentException>(() => new ConfirmRequest("Delete it?", null, null)).ParamName);
            Assert.Equal("label", Assert.Throws<ArgumentException>(() => new ConfirmRequest("Delete it?", null, "")).ParamName);
            Assert.Equal("label", Assert.Throws<ArgumentException>(() => new ConfirmRequest("Delete it?", null, " Delete")).ParamName);
            Assert.Equal("label", Assert.Throws<ArgumentException>(() => new ConfirmRequest("Delete it?", null, "Delete ")).ParamName);
            Assert.Equal("label", Assert.Throws<ArgumentException>(
                () => new ConfirmRequest("Delete it?", null, new string('W', ConfirmRequest.MaxLabelLength + 1))).ParamName);
        }

        [Fact]
        public void A_confirm_request_keeps_its_question_message_and_label()
        {
            var asked = new ConfirmRequest("Delete it?", "The page is removed.", new string('W', ConfirmRequest.MaxLabelLength));
            Assert.Equal("Delete it?", asked.Title);
            Assert.Equal("The page is removed.", asked.Message);
            Assert.Equal(32, asked.Label.Length);
            Assert.Null(new ConfirmRequest("Delete it?", null, "Delete").Message);
        }

        [Fact]
        public void A_product_s_action_put_in_a_place_brings_its_own_emphasis_confirm_and_shortcut()
        {
            var key = new ButtonShortcut(ConsoleKey.Delete);
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(Nothing, emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete"), shortcut: key));

            slot.Put("rebarx.codes", "book-open", new ButtonAction(Nothing));

            Assert.Equal(ButtonEmphasis.Secondary, slot.Emphasis);
            Assert.Null(slot.Confirm);
            Assert.Null(slot.Shortcut);
            Assert.Equal(ButtonState.Active, slot.State);

            slot.Put("g1.delete", "trash-2", (ButtonAction)null);

            Assert.Equal(InactiveReason.NotDecided, slot.Reason);
            Assert.Null(slot.Confirm);

            var write = new ButtonShortcut(ConsoleKey.F5);
            var work = new ButtonAction((t, p) => new TaskCompletionSource<bool>().Task,
                emphasis: ButtonEmphasis.Primary, confirm: new ConfirmRequest("Write it?", null, "Write"), shortcut: write);
            Assert.Equal(ButtonEmphasis.Primary, work.Emphasis);
            Assert.Equal("Write it?", work.Confirm.Title);
            Assert.Equal(write, work.Shortcut);

            slot.Put("rebarx.write-schedule", null, work);

            Assert.Same(work, slot.Action);
            Assert.Equal(ButtonEmphasis.Primary, slot.Emphasis);
            Assert.Equal("Write it?", slot.Confirm.Title);
            Assert.Equal(write, slot.Shortcut);
            Assert.True(slot.PressConfirmed(work));
            Assert.True(slot.Running.IsRunning);
        }

        [Fact]
        public void A_fixed_place_refuses_a_product_s_action()
        {
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", new ButtonAction(Nothing));

            Assert.Throws<InvalidOperationException>(() => settings.Put("rebarx.codes", "book-open", new ButtonAction(Nothing)));
            Assert.Equal("g4.settings", settings.Id);
        }

        [Fact]
        public void An_action_put_in_a_left_out_place_is_drawn_again()
        {
            var upgrade = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge");
            upgrade.LeaveOut();

            upgrade.Put("rebarx.codes", "book-open", new ButtonAction(Nothing));

            Assert.Equal(ButtonState.Active, upgrade.State);
        }

        [Fact]
        public void A_job_with_a_confirm_text_runs_only_once_confirmed()
        {
            int deleted = 0;
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(() => deleted++, emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));

            Assert.Equal(ButtonState.Active, delete.State);
            Assert.Throws<InvalidOperationException>(() => delete.Press());
            Assert.Equal(0, deleted);

            ButtonAction asked = delete.Action;
            Assert.Equal("Delete it?", asked.Confirm.Title);
            Assert.True(delete.PressConfirmed(asked));
            Assert.Equal(1, deleted);
        }

        [Fact]
        public void A_confirmed_press_does_nothing_where_a_press_would_do_nothing()
        {
            int deleted = 0;
            bool can = false;
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(() => deleted++, () => can, confirm: new ConfirmRequest("Delete it?", null, "Delete")));
            ButtonAction asked = delete.Action;

            Assert.False(delete.PressConfirmed(asked));
            Assert.False(delete.Press());

            can = true;
            delete.Hide();
            Assert.False(delete.PressConfirmed(asked));
            Assert.False(delete.Press());

            delete.Show();
            delete.LeaveOut();
            Assert.False(delete.PressConfirmed(asked));
            Assert.False(delete.Press());
            Assert.Equal(0, deleted);
        }

        [Fact]
        public void A_job_without_a_confirm_text_runs_on_either_press()
        {
            int pressed = 0;
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", new ButtonAction(() => pressed++));

            Assert.True(settings.Press());
            Assert.True(settings.PressConfirmed(settings.Action));
            Assert.Equal(2, pressed);
        }

        [Fact]
        public void A_yes_runs_only_the_action_the_user_was_asked_about()
        {
            var deleted = new List<string>();
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(() => deleted.Add("page A's item"), emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));
            ButtonAction asked = delete.Action;

            // While the question is open, the window's thread runs other work: another page puts its own item's action
            // in the place, with the same words.
            delete.Put("g1.delete", "trash-2",
                new ButtonAction(() => deleted.Add("page B's item"), emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete it?", null, "Delete")));
            Assert.Equal(asked.Confirm.Title, delete.Confirm.Title);
            Assert.Equal(asked.Confirm.Label, delete.Confirm.Label);

            Assert.False(delete.PressConfirmed(asked));
            Assert.Empty(deleted);
        }

        [Fact]
        public void A_yes_never_runs_an_action_whose_question_was_not_shown()
        {
            int deleted = 0;
            int overwritten = 0;
            var main = new ButtonSlot(ButtonScope.PerProduct, "a2.main", null,
                new ButtonAction(() => deleted++, emphasis: ButtonEmphasis.Destructive, confirm: new ConfirmRequest("Delete the project?", null, "Delete")));
            ButtonAction asked = main.Action;

            main.Put("a2.main", null, new ButtonAction(() => overwritten++, emphasis: ButtonEmphasis.Destructive,
                confirm: new ConfirmRequest("Overwrite every result sheet?", null, "Overwrite")));
            Assert.False(main.PressConfirmed(asked));
            main.Put("a2.main", null, new ButtonAction(() => overwritten++));
            Assert.False(main.PressConfirmed(asked));
            Assert.Equal(0, deleted);
            Assert.Equal(0, overwritten);

            // Put back, the action the user was asked about takes the yes.
            main.Put("a2.main", null, asked);
            Assert.True(main.PressConfirmed(asked));
            Assert.Equal(1, deleted);
            Assert.Equal(0, overwritten);
        }

        [Fact]
        public void A_yes_needs_the_action_it_answers()
        {
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(Nothing, confirm: new ConfirmRequest("Delete it?", null, "Delete")));

            Assert.Equal("asked", Assert.Throws<ArgumentNullException>(() => delete.PressConfirmed(null)).ParamName);
        }

        [Fact]
        public void Background_work_with_a_confirm_text_starts_only_once_confirmed()
        {
            int started = 0;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { started++; return new TaskCompletionSource<bool>().Task; },
                    confirm: new ConfirmRequest("Overwrite the schedule?", null, "Overwrite")));
            ButtonAction asked = write.Action;

            Assert.Equal("Overwrite the schedule?", write.Confirm.Title);
            Assert.Throws<InvalidOperationException>(() => write.Press());
            Assert.Equal(0, started);

            Assert.True(write.PressConfirmed(asked));
            Assert.True(write.Running.IsRunning);
            Assert.False(write.PressConfirmed(asked));
            Assert.Equal(1, started);
        }

        [Fact]
        public void A_confirm_text_is_asked_whatever_the_emphasis()
        {
            int ran = 0;
            var reset = new ButtonSlot(ButtonScope.PerProduct, "g1.reset", "rotate-ccw",
                new ButtonAction(() => ran++, confirm: new ConfirmRequest("Reset the page?", null, "Reset")));

            Assert.Equal(ButtonEmphasis.Secondary, reset.Emphasis);
            Assert.Throws<InvalidOperationException>(() => reset.Press());
            Assert.Equal(0, ran);
            Assert.True(reset.PressConfirmed(reset.Action));
            Assert.Equal(1, ran);
        }

        [Fact]
        public void Background_work_runs_with_progress_and_cancel_and_its_button_waits_for_it()
        {
            int started = 0;
            CancellationToken token = CancellationToken.None;
            IProgress<double> progress = null;
            TaskCompletionSource<bool> done = null;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) =>
                {
                    started++;
                    token = t;
                    progress = p;
                    done = new TaskCompletionSource<bool>();
                    return done.Task;
                }, emphasis: ButtonEmphasis.Primary));

            Assert.Null(write.Running);
            Assert.True(write.Press());

            Assert.Equal(1, started);
            var run = write.Running;
            Assert.NotNull(run);
            Assert.True(run.IsRunning);
            Assert.Null(run.Progress);
            Assert.Equal(ButtonState.Inactive, write.State);
            Assert.Equal(InactiveReason.CannotActNow, write.Reason);
            Assert.Null(write.ReasonText);
            Assert.False(write.Press());
            Assert.Equal(1, started);

            progress.Report(0.25);
            Assert.Equal(0.25, run.Progress);
            progress.Report(1);
            Assert.Equal(1.0, run.Progress);

            Assert.False(token.IsCancellationRequested);
            run.Cancel();
            Assert.True(token.IsCancellationRequested);
            Assert.True(run.IsRunning);

            done.SetCanceled();

            Assert.False(run.IsRunning);
            Assert.True(run.Task.IsCanceled);
            Assert.Equal(ButtonState.Active, write.State);
            Assert.Equal(InactiveReason.None, write.Reason);
            Assert.Same(run, write.Running);

            Assert.True(write.Press());
            Assert.Equal(2, started);
            Assert.NotSame(run, write.Running);
            Assert.True(write.Running.IsRunning);
        }

        [Fact]
        public void Background_work_that_fails_ends_its_run_and_the_button_can_act_again()
        {
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => done.Task));

            Assert.True(write.Press());
            var run = write.Running;
            var failure = new InvalidOperationException("The sheet is protected.");
            done.SetException(failure);

            Assert.False(run.IsRunning);
            Assert.True(run.Task.IsFaulted);
            Assert.Same(failure, run.Task.Exception.InnerException);
            Assert.Equal(ButtonState.Active, write.State);
        }

        [Fact]
        public void Progress_is_held_to_0_to_1_and_a_report_that_is_not_a_number_changes_nothing()
        {
            IProgress<double> progress = null;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { progress = p; return new TaskCompletionSource<bool>().Task; }));
            write.Press();
            var run = write.Running;

            progress.Report(double.NaN);
            Assert.Null(run.Progress);

            progress.Report(0.5);
            progress.Report(double.NaN);
            Assert.Equal(0.5, run.Progress);

            progress.Report(1.01);
            Assert.Equal(1.0, run.Progress);
            progress.Report(-0.01);
            Assert.Equal(0.0, run.Progress);
            progress.Report(double.PositiveInfinity);
            Assert.Equal(1.0, run.Progress);
            progress.Report(double.NegativeInfinity);
            Assert.Equal(0.0, run.Progress);
            Assert.True(run.IsRunning);
        }

        [Fact]
        public void Work_whose_steps_add_up_a_hair_past_1_ends_as_done()
        {
            // A hundred steps of 1/100 add up to a hair more than 1, which the work reports at its last row.
            double sum = 0;
            for (int row = 0; row < 100; row++)
                sum += 1.0 / 100;
            Assert.True(sum > 1);

            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) =>
                {
                    double done = 0;
                    for (int row = 0; row < 100; row++)
                    {
                        done += 1.0 / 100;
                        p.Report(done);
                    }
                    return Task.CompletedTask;
                }));

            Assert.True(write.Press());

            Assert.Equal(TaskStatus.RanToCompletion, write.Running.Task.Status);
            Assert.Equal(1.0, write.Running.Progress);
        }

        [Fact]
        public void Progress_reads_back_as_reported_to_within_a_billionth()
        {
            IProgress<double> progress = null;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { progress = p; return new TaskCompletionSource<bool>().Task; }));
            write.Press();
            var run = write.Running;

            foreach (double reported in new[] { 0.1, 1 / 3.0, 0.999999 })
            {
                progress.Report(reported);
                Assert.InRange(run.Progress.Value, reported - 1e-9, reported + 1e-9);
            }
        }

        [Fact]
        public void A_run_holds_no_field_wider_than_4_bytes()
        {
            // In 32-bit Excel the runtime aligns an object's fields to 4 bytes, so a wider field may straddle a cache
            // line, and each locked write across a line locks the bus (#330's merge gate). A reference is pointer-sized
            // and pointer-aligned, so it never straddles one.
            var wide = typeof(ButtonRun).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.FieldType == typeof(long) || f.FieldType == typeof(ulong)
                    || f.FieldType == typeof(double) || f.FieldType == typeof(decimal))
                .Select(f => f.Name);

            Assert.Empty(wide);
        }

        [Fact]
        public async Task Background_work_reports_from_its_own_thread()
        {
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => Task.Run(() =>
                {
                    for (int i = 1; i <= 100; i++)
                        p.Report(i / 100.0);
                })));

            Assert.True(write.Press());
            var run = write.Running;
            Assert.Same(run.Task, await Task.WhenAny(run.Task, Task.Delay(TimeSpan.FromSeconds(30))));

            Assert.Equal(1.0, run.Progress);
            Assert.False(run.IsRunning);
        }

        [Fact]
        public void Work_that_returns_no_task_is_refused_and_starts_no_run()
        {
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => null));

            Assert.Throws<InvalidOperationException>(() => write.Press());

            Assert.Null(write.Running);
            Assert.Equal(ButtonState.Active, write.State);
        }

        [Fact]
        public void Work_that_throws_before_it_starts_throws_to_the_press_and_starts_no_run()
        {
            var failure = new InvalidOperationException("The sheet is protected.");
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { throw failure; }));

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => write.Press()));

            Assert.Null(write.Running);
            Assert.Equal(ButtonState.Active, write.State);
        }

        [Fact]
        public void Cancel_after_the_work_ended_does_nothing()
        {
            CancellationToken token = CancellationToken.None;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { token = t; return Task.CompletedTask; }));

            Assert.True(write.Press());
            var run = write.Running;
            Assert.False(run.IsRunning);

            run.Cancel();
            run.Cancel();

            Assert.False(token.IsCancellationRequested);
            Assert.True(run.Task.IsCompleted);
            Assert.False(run.Task.IsCanceled);
        }

        [Fact]
        public void Running_work_whose_condition_says_no_gives_the_condition_s_words()
        {
            bool can = true;
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => done.Task, () => can, () => "Waiting for Excel"));
            Assert.True(write.Press());

            Assert.Equal(InactiveReason.CannotActNow, write.Reason);
            Assert.Null(write.ReasonText);

            can = false;

            Assert.Equal(InactiveReason.CannotActNow, write.Reason);
            Assert.Equal("Waiting for Excel", write.ReasonText);

            done.SetResult(true);

            Assert.Equal(InactiveReason.CannotActNow, write.Reason);
            Assert.Equal("Waiting for Excel", write.ReasonText);
            can = true;
            Assert.Equal(ButtonState.Active, write.State);
        }

        [Fact]
        public void A_place_given_an_action_refuses_what_a_place_given_a_job_refuses()
        {
            var action = new ButtonAction(Nothing);

            Assert.Equal("scope", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonSlot((ButtonScope)2, "g4.settings", "settings", action)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentNullException>(
                () => new ButtonSlot(ButtonScope.Fixed, null, "settings", action)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(
                () => new ButtonSlot(ButtonScope.Fixed, "  ", "settings", action)).ParamName);
            Assert.Equal("glyph", Assert.Throws<ArgumentException>(
                () => new ButtonSlot(ButtonScope.Fixed, "g4.settings", " ", action)).ParamName);

            int pressed = 0;
            var usage = new ButtonSlot(ButtonScope.PerProduct, "g4.usage", "gauge", new ButtonAction(() => pressed++));
            usage.LeaveOut();

            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => usage.Put(null, "book-open", action)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => usage.Put("", "book-open", action)).ParamName);
            Assert.Equal("glyph", Assert.Throws<ArgumentException>(() => usage.Put("rebarx.codes", "", action)).ParamName);

            Assert.Equal(ButtonState.LeftOut, usage.State);
            Assert.Equal("g4.usage", usage.Id);
            Assert.Equal("gauge", usage.Glyph);
            usage.Put("g4.usage", "gauge", new ButtonAction(() => pressed++));
            Assert.True(usage.Press());
            Assert.Equal(1, pressed);
        }

        [Fact]
        public void A_product_s_change_to_the_place_leaves_a_running_job_running()
        {
            CancellationToken token = CancellationToken.None;
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { token = t; return done.Task; }, emphasis: ButtonEmphasis.Primary));
            write.Press();
            var run = write.Running;

            write.Put("rebarx.codes", "book-open", new ButtonAction(Nothing));

            Assert.Null(write.Running);
            Assert.Equal(ButtonState.Active, write.State);
            Assert.True(run.IsRunning);
            run.Cancel();
            Assert.True(token.IsCancellationRequested);
            done.SetResult(true);
            Assert.False(run.IsRunning);
        }

        [Fact]
        public void Work_still_running_keeps_its_button_inactive_when_its_action_is_put_back()
        {
            int started = 0;
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonAction((t, p) => { started++; return done.Task; }, emphasis: ButtonEmphasis.Primary);
            var main = new ButtonSlot(ButtonScope.PerProduct, "a2.main", null, write);
            Assert.True(main.Press());
            var run = main.Running;

            // The user opens another page, whose main action fills the place, and comes back while the work runs.
            main.Put("a2.main", null, new ButtonAction(Nothing));
            Assert.Equal(ButtonState.Active, main.State);
            main.Put("a2.main", null, write);

            Assert.Same(run, main.Running);
            Assert.Equal(ButtonState.Inactive, main.State);
            Assert.Equal(InactiveReason.CannotActNow, main.Reason);
            Assert.False(main.Press());
            Assert.Equal(1, started);

            done.SetResult(true);
            Assert.Equal(ButtonState.Active, main.State);
            Assert.True(main.Press());
            Assert.Equal(2, started);
        }

        [Fact]
        public void Work_running_from_one_place_keeps_its_button_inactive_in_another()
        {
            int started = 0;
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonAction((t, p) => { started++; return done.Task; });
            var main = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null, write);
            var item = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null, write);

            Assert.True(main.Press());

            Assert.Same(main.Running, item.Running);
            Assert.Equal(ButtonState.Inactive, item.State);
            Assert.Equal(InactiveReason.CannotActNow, item.Reason);
            Assert.False(item.Press());
            Assert.Equal(1, started);

            done.SetResult(true);
            Assert.Equal(ButtonState.Active, item.State);
        }

        [Fact]
        public void A_running_job_keeps_its_place_inactive_while_hidden_and_shown_again()
        {
            var done = new TaskCompletionSource<bool>();
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => done.Task));
            write.Press();

            write.Hide();
            Assert.Equal(ButtonState.Hidden, write.State);
            write.Show();

            Assert.Equal(ButtonState.Inactive, write.State);
            Assert.Equal(InactiveReason.CannotActNow, write.Reason);
            done.SetResult(true);
            Assert.Equal(ButtonState.Active, write.State);
        }

        [Fact]
        public void A_shortcut_is_a_key_with_ctrl_shift_or_alt()
        {
            var activity = new ButtonShortcut(ConsoleKey.A, ConsoleModifiers.Control | ConsoleModifiers.Shift);
            var refresh = new ButtonShortcut(ConsoleKey.F5);

            Assert.Equal(ConsoleKey.A, activity.Key);
            Assert.Equal(ConsoleModifiers.Control | ConsoleModifiers.Shift, activity.Modifiers);
            Assert.Equal(ConsoleKey.F5, refresh.Key);
            Assert.Equal((ConsoleModifiers)0, refresh.Modifiers);
            Assert.Equal(ConsoleModifiers.Alt, new ButtonShortcut(ConsoleKey.F4, ConsoleModifiers.Alt).Modifiers);

            var same = new ButtonShortcut(ConsoleKey.A, ConsoleModifiers.Shift | ConsoleModifiers.Control);
            Assert.Equal(activity, same);
            Assert.True(activity == same);
            Assert.False(activity != same);
            Assert.Equal(activity.GetHashCode(), same.GetHashCode());

            var other = new ButtonShortcut(ConsoleKey.A, ConsoleModifiers.Control);
            Assert.NotEqual(activity, other);
            Assert.True(activity != other);
            Assert.NotEqual(activity.GetHashCode(), other.GetHashCode());
            Assert.NotEqual(activity, new ButtonShortcut(ConsoleKey.B, ConsoleModifiers.Control | ConsoleModifiers.Shift));
            Assert.False(activity.Equals(null));
            Assert.False(activity == null);
            Assert.False(null == activity);
            Assert.True(null != activity);
            Assert.True((ButtonShortcut)null == null);

            Assert.True(activity.Equals((object)same));
            Assert.False(activity.Equals((object)other));
            Assert.False(activity.Equals((object)"Ctrl+Shift+A"));
        }

        [Fact]
        public void A_shortcut_with_a_key_or_modifiers_the_keyboard_lacks_is_refused()
        {
            Assert.Equal("key", Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonShortcut((ConsoleKey)0)).ParamName);
            Assert.Equal("key", Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonShortcut((ConsoleKey)7)).ParamName);
            Assert.Equal("key", Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonShortcut((ConsoleKey)255)).ParamName);
            Assert.Equal("modifiers", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ButtonShortcut(ConsoleKey.A, (ConsoleModifiers)8)).ParamName);
        }
    }
}

using System;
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
                Assert.False(slot.Press());
                Assert.False(slot.PressConfirmed());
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
            var back = NavigationButtons.Back(new NavigationHistory());
            var slot = new ButtonSlot(ButtonScope.PerProduct, "e1.retry", "rotate-cw", new ButtonAction(Nothing, () => false));

            Assert.Equal(InactiveReason.CannotActNow, back.Reason);
            Assert.Null(back.ReasonText);
            Assert.Equal(InactiveReason.CannotActNow, slot.Reason);
            Assert.Null(slot.ReasonText);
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
        public void An_action_carries_its_emphasis_confirm_text_and_shortcut()
        {
            var settingsKey = new ButtonShortcut(ConsoleKey.OemComma, ConsoleModifiers.Control);
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", new ButtonAction(Nothing, shortcut: settingsKey));
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(Nothing, emphasis: ButtonEmphasis.Destructive, confirmText: "Delete it?"));

            Assert.Equal(ButtonEmphasis.Secondary, settings.Emphasis);
            Assert.Null(settings.ConfirmText);
            Assert.Equal(settingsKey, settings.Shortcut);

            Assert.Equal(ButtonEmphasis.Destructive, delete.Emphasis);
            Assert.Equal("Delete it?", delete.ConfirmText);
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
                Assert.Null(action.ConfirmText);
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
            Assert.Null(usage.ConfirmText);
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
        public void A_blank_confirm_text_is_refused()
        {
            Assert.Equal("confirmText", Assert.Throws<ArgumentException>(
                () => new ButtonAction(Nothing, confirmText: "")).ParamName);
            Assert.Equal("confirmText", Assert.Throws<ArgumentException>(
                () => new ButtonAction((t, p) => Task.CompletedTask, confirmText: "  ")).ParamName);
        }

        [Fact]
        public void A_product_s_action_put_in_a_place_brings_its_own_emphasis_confirm_text_and_shortcut()
        {
            var key = new ButtonShortcut(ConsoleKey.Delete);
            var slot = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(Nothing, emphasis: ButtonEmphasis.Destructive, confirmText: "Delete it?", shortcut: key));

            slot.Put("rebarx.codes", "book-open", new ButtonAction(Nothing));

            Assert.Equal(ButtonEmphasis.Secondary, slot.Emphasis);
            Assert.Null(slot.ConfirmText);
            Assert.Null(slot.Shortcut);
            Assert.Equal(ButtonState.Active, slot.State);

            slot.Put("g1.delete", "trash-2", (ButtonAction)null);

            Assert.Equal(InactiveReason.NotDecided, slot.Reason);
            Assert.Null(slot.ConfirmText);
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
            var upgrade = new ButtonSlot(ButtonScope.PerProduct, "g4.upgrade", "circle-arrow-up");
            upgrade.LeaveOut();

            upgrade.Put("rebarx.codes", "book-open", new ButtonAction(Nothing));

            Assert.Equal(ButtonState.Active, upgrade.State);
        }

        [Fact]
        public void A_job_with_a_confirm_text_runs_only_once_confirmed()
        {
            int deleted = 0;
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(() => deleted++, emphasis: ButtonEmphasis.Destructive, confirmText: "Delete it?"));

            Assert.Equal(ButtonState.Active, delete.State);
            Assert.Throws<InvalidOperationException>(() => delete.Press());
            Assert.Equal(0, deleted);

            Assert.True(delete.PressConfirmed());
            Assert.Equal(1, deleted);
        }

        [Fact]
        public void A_confirmed_press_does_nothing_where_a_press_would_do_nothing()
        {
            int deleted = 0;
            bool can = false;
            var delete = new ButtonSlot(ButtonScope.PerProduct, "g1.delete", "trash-2",
                new ButtonAction(() => deleted++, () => can, confirmText: "Delete it?"));

            Assert.False(delete.PressConfirmed());
            Assert.False(delete.Press());

            can = true;
            delete.Hide();
            Assert.False(delete.PressConfirmed());
            Assert.False(delete.Press());

            delete.Show();
            delete.LeaveOut();
            Assert.False(delete.PressConfirmed());
            Assert.False(delete.Press());
            Assert.Equal(0, deleted);
        }

        [Fact]
        public void A_job_without_a_confirm_text_runs_on_either_press()
        {
            int pressed = 0;
            var settings = new ButtonSlot(ButtonScope.Fixed, "g4.settings", "settings", new ButtonAction(() => pressed++));

            Assert.True(settings.Press());
            Assert.True(settings.PressConfirmed());
            Assert.Equal(2, pressed);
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
        public void Progress_is_a_fraction_from_0_to_1()
        {
            IProgress<double> progress = null;
            var write = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((t, p) => { progress = p; return new TaskCompletionSource<bool>().Task; }));
            write.Press();
            var run = write.Running;

            progress.Report(0);
            Assert.Equal(0.0, run.Progress);

            foreach (var wrong in new[] { -0.01, 1.01, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
                Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => progress.Report(wrong)).ParamName);

            Assert.Equal(0.0, run.Progress);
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
            Assert.True((ButtonShortcut)null == null);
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

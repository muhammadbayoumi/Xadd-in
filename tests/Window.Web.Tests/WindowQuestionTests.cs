using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class WindowQuestionTests : IDisposable
    {
        private readonly List<XElement> sent = new();
        private readonly List<CardAnswer> answers = new();
        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly WindowFrame frame;
        private Action run;

        public WindowQuestionTests()
        {
            var job = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "job", "check", () => run()), "Job");
            frame = new WindowFrame(json =>
            {
                using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
                sent.Add(XElement.Load(reader));
            }, action => action(), regions, new FramePlaces(() => new[] { job }));
        }

        public void Dispose() => frame.Dispose();
        private WindowQuestion Save(Action<CardAnswer> answer = null) => new("Save the changes to Tower A?",
            "If you don't save them, they are lost.", "Cancel", "Don't save", "Save", answer ?? answers.Add);
        private XElement Ask => sent.Last().Element("ask");
        private int[] Numbers => Ask.Descendants("press").Select(p => (int)p).ToArray();
        private FrameAnswer Press(int number) => frame.Receive(PageMessage.Read(
            WebMessages.Message("press").Add("button", number).Add("confirmed", false).ToString()));

        [Fact]
        public void Only_one_answer_and_no_Pressing()
        {
            int pressing = 0;
            frame.Pressing += () => pressing++;
            frame.Ask(Save());
            Assert.Single(sent);
            Assert.Equal("Save the changes to Tower A?", (string)Ask.Element("title"));
            Assert.Equal("If you don't save them, they are lost.", (string)Ask.Element("text"));
            Assert.Equal(new[] { "cancel", "second", "action" }, Ask.Descendants("answer").Select(e => e.Value));
            Assert.Equal(new[] { "Cancel", "Don't save", "Save" }, Ask.Descendants("label").Select(e => e.Value));
            var numbers = Numbers;
            Assert.Equal(3, numbers.Distinct().Count());
            Assert.Equal(FrameAnswer.Done, Press(numbers[1]));
            Assert.Null(Ask);
            Assert.Equal(FrameAnswer.Dropped, Press(numbers[1]));
            Assert.Equal(0, pressing);
            Assert.Equal(new[] { CardAnswer.Second }, answers);
        }

        [Fact]
        public void Reload_and_sidebar_change_keep_the_numbers()
        {
            frame.Ask(Save());
            var first = Numbers;
            frame.Ready();
            Assert.Equal(first, Numbers);
            regions.Change(s => s.ToggleSidebar());
            Assert.Equal(3, sent.Count);
            Assert.Equal(first, Numbers);
        }

        [Fact]
        public void An_answer_can_ask_again_behind_a_waiting_question()
        {
            frame.Ask(Save(answer =>
            {
                answers.Add(answer);
                frame.Ask(Save());
            }));
            var first = Numbers;
            frame.Ask(new WindowQuestion("Continue?", null, "Cancel", null, "Continue", answers.Add));
            Assert.Single(sent);
            Press(first[2]);
            Assert.Equal(new[] { "cancel", "action" }, Ask.Descendants("answer").Select(e => e.Value));
            Assert.Equal("null", (string)Ask.Element("text").Attribute("type"));
            var next = Numbers;
            Assert.Empty(first.Intersect(next));
            Press(first[2]);
            Press(next[0]);
            Assert.Empty(first.Concat(next).Intersect(Numbers));
            Press(Numbers[1]);
            Assert.Equal(new[] { CardAnswer.Action, CardAnswer.Cancel, CardAnswer.Second }, answers);
            Assert.Null(Ask);
        }

        [Fact]
        public void An_answer_during_a_button_job_is_taken_once()
        {
            run = () =>
            {
                frame.Ask(Save());
                int cancel = Numbers[0];
                Press(cancel);
                Press(cancel);
            };
            frame.Ready();
            Press((int)sent.Single().Element("top").Descendants("press").Single());
            Assert.Equal(new[] { CardAnswer.Cancel }, answers);
            Assert.Null(Ask);
        }

        [Fact]
        public void A_question_inside_an_answer_is_shown_before_that_ends()
        {
            frame.Ask(Save(_ =>
            {
                frame.Ask(Save());
                Assert.NotNull(Ask);
                Press(Numbers[1]);
                Assert.Equal(new[] { CardAnswer.Second }, answers);
            }));
            Press(Numbers[2]);
            Assert.Null(Ask);
            Assert.Equal(new[] { CardAnswer.Second }, answers);
        }

        [Fact]
        public void An_answer_that_throws_is_over_and_the_next_is_shown()
        {
            int told = 0;
            frame.Ask(Save(_ => { told++; throw new InvalidOperationException(); }));
            frame.Ask(Save());
            var first = Numbers;
            Assert.Throws<InvalidOperationException>(() => Press(first[2]));
            Assert.NotEmpty(Numbers);
            Assert.Empty(first.Intersect(Numbers));
            Press(first[2]);
            Assert.Equal(1, told);
            Assert.Empty(answers);
        }

        [Fact]
        public void An_answer_that_ends_the_window_sends_nothing()
        {
            frame.Ask(Save(_ => frame.Dispose()));
            frame.Ask(Save());
            int before = sent.Count;
            Assert.Equal(FrameAnswer.Done, Press(Numbers[2]));
            Assert.Equal(before, sent.Count);
            Assert.Empty(answers);
        }

        [Fact]
        public void The_same_question_again_has_other_numbers()
        {
            var question = Save();
            frame.Ask(question);
            frame.Ask(question);
            var first = Numbers;
            Press(first[1]);
            Assert.Empty(first.Intersect(Numbers));
            foreach (int old in first) Assert.Equal(FrameAnswer.Dropped, Press(old));
            Assert.Equal(new[] { CardAnswer.Second }, answers);
        }

        [Fact]
        public void A_confirmed_press_is_no_answer()
        {
            frame.Ask(Save());
            Assert.Equal(FrameAnswer.Dropped, frame.Receive(PageMessage.Read(
                WebMessages.Message("press").Add("button", Numbers[2]).Add("confirmed", true).ToString())));
            Assert.Empty(answers);
            Assert.NotNull(Ask);
        }

        [Fact]
        public void Three_questions_come_in_their_order()
        {
            var got = new List<string>();
            WindowQuestion Named(string name) => new(name, null, "Cancel", null, "OK", _ => got.Add(name));
            foreach (string name in new[] { "a", "b", "c" }) frame.Ask(Named(name));
            for (int i = 0; i < 3; i++) Press(Numbers[0]);
            Assert.Equal(new[] { "a", "b", "c" }, got);
        }

        [Fact]
        public void Disposal_forgets_the_queue()
        {
            frame.Ask(Save());
            frame.Ask(Save());
            frame.Dispose();
            frame.Ask(Save());
            Assert.Equal(FrameAnswer.Dropped, Press(Numbers[2]));
            Assert.Empty(answers);
            Assert.Single(sent);
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.ProjectList;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>A window whose user answers as the test says, and whose thread runs what was posted when the test says.</summary>
    internal sealed class MadeUpWindow : IProjectWindow
    {
        private readonly ConcurrentQueue<Action> _posted = new ConcurrentQueue<Action>();
        private int _posts;

        /// <summary>The files the user names, one after another; null to cancel. With none left, it is <see cref="Rig.Ramp"/>.</summary>
        internal readonly Queue<string> Chosen = new Queue<string>(), ToOpen = new Queue<string>();
        internal readonly Queue<ClosingAnswer> Answers = new Queue<ClosingAnswer>();
        internal readonly List<ClosingQuestion> Asked = new List<ClosingQuestion>();
        internal readonly List<ConfirmRequest> Confirmed = new List<ConfirmRequest>();
        internal readonly List<string> AskedWhere = new List<string>();
        internal OpenProject Typing, Shown;
        internal string TableName;
        public string CurrentTableName(OpenProject project) => TableName;
        internal OpenProject Visited;
        public void GoToTyping(OpenProject project) => Visited = project;
        internal string CannotEnd;
        internal bool MayGo, IsSure = true;
        internal int ShownProjects, Shows, Minimized;
        internal Exception Throws;

        /// <summary>The answer to the last question for a name, for a dialog that gives it though it failed.</summary>
        internal Action<string, bool> Late;
        internal Action Ending = () => { };

        /// <summary>The question that no answer was given to yet.</summary>
        internal Action<ClosingAnswer> Waits;

        /// <summary>A page that takes its time to finish the typing.</summary>
        internal bool IsSlow;
        private readonly List<Action> _ending = new List<Action>();

        /// <summary>Every page that takes its time has finished its typing by now, each its own.</summary>
        internal void EndsTyping()
        {
            List<Action> ending = _ending.ToList();
            _ending.Clear();
            foreach (Action ends in ending) ends();
        }

        internal int Posts => Volatile.Read(ref _posts);

        // Every member but Post is the window's own thread's.
        private readonly int _thread = Environment.CurrentManagedThreadId;

        private void OnThread() => Assert.Equal(_thread, Environment.CurrentManagedThreadId);

        public bool IsTyping(OpenProject project)
        {
            OnThread();
            return project == Typing;
        }

        public void EndTyping(OpenProject project, Action<string> ended)
        {
            OnThread();
            // Only what is typed in this project's pages.
            void Ends()
            {
                bool isMine = project == Typing || Typing == null;
                if (CannotEnd == null && isMine) { Typing = null; Ending(); }
                ended(isMine ? CannotEnd : null);
            }
            if (IsSlow) _ending.Add(Ends);
            else Ends();
        }

        public void AskWhere(OpenProject project, Action<string, bool> chosen)
        {
            Late = chosen;
            if (Throws != null) throw Throws;
            AskedWhere.Add(project.Name);
            chosen(Chosen.Count == 0 ? Rig.Ramp : Chosen.Dequeue(), MayGo);
        }

        public void AskWhatToOpen(Action<string> chosen) => chosen(ToOpen.Dequeue());

        public void Ask(ClosingQuestion question, Action<ClosingAnswer> answered)
        {
            Asked.Add(question);
            if (Answers.Count > 0) answered(Answers.Dequeue());
            else Waits = answered;
        }

        public void Confirm(ConfirmRequest question, Action<bool> answered)
        {
            Confirmed.Add(question);
            answered(IsSure);
        }

        public void Show(OpenProject project)
        {
            OnThread();
            Shown = project;
            Shows++;
        }

        public void ShowProjects() => ShownProjects++;

        public void Minimize()
        {
            OnThread();
            Minimized++;
        }

        public void Post(Action action)
        {
            _posted.Enqueue(action);
            Interlocked.Increment(ref _posts);
        }

        internal void Run() { while (_posted.TryDequeue(out Action action)) action(); }

        /// <summary>Does something that another thread ends, waits until that has posted so often, and runs it here.</summary>
        internal void RunAfter(Action action, int posts)
        {
            WaitAfter(action, posts);
            Run();
        }

        internal void WaitAfter(Action action, int posts)
        {
            int wanted = Posts + posts;
            action();
            Assert.True(SpinWait.SpinUntil(() => Posts >= wanted, TimeSpan.FromSeconds(20)), "The other thread did not end.");
        }
    }
}

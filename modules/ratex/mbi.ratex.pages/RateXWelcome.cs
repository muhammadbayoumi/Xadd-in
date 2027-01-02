using System;
using System.Collections.Generic;
using mbi.platform.projects;
using mbi.ratex.core;
using mbi.ratex.project;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.ratex.pages
{
    public static class RateXWelcome
    {
        public static ProjectWelcome Create(ProjectPlaces places, ProjectFormat format, Func<string, ProjectFormat, ProjectFileRead> read,
            IReadOnlyDictionary<string, string> last = null, Action<IReadOnlyDictionary<string, string>> remember = null)
        {
            PageAction Line(string id, string label, string glyph, Action run) =>
                new PageAction("ratex.start." + id, label, glyph, new ButtonAction(run));

            ProjectWelcome welcome = null;
            void Configure()
            {
                welcome.Setup = new PricingForm(new PricingDraft(DateTime.Today, last), draft =>
                    places.StartNew(project =>
                    {
                        WelcomeInputs.StartQuick(project, draft);
                        last = draft.Preferences();
                        remember?.Invoke(last);
                    }));
            }
            var choice = new PageChoice("ratex.start", "New project", "plus", new[] {
                Line("quick", "Quick Price", "gauge", Configure),
                Line("blank", "Blank project", "plus", () => places.StartNew(WelcomeInputs.Blank)),
                Line("template", "From template", "layers-2", () => places.StartNew(WelcomeInputs.Roadworks)),
                Line("copy", "From existing project", "copy", () => places.StartFromFile(path => WelcomeInputs.Copy(read(path, format)))),
                Line("import", "Import BOQ", "upload", () => places.StartFromFile(path => WelcomeInputs.Import(read(path, WelcomeInputs.BillFormat))))
            }, ButtonEmphasis.Primary);
            welcome = new ProjectWelcome("Welcome to RateX", choice, 1, 4);
            return welcome;
        }
    }
}

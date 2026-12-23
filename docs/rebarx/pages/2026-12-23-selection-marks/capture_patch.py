from pathlib import Path
p=Path('tools/gallery/RebarXScenarios.cs'); s=p.read_bytes().decode()
a='("clay-dark", PackRegistry.ClayDark) })'; assert s.count(a)==1
s=s.replace(a,'("clay-dark", PackRegistry.ClayDark), ("mint-light", PackRegistry.SupabaseLight), ("mint-dark", PackRegistry.SupabaseDark) })')
b='                foreach (string page in Pages)\r\n                    yield return Make(pack.Item1 + "-data-" + page'; assert s.count(b)==1
s=s.replace(b,'''                foreach (string page in new[] { RebarXContent.PileTypesPage, RebarXContent.PilesPage, RebarXContent.CagePage })
                    foreach (bool range in new[] { false, true })
                        yield return Make(pack.Item1 + (range ? "-1887-range-" : "-1887-one-") + page, () => OpenTakingData(theme, newWorkbook: false), page, after: f => Select1887(f, range));
'''.replace('\n','\r\n')+b)
c='        private static Scenario NoSheet2('; assert s.count(c)==1
s=s.replace(c,'''        private static IEnumerable<Control> Within1887(Control c) => c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(Within1887(x)));

        private static void Select1887(Form form, bool range)
        {
            Application.DoEvents();
            var all = Within1887(form).OfType<TableEditor>().ToList();
            TableEditor e = all.FirstOrDefault(t => t.RowCount > 1);
            if (e == null) throw new InvalidOperationException("tables: " + string.Join("; ", all.Select(t => t.Visible + " " + t.RowCount)));
            e.Tag = "1887";
            var cols = e.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.Name != "mbi.delete").OrderBy(c => c.DisplayIndex).ToList();
            e.SetFinding(e.Rows[1].Tag as TableEditorRow, cols[2].Name, mbi.platform.validation.Severity.Error, "An error to look at.");
            if (e.RowCount > 3) e.SetFinding(e.Rows[2].Tag as TableEditorRow, cols[2].Name, mbi.platform.validation.Severity.Warning, "A warning to look at.");
            form.Activate();
            e.Focus();
            e.CurrentCell = e.Rows[0].Cells[cols[1].Index];
            if (!range) return;
            for (int r = 0; r < 2; r++) for (int c = 1; c < 4; c++) e.Rows[r].Cells[cols[c].Index].Selected = true;
        }

'''.replace('\n','\r\n')+c)
p.write_bytes(s.encode())

q=Path('platform/mbi.platform/Window/Table/TableEditor.cs'); t=q.read_bytes().decode(); k='SelectionShown => ContainsFocus ||'; assert t.count(k)==1
q.write_bytes(t.replace(k,'SelectionShown => (Tag as string) == "1887" || ContainsFocus ||').encode())

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.ratex.core;

namespace mbi.ratex.project
{
    // Starting inputs only. The source is never the destination of a new project's Save.
    public static class WelcomeInputs
    {
        public static void StartQuick(OpenProject project, PricingDraft draft)
        {
            if (!draft.Ready) throw new InvalidOperationException(draft.AvailabilityError ?? draft.WorkError ?? "Confirm the national average.");
            var batch = EmptyBill(project);
            batch.InsertRow(PricingInputs.Schema.TableId, 0, PricingInputs.Cells(draft));
            var table = QuickPriceProduct.Inputs.TableId;
            var row = project.Edits.Current.Tables[table].Rows.Single();
            var key = new RowRef(row.Key, row.SheetRow);
            batch.Set(table, key, QuickPriceProduct.Hours, QuickPriceProduct.Value(draft.HoursPerDay));
            foreach (var field in new[] { QuickPriceProduct.Hire, QuickPriceProduct.Diesel, QuickPriceProduct.Wage })
                batch.Set(table, key, field, QuickPriceProduct.Value((decimal)row[field].Number * draft.SampleFactor));
            Submit(project, batch);
        }

        public static void Blank(OpenProject project) => Submit(project, EmptyBill(project));

        public static void Roadworks(OpenProject project)
        {
            var book = new ItemBook(project);
            string problem = book.Apply("add", "", field => "FIL-0001|BAS-0001|PRI-0001|ASP-0001", out _);
            if (problem != null) throw new InvalidOperationException(problem);
        }

        private static EditBatch EmptyBill(OpenProject project)
        {
            var batch = new EditBatch("Start a project");
            foreach (var row in project.Edits.Current.Tables[ItemBook.Schema.TableId].Rows)
                batch.DeleteRow(ItemBook.Schema.TableId, new RowRef(row.Key, row.SheetRow));
            return batch;
        }

        private static void Submit(OpenProject project, EditBatch batch)
        {
            var result = project.Edits.Submit(batch);
            if (result.Status == EditStatus.Refused) throw new InvalidOperationException(result.Detail);
        }

        private static void Check(ProjectFileRead file, string required)
        {
            if (file.Outcome != FileOutcome.Read || file.Missing.Any(id => id != PricingInputs.Schema.TableId)) throw new InvalidOperationException(required);
            if (file.ReadOnlyReason != null) throw new InvalidOperationException(file.ReadOnlyReason);
            if (file.Unread.Count != 0 || file.Formulas.Count != 0)
                throw new InvalidOperationException("Use a workbook with values in all input cells. Check for formulas and unreadable cells.");
        }

        private static IEnumerable<Dictionary<string, CellValue>> Rows(TableContent table) =>
            table.Rows.Where(row => row.Any(cell => !cell.IsBlank)).Select(row =>
                table.Headers.Select((header, i) => (header, i)).ToDictionary(
                    entry => entry.header, entry => row[entry.i], StringComparer.OrdinalIgnoreCase));

        public static Action<OpenProject> Copy(ProjectFileRead file)
        {
            Check(file, "Choose a saved RateX project with excavation inputs and items.");
            var inputs = Rows(file.Tables.Single(t => t.TableId == QuickPriceProduct.Inputs.TableId)).Single();
            var items = Rows(file.Tables.Single(t => t.TableId == ItemBook.Schema.TableId)).ToArray();
            var pricing = Rows(file.Tables.Single(t => t.TableId == PricingInputs.Schema.TableId)).SingleOrDefault();
            return project =>
            {
                var batch = EmptyBill(project);
                var row = project.Edits.Current.Tables[QuickPriceProduct.Inputs.TableId].Rows.Single();
                foreach (var column in QuickPriceProduct.Inputs.Columns)
                    batch.Set(QuickPriceProduct.Inputs.TableId, new RowRef(row.Key, row.SheetRow), column.Header, inputs[column.Header]);
                foreach (var item in items) batch.InsertRow(ItemBook.Schema.TableId, 0, item);
                if (pricing != null) batch.InsertRow(PricingInputs.Schema.TableId, 0, pricing);
                Submit(project, batch);
            };
        }

        // The first import path accepts a structured, unpriced Excel BOQ. Never infer a unit rate from description text.
        private static readonly TableSchema Boq = new TableSchema("boq", "BOQ", Array.Empty<string>(), new[] {
            new ColumnSpec("Code", ColumnType.Text, true), new ColumnSpec("Description", ColumnType.Text, true),
            new ColumnSpec("Unit", ColumnType.Text, true), new ColumnSpec("Quantity", ColumnType.Number, true)
        }, new TableSheetLayout("BOQ"));
        public static readonly ProjectFormat BillFormat = new ProjectFormat("BOQ", 1, new[] { Boq });

        public static Action<OpenProject> Import(ProjectFileRead file)
        {
            const string required = "Choose an .xlsx file with an Excel table named BOQ and columns Code, Description, Unit and Quantity.";
            Check(file, required);
            var table = file.Tables.Single();
            if (Boq.Columns.Any(c => !table.Headers.Contains(c.Header, StringComparer.OrdinalIgnoreCase)))
                throw new InvalidOperationException(required);
            var items = Rows(table).Select(row =>
            {
                string Text(string key) => row[key].Text?.Trim() ?? "";
                string code = Text("Code"), description = Text("Description"), unit = Text("Unit");
                var quantity = row["Quantity"];
                if (new[] { code, description, unit }.Any(s => s.Length == 0 || s.Length > 255) ||
                    quantity.Kind != CellKind.Number || !(quantity.Number > 0 && quantity.Number <= 1e9))
                    throw new InvalidOperationException("Check the code, description, unit and positive quantity of each BOQ item.");
                return new BillLine("", code, description, unit, "Pricing inputs required", null, amount: (decimal)quantity.Number);
            }).ToArray();
            if (items.Length == 0) throw new InvalidOperationException("The BOQ table contains no items.");
            return project =>
            {
                var batch = EmptyBill(project);
                foreach (var item in items)
                    batch.InsertRow(ItemBook.Schema.TableId, 0, ItemBook.Cells(Guid.NewGuid().ToString("N"), "line", item, item.Amount));
                Submit(project, batch);
            };
        }
    }
}

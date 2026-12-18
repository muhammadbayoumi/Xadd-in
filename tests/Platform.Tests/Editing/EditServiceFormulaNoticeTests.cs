using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// The owner's answer on #793, option 1: a row deleted from a table that has formulas comes back as values on undo,
    /// and the undo's ticket carries a notice that says so.
    /// </summary>
    public partial class EditServiceTests
    {
        [Fact]
        public void Undoing_a_delete_in_a_table_with_formulas_brings_the_values_back_with_a_notice()
        {
            Rig rig = Three();
            rig.Script.Formulas = true;
            rig.Service.Reload();
            Assert.True(rig.Table.HasFormulas);
            rig.Script.Formulas = false;
            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5))).Status);

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.RowsBackWithoutFormulas, ticket.Notice);
            Assert.Equal(N(20), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Undoing_a_delete_in_a_table_without_formulas_has_no_notice()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.None, ticket.Notice);
        }

        [Fact]
        public void Undoing_a_set_in_a_table_with_formulas_has_no_notice()
        {
            Rig rig = Three();
            rig.Script.Formulas = true;
            rig.Service.Reload();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            EditTicket ticket = rig.Service.Undo();

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.None, ticket.Notice);
        }

        [Fact]
        public void Redoing_an_insert_whose_undo_deleted_it_from_a_table_with_formulas_has_the_notice()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("New row").InsertRow("items", 3, NewRow(4, "d")));
            rig.Script.Formulas = true;
            rig.Service.Reload();
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            EditTicket ticket = rig.Service.Redo();

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.RowsBackWithoutFormulas, ticket.Notice);
        }

        [Fact]
        public void A_new_edit_has_no_notice_even_in_a_table_with_formulas()
        {
            Rig rig = Three();
            rig.Script.Formulas = true;
            rig.Service.Reload();

            EditTicket ticket = rig.Service.Submit(new EditBatch("New row").InsertRow("items", 3, NewRow(4, "d")));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.None, ticket.Notice);
        }

        [Fact]
        public void A_waiting_undo_written_later_carries_the_notice_on_its_ended_ticket()
        {
            Rig rig = Three();
            rig.Script.Formulas = true;
            rig.Service.Reload();
            rig.Script.Formulas = false;
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5)));
            rig.Store.FailNext(WriteOutcome.Busy, 1);
            Assert.Equal(EditStatus.Waiting, rig.Service.Undo().Status);

            Assert.Equal(0, rig.Service.RetryPending());

            EditTicket ended = rig.Ended.Last();
            Assert.Equal(EditStatus.Written, ended.Status);
            Assert.Equal(EditNotice.RowsBackWithoutFormulas, ended.Notice);
        }
    }
}

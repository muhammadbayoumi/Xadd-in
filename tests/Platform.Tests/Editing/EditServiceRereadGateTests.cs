using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t6: #805 gate, architecture SHOULD-1 to SHOULD-3 (the reviewer's demonstrations).</summary>
    public partial class EditServiceTests
    {
        [Fact]
        public void A_hand_edit_read_before_an_edit_on_its_table_is_named_manual()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_remote_change_in_another_table_read_before_an_edit_is_named_remote()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");

            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            ModelChange remote = rig.Changes.First();
            Assert.Equal(ChangeOrigin.Remote, remote.Origin);
            Assert.Equal(new[] { "parts" }, remote.Tables);
            Assert.Equal(new[] { "items" }, rig.Changes.Last().Tables);
        }

        [Fact]
        public void A_hand_edit_read_before_an_undo_is_named_manual()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Changes.Clear();

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_remote_mark_whose_read_is_refused_once_keeps_its_origin()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");
            rig.Script.ReadsRefused = 1;

            rig.Service.RetryPending();
            rig.Service.RetryPending();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Remote, change.Origin);
        }

        [Fact]
        public void A_manual_mark_whose_read_is_refused_keeps_its_origin_through_the_next_edit()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Script.ReadsRefused = 1;
            rig.Service.ReadChanged();

            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_fault_close_asks_before_it_tries_anything()
        {
            Rig rig = Waiting(1);
            int calls = rig.Store.Calls;
            rig.Script.ThrowNext = true;

            CloseCheck check = rig.Service.BeforeClose(ClosePath.Fault);

            Assert.False(check.CanClose);
            Assert.Equal(new[] { CloseChoice.RetryNow, CloseChoice.Discard }, check.Choices);
            Assert.Single(rig.Service.Pending);
            Assert.Equal(calls, rig.Store.Calls);
        }
    }
}

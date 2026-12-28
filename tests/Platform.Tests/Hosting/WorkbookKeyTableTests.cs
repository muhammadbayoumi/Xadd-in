using System;
using System.Linq;
using System.Collections.Generic;
using mbi.platform.hosting;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>The held workbooks and their stable keys (H1 task 5, #557).</summary>
    public class WorkbookKeyTableTests
    {
        private sealed class Book
        {
        }

        [Fact]
        public void The_same_book_keeps_its_key_and_shows_its_new_name()
        {
            var table = new WorkbookKeyTable<Book>();
            var book = new Book();

            var first = table.RefFor(book, "Piles.xlsx", out bool addedFirst);
            var second = table.RefFor(book, "Piles v2.xlsx", out bool addedSecond);   // after a Save As

            Assert.True(addedFirst);
            Assert.False(addedSecond);
            Assert.Equal(first.Key, second.Key);
            Assert.Equal("Piles v2.xlsx", second.DisplayName);
            Assert.Equal(1, table.Count);
        }

        [Fact]
        public void Two_books_get_two_keys_even_with_one_name()
        {
            var table = new WorkbookKeyTable<Book>();

            var a = table.RefFor(new Book(), "Book1", out _);
            var b = table.RefFor(new Book(), "Book1", out _);

            Assert.NotEqual(a.Key, b.Key);
            Assert.Equal(2, table.Count);
        }

        [Fact]
        public void A_key_is_minted_not_derived_from_the_name()
        {
            var table = new WorkbookKeyTable<Book>();

            var reference = table.RefFor(new Book(), "Piles.xlsx", out _);

            Assert.StartsWith("wb-", reference.Key, StringComparison.Ordinal);
            Assert.Equal(35, reference.Key.Length);
            Assert.DoesNotContain("Piles", reference.Key, StringComparison.Ordinal);
        }

        [Fact]
        public void TryFind_finds_by_key_ordinally()
        {
            var table = new WorkbookKeyTable<Book>();
            var book = new Book();
            var reference = table.RefFor(book, "Piles.xlsx", out _);

            Assert.True(table.TryFind(reference.Key, out var found));
            Assert.Same(book, found);
            Assert.False(table.TryFind(reference.Key.ToUpperInvariant(), out var missed));
            Assert.Null(missed);
            Assert.False(table.TryFind(null, out _));
        }

        [Fact]
        public void TryFind_gives_each_key_its_own_book_when_several_are_held()
        {
            var table = new WorkbookKeyTable<Book>();
            var a = new Book();
            var b = new Book();
            var aRef = table.RefFor(a, "A.xlsx", out _);
            var bRef = table.RefFor(b, "B.xlsx", out _);

            Assert.True(table.TryFind(bRef.Key, out var foundB));
            Assert.Same(b, foundB);
            Assert.True(table.TryFind(aRef.Key, out var foundA));
            Assert.Same(a, foundA);
        }

        // Excel can signal another workbook, or a closing, while it is asked about one. Each book is given back once, by the one who took it out.
        [Fact]
        public void RemoveWhere_stands_a_change_of_the_table_while_it_asks()
        {
            var table = new WorkbookKeyTable<object>();
            object closed = new object(), late = new object();
            table.RefFor(closed, "A", out _);
            var inner = new List<object>();
            bool isIn = false;
            IReadOnlyList<object> outer = table.RemoveWhere(book =>
            {
                if (!isIn)
                {
                    isIn = true;
                    table.RefFor(late, "B", out _);
                    inner.AddRange(table.RemoveWhere(b => ReferenceEquals(b, closed)));
                }
                return ReferenceEquals(book, closed);
            });
            Assert.Equal(new[] { closed }, inner.Concat(outer));
            Assert.Equal(1, table.Count);
        }

        [Fact]
        public void RemoveWhere_drops_only_the_gone_books_and_gives_them_back()
        {
            var table = new WorkbookKeyTable<Book>();
            var open = new Book();
            var closed = new Book();
            var openRef = table.RefFor(open, "Open", out _);
            var closedRef = table.RefFor(closed, "Closed", out _);

            var removed = table.RemoveWhere(b => ReferenceEquals(b, closed));

            Assert.Equal(new[] { closed }, removed);
            Assert.Equal(1, table.Count);
            Assert.False(table.TryFind(closedRef.Key, out _));
            Assert.True(table.TryFind(openRef.Key, out var kept));
            Assert.Same(open, kept);
            Assert.Equal(openRef.Key, table.RefFor(open, "Open", out _).Key);
        }

        [Fact]
        public void A_book_held_again_after_removal_gets_a_new_key()
        {
            var table = new WorkbookKeyTable<Book>();
            var book = new Book();
            var before = table.RefFor(book, "Piles.xlsx", out _);
            table.RemoveWhere(_ => true);

            var after = table.RefFor(book, "Piles.xlsx", out bool added);

            Assert.True(added);
            Assert.NotEqual(before.Key, after.Key);
        }

        [Fact]
        public void Clear_gives_back_every_book_and_empties_the_table()
        {
            var table = new WorkbookKeyTable<Book>();
            var a = new Book();
            var b = new Book();
            table.RefFor(a, "A", out _);
            table.RefFor(b, "B", out _);

            var all = table.Clear();

            Assert.Equal(new[] { a, b }, all);
            Assert.Equal(0, table.Count);
        }

        [Fact]
        public void Null_arguments_are_refused()
        {
            var table = new WorkbookKeyTable<Book>();

            Assert.Throws<ArgumentNullException>(() => table.RefFor(null, "A", out _));
            Assert.Throws<ArgumentNullException>(() => table.RefFor(new Book(), null, out _));
            Assert.Throws<ArgumentNullException>(() => table.RemoveWhere(null));
            Assert.Equal(0, table.Count);
        }
    }
}

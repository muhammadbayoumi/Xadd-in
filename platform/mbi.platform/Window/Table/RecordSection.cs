using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// A titled group of a one-row table's columns, shown as rows of Column · Value · Unit · Source
    /// (<see cref="TableView.ShowAsRecord"/>; R4 step 1b, #1022). Supabase's settings page groups its fields by section,
    /// each with a title and a short description (apps/design-system/content/docs/fragments/page-section.mdx@86c813ec:16-31;
    /// ui-patterns/layout.mdx@86c813ec:58-60), and shows a fixed, read-only set of rows as a table
    /// (ui-patterns/tables.mdx@86c813ec:36-42).
    /// </summary>
    public sealed class RecordSection
    {
        /// <summary>Makes a section.</summary>
        /// <param name="title">The heading, never blank.</param>
        /// <param name="description">The short line under the heading, or null for none.</param>
        /// <param name="rows">The rows, in order: at least one, none null.</param>
        /// <exception cref="ArgumentException">The title is blank, or the rows are empty or hold a null.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="rows"/> is null.</exception>
        public RecordSection(string title, string description, IEnumerable<RecordRow> rows)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A section needs a title.", nameof(title));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            List<RecordRow> list = rows.ToList();
            if (list.Count == 0) throw new ArgumentException("A section needs at least one row.", nameof(rows));
            if (list.Any(r => r == null)) throw new ArgumentException("A section's rows hold a null.", nameof(rows));
            Title = title.Trim();
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            Rows = new ReadOnlyCollection<RecordRow>(list);
        }

        /// <summary>The heading.</summary>
        public string Title { get; }

        /// <summary>The line under the heading, or null.</summary>
        public string Description { get; }

        /// <summary>The rows, in order.</summary>
        public IReadOnlyList<RecordRow> Rows { get; }
    }

    /// <summary>
    /// One row of a <see cref="RecordSection"/>: a column of the table, whose value, unit and choices the table gives, or a
    /// fixed row the module gives whole (a rule's constant, such as a code's minimum, that no column holds).
    /// </summary>
    public sealed class RecordRow
    {
        private RecordRow(string header, string label, string value, string unit, string source,
                          Func<Func<string, CellValue>, string> sourceOf = null, string unitHeader = null)
        {
            SourceOf = sourceOf;
            Header = header;
            UnitHeader = unitHeader;
            Label = label;
            FixedValue = value;
            FixedUnit = unit;
            Source = string.IsNullOrWhiteSpace(source) ? null : source.Trim();
        }

        /// <summary>A row for one of the table's columns, by its header; its value is the table's one row's.</summary>
        /// <param name="header">The column's header, as the table's schema names it.</param>
        /// <param name="source">Where the value comes from, in words, or null for none.</param>
        /// <param name="sourceOf">
        /// The words where they follow the record's other values (RebarX's laps name the lap its two grades give): called with
        /// the values the record shows, by header, each time one is shown. Null for words that never change, and
        /// <paramref name="source"/> alone is shown while the table has no row.
        /// </param>
        /// <param name="unitHeader">Optional choice column edited in the same row's Unit cell. The first choice is the default.</param>
        /// <exception cref="ArgumentException">The header is blank.</exception>
        public static RecordRow Column(string header, string source, Func<Func<string, CellValue>, string> sourceOf = null, string unitHeader = null)
        {
            if (string.IsNullOrWhiteSpace(header)) throw new ArgumentException("A row needs its column's header.", nameof(header));
            return new RecordRow(header.Trim(), null, null, null, source, sourceOf, unitHeader);
        }

        /// <summary>A row the module gives whole, which no column holds and the user does not change.</summary>
        /// <param name="label">The words in the Column cell.</param>
        /// <param name="value">The value as shown.</param>
        /// <param name="unit">The unit, or null for none.</param>
        /// <param name="source">Where the value comes from, in words, or null for none.</param>
        /// <exception cref="ArgumentException">The label or the value is blank.</exception>
        public static RecordRow Fixed(string label, string value, string unit, string source)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A fixed row needs a label.", nameof(label));
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A fixed row needs a value.", nameof(value));
            return new RecordRow(null, label.Trim(), value.Trim(), string.IsNullOrWhiteSpace(unit) ? null : unit.Trim(), source);
        }

        /// <summary>The column's header, or null for a fixed row.</summary>
        public string Header { get; }

        /// <summary>The choice column behind the Unit cell, or null for a fixed unit.</summary>
        public string UnitHeader { get; }

        /// <summary>A fixed row's words in the Column cell, or null for a column's row.</summary>
        public string Label { get; }

        /// <summary>A fixed row's value, or null for a column's row.</summary>
        public string FixedValue { get; }

        /// <summary>A fixed row's unit, or null.</summary>
        public string FixedUnit { get; }

        /// <summary>Where the value comes from, or null.</summary>
        public string Source { get; }

        /// <summary>The Source worked out from the values the record shows, or null where it never changes.</summary>
        public Func<Func<string, CellValue>, string> SourceOf { get; }

        /// <summary>Whether the module gives the row whole.</summary>
        public bool IsFixed => Header == null;
    }
}

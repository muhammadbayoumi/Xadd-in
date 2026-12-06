using System;
using System.Collections.Generic;

namespace mbi.stationx.ui
{
    /// <summary>
    /// The settings and elements tables held in memory: what the Alignment page reads and writes until the Alignment
    /// project model replaces them with the workbook's tables. Every read is a copy, every accepted write changes one
    /// table and raises <see cref="Changed"/> once, and a column the layout does not know is kept as it is. The
    /// window's thread owns it, as it will own the workbook's tables.
    /// </summary>
    public sealed class InMemoryAlignmentTables : IAlignmentTables
    {
        /// <summary>Two empty tables with the layout's headers.</summary>
        public InMemoryAlignmentTables()
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// The tables a scenario starts from. The settings grid needs the Setting, Value and Unit columns, and the
        /// elements grid every column of the layout; either may hold more.
        /// </summary>
        public InMemoryAlignmentTables(TableGrid settings, TableGrid elements)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public event EventHandler Changed;

        /// <inheritdoc />
        public TableGrid ReadSettings()
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public TableGrid ReadElements()
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public TableWriteResult WriteSetting(string setting, object value)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public TableWriteResult WriteElement(ElementRow row, string header, object value)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public ElementRow AddElement()
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public TableWriteResult DeleteElements(IReadOnlyList<ElementRow> rows)
        {
            throw new NotImplementedException();
        }

        private void OnChanged()
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

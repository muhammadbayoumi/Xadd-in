using System;
using System.Collections.Generic;
using System.Linq;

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
        private readonly string[] _settingsHeaders;
        private readonly List<object[]> _settings;
        private readonly string[] _elementHeaders;
        private readonly List<object[]> _elements;
        private readonly int _setting;
        private readonly int _value;
        private readonly int _unit;
        private readonly int _no;

        /// <summary>Two empty tables with the layout's headers.</summary>
        public InMemoryAlignmentTables()
            : this(new TableGrid(AlignmentLayout.SettingsHeaders, new object[0][]),
                   new TableGrid(AlignmentLayout.ElementHeaders, new object[0][]))
        {
        }

        /// <summary>
        /// The tables a scenario starts from. The settings grid needs the Setting, Value and Unit columns, and the
        /// elements grid every column of the layout; either may hold more.
        /// </summary>
        public InMemoryAlignmentTables(TableGrid settings, TableGrid elements)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (elements == null) throw new ArgumentNullException(nameof(elements));
            foreach (string header in AlignmentLayout.SettingsHeaders)
                Require(settings, header, nameof(settings));
            foreach (string header in AlignmentLayout.ElementHeaders)
                Require(elements, header, nameof(elements));

            _settingsHeaders = settings.Headers.ToArray();
            _settings = settings.Rows.Select(row => row.ToArray()).ToList();
            _elementHeaders = elements.Headers.ToArray();
            _elements = elements.Rows.Select(row => row.ToArray()).ToList();
            _setting = settings.ColumnOf(AlignmentLayout.Setting);
            _value = settings.ColumnOf(AlignmentLayout.Value);
            _unit = settings.ColumnOf(AlignmentLayout.Unit);
            _no = elements.ColumnOf(AlignmentLayout.No);
        }

        /// <inheritdoc />
        public event EventHandler Changed;

        /// <inheritdoc />
        public TableGrid ReadSettings()
        {
            return new TableGrid(_settingsHeaders, _settings);
        }

        /// <inheritdoc />
        public TableGrid ReadElements()
        {
            return new TableGrid(_elementHeaders, _elements);
        }

        /// <inheritdoc />
        public TableWriteResult WriteSetting(string setting, object value)
        {
            if (string.IsNullOrWhiteSpace(setting)) throw new ArgumentException("A setting has a name.", nameof(setting));
            TableGrid.CheckCell(value, nameof(value));

            var rows = _settings.Where(row => Names.Same(row[_setting] as string, setting)).ToList();
            if (rows.Count > 1) return TableWriteResult.SettingRepeated;
            if (rows.Count == 1)
            {
                rows[0][_value] = value;
            }
            else
            {
                var row = new object[_settingsHeaders.Length];
                row[_setting] = setting.Trim();
                row[_value] = value;
                row[_unit] = AlignmentLayout.Field(setting)?.Unit;
                _settings.Add(row);
            }
            OnChanged();
            return TableWriteResult.Written;
        }

        /// <inheritdoc />
        public TableWriteResult WriteElement(ElementRow row, string header, object value)
        {
            int column = TableGrid.ColumnOf(_elementHeaders, header);
            if (column < 0) throw new ArgumentException("The elements table has no " + header + " column.", nameof(header));
            TableGrid.CheckCell(value, nameof(value));
            if (!Holds(row)) return TableWriteResult.RowChanged;

            _elements[row.Index][column] = value;
            OnChanged();
            return TableWriteResult.Written;
        }

        /// <inheritdoc />
        public ElementRow AddElement()
        {
            double[] numbers = _elements.Select(row => row[_no]).OfType<double>().ToArray();
            double next = numbers.Length == 0 ? 1.0 : Math.Floor(numbers.Max()) + 1.0;

            var added = new object[_elementHeaders.Length];
            added[_no] = next;
            _elements.Add(added);
            OnChanged();
            return new ElementRow(_elements.Count - 1, next);
        }

        /// <inheritdoc />
        public TableWriteResult DeleteElements(IReadOnlyList<ElementRow> rows)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (!rows.All(Holds)) return TableWriteResult.RowChanged;
            if (rows.Count == 0) return TableWriteResult.Written;

            foreach (int index in rows.Select(row => row.Index).Distinct().OrderByDescending(index => index))
                _elements.RemoveAt(index);
            OnChanged();
            return TableWriteResult.Written;
        }

        /// <summary>The proof of a write: the row is still at the place the page read it, with the same No. cell.</summary>
        private bool Holds(ElementRow row)
        {
            if (row.Index < 0 || row.Index >= _elements.Count) return false;
            object no = _elements[row.Index][_no];
            return no == null ? row.No == null : no.Equals(row.No);
        }

        private static void Require(TableGrid grid, string header, string paramName)
        {
            if (grid.ColumnOf(header) < 0) throw new ArgumentException("The table has no " + header + " column.", paramName);
        }

        private void OnChanged()
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

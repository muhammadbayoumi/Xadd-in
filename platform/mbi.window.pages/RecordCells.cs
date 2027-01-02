using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>How a window presents a setting.</summary>
    public enum RecordControl
    {
        /// <summary>Read-only words.</summary>
        Words,
        /// <summary>A TRUE or FALSE box.</summary>
        Box,
        /// <summary>A list of items.</summary>
        List,
        /// <summary>Several lines of text.</summary>
        Lines,
        /// <summary>A single line of input.</summary>
        Text,
    }

    /// <summary>What one settings row shows for the current record.</summary>
    public sealed class RecordLine
    {
        internal RecordLine(RecordSetting setting, string unit, string value, string blank, RecordControl control, bool own)
        {
            Id = setting.Id;
            Name = setting.Name;
            Header = setting.Row.Header;
            UnitHeader = setting.Row.UnitHeader;
            Unit = unit;
            Value = value;
            Blank = blank;
            Control = control;
            IsOwn = own;
        }

        /// <summary>The column header or fixed label.</summary>
        public string Id { get; }
        /// <summary>The name shown beside the value.</summary>
        public string Name { get; }
        /// <summary>The value column, or null for a fixed row.</summary>
        public string Header { get; }
        /// <summary>The unit column when the user chooses the unit.</summary>
        public string UnitHeader { get; }
        /// <summary>The current unit, or null for none.</summary>
        public string Unit { get; }
        /// <summary>The read-only value, or null for an editable row.</summary>
        public string Value { get; }
        /// <summary>The words under If blank.</summary>
        public string Blank { get; }
        /// <summary>How the value is presented.</summary>
        public RecordControl Control { get; }
        /// <summary>Whether the value is read-only.</summary>
        public bool IsPlain => Control == RecordControl.Words;
        /// <summary>Whether the project overrides the default value or unit.</summary>
        public bool IsOwn { get; }
    }

    /// <summary>One choice and its current selection.</summary>
    public sealed class RecordChoiceLine
    {
        internal RecordChoiceLine(RecordChoice choice, int chosen)
        {
            Choice = choice;
            Chosen = chosen;
        }

        /// <summary>The item's definition.</summary>
        public RecordChoice Choice { get; }
        /// <summary>The selected index, or -1 for a fixed item.</summary>
        public int Chosen { get; }
        /// <summary>Whether the project overrides the usual selection.</summary>
        public bool IsOwn => !Choice.IsFixed && Chosen != Choice.Usual;
    }

    /// <summary>Works out a settings topic from the record's current cells.</summary>
    public sealed class RecordCells
    {
        private readonly TableSchema _schema;
        private readonly TableCells _cells;

        /// <summary>Uses the table's columns and lists and the user's number separators.</summary>
        public RecordCells(TablePart part, NumberFormatInfo separators)
        {
            _cells = new TableCells(part, separators);
            _schema = part.Schema;
        }

        /// <summary>The settings in order, empty for a topic of choices.</summary>
        public IReadOnlyList<RecordLine> Lines(RecordTopic topic, Func<string, CellValue> values) =>
            topic.Settings.Select(setting => Line(setting, values)).ToArray();

        private RecordLine Line(RecordSetting setting, Func<string, CellValue> values)
        {
            RecordRow row = setting.Row;
            if (row.IsFixed)
                return new RecordLine(setting, row.FixedUnit, row.FixedValue, "—", RecordControl.Words, false);

            ColumnSpec column = _schema.FindColumn(row.Header);
            string unit = column.Unit;
            bool ownUnit = false;
            if (row.UnitHeader != null)
            {
                string first = _schema.FindColumn(row.UnitHeader).Choices[0];
                CellValue selected = values(row.UnitHeader);
                unit = selected.IsBlank ? first : _cells.Shown(row.UnitHeader, selected);
                ownUnit = !selected.IsBlank && !Same(selected, CellValue.FromText(first));
            }

            RecordBlank blank = setting.BlankOf(values);
            RecordControl control = ControlOf(column);
            bool plain = control == RecordControl.Words;
            CellValue typed = plain ? CellValue.Empty : values(row.Header);
            bool own = !plain && (ownUnit || (!typed.IsBlank && !Same(typed, blank.Value)));
            return new RecordLine(setting, unit, plain ? column.Choices[0] : null,
                BlankText(row.Header, blank, unit), control, own);
        }

        private RecordControl ControlOf(ColumnSpec column)
        {
            if (column.Choices.Count == 1) return RecordControl.Words;
            if (column.Type == ColumnType.Boolean) return RecordControl.Box;
            if (_cells.ItemsOf(column.Header).Count > 0) return RecordControl.List;
            return column.Lines ? RecordControl.Lines : RecordControl.Text;
        }

        private string BlankText(string header, RecordBlank blank, string unit)
        {
            if (blank.Words != null) return blank.Words;
            if (blank.Value.IsBlank) return "Blank";
            if (blank.Value.Kind == CellKind.Boolean) return blank.Value.Boolean ? "On" : "Off";
            string text = _cells.Shown(header, blank.Value);
            return string.IsNullOrWhiteSpace(unit) ? text : text + " " + unit;
        }

        private static bool Same(CellValue left, CellValue right) =>
            left.Kind == CellKind.Text && right.Kind == CellKind.Text
                ? string.Equals(left.Text.Trim(), right.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                : left == right;

        /// <summary>The selections in order, empty for a topic of rows.</summary>
        public IReadOnlyList<RecordChoiceLine> Choices(RecordTopic topic, Func<string, CellValue> values)
        {
            RecordChoices choices = topic.Choices;
            if (choices == null) return Array.Empty<RecordChoiceLine>();
            CellValue cell = values(choices.Header);
            return choices.Items.Select(item => new RecordChoiceLine(item, choices.Chosen(cell, item.Id))).ToArray();
        }

        /// <summary>Counts the topic's settings or choices that the project overrides.</summary>
        public int Own(RecordTopic topic, Func<string, CellValue> values) =>
            topic.Choices == null ? Lines(topic, values).Count(line => line.IsOwn)
                                  : Choices(topic, values).Count(line => line.IsOwn);
    }
}

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The kind of value a column holds (design 4.2.3). Which cells the reader accepts for each kind is the reader's
    /// rule, which comes with the table reader.
    /// </summary>
    public enum LayoutColumnType
    {
        /// <summary>Text, such as T1's Project name.</summary>
        Text = 0,

        /// <summary>A number, read as <c>double</c> and kept at full precision; text typed into its cell is never parsed.</summary>
        Number = 1,

        /// <summary>A whole number, such as T1's Table layout version.</summary>
        Integer = 2,

        /// <summary>One of the column's choices (<see cref="LayoutColumn.Choices"/>), such as T2's Type.</summary>
        Choice = 3,

        /// <summary>T1's Value column, whose type each setting gives (<see cref="LayoutSetting.Type"/>).</summary>
        BySetting = 4,
    }

    /// <summary>
    /// One column of a table's layout. The header is the contract (design 4.2.6): a column is found by its header, so
    /// the user may reorder the columns and add their own.
    /// </summary>
    public sealed class LayoutColumn
    {
        /// <summary>
        /// Creates a column. Throws <see cref="ArgumentException"/> when <paramref name="header"/> is null or empty,
        /// and when <paramref name="choices"/> is not empty exactly for a <see cref="LayoutColumnType.Choice"/> column.
        /// A <paramref name="type"/> that is no <see cref="LayoutColumnType"/> throws
        /// <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        /// <param name="header">The header, as the table's header row writes it.</param>
        /// <param name="type">The kind of value the column holds.</param>
        /// <param name="unit">The unit of the column's values, such as "m"; null when it has none.</param>
        /// <param name="required">Whether every row must hold a value.</param>
        /// <param name="choices">The allowed values of a choice column; null when it has none.</param>
        /// <param name="format">
        /// The number format given to the column when its table is created, such as "0.000"; null when it has none.
        /// </param>
        /// <param name="readByStationX">Whether StationX reads the column's values.</param>
        public LayoutColumn(string header, LayoutColumnType type, string unit, bool required, IReadOnlyList<string> choices,
                            string format, bool readByStationX)
        {
            if (string.IsNullOrEmpty(header)) throw new ArgumentException("A header is required.", nameof(header));
            if (!Enum.IsDefined(typeof(LayoutColumnType), type))
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown column type.");
            bool isChoice = type == LayoutColumnType.Choice;
            bool hasChoices = choices != null && choices.Count > 0;
            if (isChoice && !hasChoices) throw new ArgumentException("A choice column needs its choices.", nameof(choices));
            if (!isChoice && hasChoices) throw new ArgumentException("Only a choice column has choices.", nameof(choices));

            Header = header;
            Type = type;
            Unit = unit;
            Required = required;
            Choices = new ReadOnlyCollection<string>((choices ?? Array.Empty<string>()).ToList());
            Format = format;
            ReadByStationX = readByStationX;
        }

        /// <summary>The header, as the table's header row writes it; the column is found by it.</summary>
        public string Header { get; }

        /// <summary>The kind of value the column holds.</summary>
        public LayoutColumnType Type { get; }

        /// <summary>The unit of the column's values, such as "m"; null when it has none.</summary>
        public string Unit { get; }

        /// <summary>Whether every row must hold a value.</summary>
        public bool Required { get; }

        /// <summary>The allowed values of a choice column; empty for a column of every other kind.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>The number format given to the column when its table is created; null when it has none.</summary>
        public string Format { get; }

        /// <summary>
        /// Whether StationX reads the column's values. One it does not read, such as T1's Unit, is there for whoever
        /// reads the sheet, and the reader ignores its cells.
        /// </summary>
        public bool ReadByStationX { get; }
    }

    /// <summary>
    /// One row of T1: a setting and what its Value cell holds. T1's Value column is
    /// <see cref="LayoutColumnType.BySetting"/>, so each setting gives the type of its own value.
    /// </summary>
    public sealed class LayoutSetting
    {
        /// <summary>
        /// Creates a setting. Throws <see cref="ArgumentException"/> when <paramref name="name"/> is null or empty,
        /// and when <paramref name="type"/> is not <see cref="LayoutColumnType.Text"/>,
        /// <see cref="LayoutColumnType.Number"/> or <see cref="LayoutColumnType.Integer"/>.
        /// </summary>
        /// <param name="name">The setting's name, as T1's Setting column writes it; the key of its row.</param>
        /// <param name="type">The kind of value the setting takes: text, a number or an integer.</param>
        /// <param name="unit">The unit of the setting's value, such as "m"; null when it has none.</param>
        /// <param name="required">Whether the setting must have a value.</param>
        /// <param name="defaultValue">The value written when the project is created; null leaves the cell empty.</param>
        /// <param name="format">The number format of the setting's Value cell, such as "0.000"; null when it has none.</param>
        /// <param name="writtenByStationX">
        /// Whether StationX writes the value itself, as it does the table layout version.
        /// </param>
        public LayoutSetting(string name, LayoutColumnType type, string unit, bool required, double? defaultValue,
                             string format, bool writtenByStationX)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A setting's name is required.", nameof(name));
            if (type != LayoutColumnType.Text && type != LayoutColumnType.Number && type != LayoutColumnType.Integer)
                throw new ArgumentException("A setting is text, a number or an integer.", nameof(type));

            Name = name;
            Type = type;
            Unit = unit;
            Required = required;
            DefaultValue = defaultValue;
            Format = format;
            WrittenByStationX = writtenByStationX;
        }

        /// <summary>The setting's name, as T1's Setting column writes it; the key of its row.</summary>
        public string Name { get; }

        /// <summary>The kind of value the setting takes: text, a number or an integer.</summary>
        public LayoutColumnType Type { get; }

        /// <summary>The unit of the setting's value, such as "m"; null when it has none.</summary>
        public string Unit { get; }

        /// <summary>Whether the setting must have a value.</summary>
        public bool Required { get; }

        /// <summary>The value written when the project is created; null leaves the cell empty.</summary>
        public double? DefaultValue { get; }

        /// <summary>The number format of the setting's Value cell, such as "0.000"; null when it has none.</summary>
        public string Format { get; }

        /// <summary>Whether StationX writes the value itself, as it does the table layout version.</summary>
        public bool WrittenByStationX { get; }
    }

    /// <summary>
    /// One table of a layout version: its name, its title and the line under it, the headers that identify a row, its
    /// columns and, for T1, its settings.
    /// </summary>
    public sealed class LayoutTable
    {
        /// <summary>
        /// Creates a table's layout. Throws <see cref="ArgumentException"/> when <paramref name="name"/> is null or
        /// empty, when a header of <paramref name="key"/> is not one of the columns' headers, when two columns share a
        /// header, when a setting of <paramref name="settings"/> is null or two share a name, or when the settings are
        /// not empty and no column has the type <see cref="LayoutColumnType.BySetting"/>.
        /// </summary>
        /// <param name="name">The Excel table's name, such as <see cref="StationXLayout.ProjectTable"/>.</param>
        /// <param name="title">The table's title, the first line of its sheet.</param>
        /// <param name="description">One line saying what the table holds and in which units.</param>
        /// <param name="key">The headers whose values identify a row, in order.</param>
        /// <param name="columns">The columns, in the layout's order.</param>
        /// <param name="settings">
        /// The table's settings, in order; null when it has none. Only a table with a
        /// <see cref="LayoutColumnType.BySetting"/> column has any, and T1 is that table.
        /// </param>
        public LayoutTable(string name, string title, string description, IReadOnlyList<string> key,
                           IReadOnlyList<LayoutColumn> columns, IReadOnlyList<LayoutSetting> settings)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A table name is required.", nameof(name));
            Check.NotNull(key, nameof(key));
            Check.NotNull(columns, nameof(columns));

            var headers = new HashSet<string>(StringComparer.Ordinal);
            foreach (LayoutColumn column in columns)
            {
                if (column == null) throw new ArgumentException("A column is missing.", nameof(columns));
                if (!headers.Add(column.Header))
                    throw new ArgumentException("Two columns share the header '" + column.Header + "'.", nameof(columns));
            }
            foreach (string header in key)
            {
                if (!headers.Contains(header))
                    throw new ArgumentException("The key header '" + header + "' is not one of the columns.", nameof(key));
            }

            var settingsCopy = (settings ?? Enumerable.Empty<LayoutSetting>()).ToList();
            var settingNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (LayoutSetting setting in settingsCopy)
            {
                if (setting == null) throw new ArgumentException("A setting is missing.", nameof(settings));
                if (!settingNames.Add(setting.Name))
                    throw new ArgumentException("Two settings share the name '" + setting.Name + "'.", nameof(settings));
            }
            if (settingsCopy.Count > 0 && !columns.Any(c => c.Type == LayoutColumnType.BySetting))
                throw new ArgumentException("Only a table with a BySetting column has settings.", nameof(settings));

            Name = name;
            Title = title;
            Description = description;
            Key = new ReadOnlyCollection<string>(key.ToList());
            Columns = new ReadOnlyCollection<LayoutColumn>(columns.ToList());
            Settings = new ReadOnlyCollection<LayoutSetting>(settingsCopy);
        }

        /// <summary>The Excel table's name, such as <see cref="StationXLayout.ProjectTable"/>.</summary>
        public string Name { get; }

        /// <summary>The table's title, the first line of its sheet.</summary>
        public string Title { get; }

        /// <summary>One line saying what the table holds and in which units.</summary>
        public string Description { get; }

        /// <summary>
        /// The headers whose values identify a row, in order. Rows are ordered by them, never by their place in the
        /// sheet (design 4.2.1, rule 4).
        /// </summary>
        public IReadOnlyList<string> Key { get; }

        /// <summary>The columns, in the layout's order.</summary>
        public IReadOnlyList<LayoutColumn> Columns { get; }

        /// <summary>
        /// The table's settings, in order; empty for a table with no <see cref="LayoutColumnType.BySetting"/> column.
        /// </summary>
        public IReadOnlyList<LayoutSetting> Settings { get; }

        /// <summary>The column with this header, compared ordinally; null when the table has none.</summary>
        public LayoutColumn Column(string header)
        {
            return Columns.FirstOrDefault(c => string.Equals(c.Header, header, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// The table layout in code (design 4.2.6; 4.2.1, rule 6): the one place that says every table of a version, with
    /// its headers, types, units, defaults and formats, so that creating, reading, checking and documenting the tables
    /// all come from it. A workbook keeps its version in T1's Table layout version setting. Version 1 holds T1, the
    /// project's settings and the alignment's start, and T2, the alignment's horizontal elements; T3 to T8 come with
    /// the later parts of SX-3.
    /// </summary>
    public static class StationXLayout
    {
        /// <summary>The layout version this build reads and writes; the newest that <see cref="Tables"/> knows.</summary>
        public const int CurrentVersion = 1;

        /// <summary>T1's name: the table of the project's settings and the alignment's start.</summary>
        public const string ProjectTable = "StationX_Project";

        /// <summary>T2's name: the table of the alignment's horizontal elements.</summary>
        public const string AlignmentTable = "StationX_Alignment";

        private static readonly IReadOnlyList<LayoutTable> _version1 = Array.AsReadOnly(new[] { Project(), Alignment() });

        /// <summary>
        /// The tables of a layout version, in the layout's order, T1 first. Every call gives the same tables, and no
        /// list in them can be changed. A version this build does not know throws
        /// <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        public static IReadOnlyList<LayoutTable> Tables(int version)
        {
            if (version != CurrentVersion)
                throw new ArgumentOutOfRangeException(nameof(version), version,
                                                      "Only layout version " + CurrentVersion + " is defined.");
            return _version1;
        }

        /// <summary>T1: a row per setting, and each row gives the type of its own value.</summary>
        private static LayoutTable Project()
        {
            return new LayoutTable(
                ProjectTable, "StationX Project",
                "The project's settings and the alignment's start. Lengths in metres; the azimuth in decimal degrees, clockwise from north.",
                new[] { "Setting" },
                new[]
                {
                    new LayoutColumn("Setting", LayoutColumnType.Text, null, true, null, null, true),
                    new LayoutColumn("Value", LayoutColumnType.BySetting, null, false, null, null, true),
                    new LayoutColumn("Unit", LayoutColumnType.Text, null, false, null, null, false),
                },
                new[]
                {
                    new LayoutSetting("Project name", LayoutColumnType.Text, null, false, null, null, false),
                    new LayoutSetting("Coordinate system", LayoutColumnType.Text, null, false, null, null, false),
                    new LayoutSetting("Matching tolerance", LayoutColumnType.Number, "m", false, 0.030, "0.000", false),
                    new LayoutSetting("Alignment name", LayoutColumnType.Text, null, false, null, null, false),
                    new LayoutSetting("Alignment start station", LayoutColumnType.Number, "m", true, null, "0.000", false),
                    new LayoutSetting("Alignment start E", LayoutColumnType.Number, "m", true, null, "0.000", false),
                    new LayoutSetting("Alignment start N", LayoutColumnType.Number, "m", true, null, "0.000", false),
                    new LayoutSetting("Alignment start azimuth", LayoutColumnType.Number, "°", true, null, "0.000000", false),
                    new LayoutSetting("Table layout version", LayoutColumnType.Integer, null, true, null, "0", true),
                });
        }

        /// <summary>T2: one row per horizontal element, in order of No.; the elements chain, so no station is stored.</summary>
        private static LayoutTable Alignment()
        {
            return new LayoutTable(
                AlignmentTable, "StationX Alignment",
                "The alignment's horizontal elements, in order of No. Lengths and radii in metres; a blank radius is infinite.",
                new[] { "No." },
                new[]
                {
                    new LayoutColumn("No.", LayoutColumnType.Number, null, true, null, "0.###", true),
                    new LayoutColumn("Type", LayoutColumnType.Choice, null, true, new[] { "Straight", "Arc", "Clothoid" }, null, true),
                    new LayoutColumn("Length", LayoutColumnType.Number, "m", true, null, "0.000", true),
                    new LayoutColumn("Start radius", LayoutColumnType.Number, "m", false, null, "0.000", true),
                    new LayoutColumn("End radius", LayoutColumnType.Number, "m", false, null, "0.000", true),
                    new LayoutColumn("Turn", LayoutColumnType.Choice, null, false, new[] { "Left", "Right" }, null, true),
                },
                null);
        }
    }
}

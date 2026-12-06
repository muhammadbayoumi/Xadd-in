using System;
using System.Collections.Generic;

namespace mbi.stationx.ui
{
    /// <summary>
    /// One value the Alignment page shows and edits: a column of the elements table, or a setting of the settings
    /// table. Its name is the header or setting the table holds; its label is the word the window shows.
    /// </summary>
    public sealed class AlignmentField
    {
        internal AlignmentField(string name, string label, string unit, string format, bool required,
                                IReadOnlyList<string> choices)
        {
            Name = name;
            Label = label;
            Unit = unit;
            Format = format;
            Required = required;
            Choices = choices;
        }

        /// <summary>The header, or the setting's name, exactly as the table holds it.</summary>
        public string Name { get; }

        /// <summary>The word the window shows for it.</summary>
        public string Label { get; }

        /// <summary>The unit the window shows beside it, and the settings table's Unit; null when it has none.</summary>
        public string Unit { get; }

        /// <summary>The number format it is shown with, in the invariant culture; null for a choice.</summary>
        public string Format { get; }

        /// <summary>True when a blank is refused at the field (C-02).</summary>
        public bool Required { get; }

        /// <summary>The choices, in their canonical spelling; null for a number.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>True for a number, false for a choice.</summary>
        public bool IsNumber
        {
            get { return Choices == null; }
        }
    }

    /// <summary>
    /// The two tables the Alignment page reads and writes, in one place: their names, headers, settings, labels,
    /// units, formats and choices (STATIONX-DESIGN.md 4.2.2 and 4.2.3; design-stationx.md 2.3, its draft words with
    /// "Alignment" in every word a user reads). A stand-in, like the tables held in memory: the Alignment project
    /// model (piece SX-3) brings StationX's layout to the core, and the page takes it from there when it merges.
    /// </summary>
    public static class AlignmentLayout
    {
        /// <summary>T1, the project's settings: one row per setting, found by its name.</summary>
        public const string SettingsTable = "StationX_Project";

        /// <summary>T2, the alignment's elements: one row per element, found by its No.</summary>
        public const string ElementsTable = "StationX_AlignmentElements";

        /// <summary>T1's key column: the setting's name, matched trimmed and ignoring case.</summary>
        public const string Setting = "Setting";

        /// <summary>T1's value column.</summary>
        public const string Value = "Value";

        /// <summary>T1's unit column: written with each setting, never read.</summary>
        public const string Unit = "Unit";

        /// <summary>The station the alignment starts at, metres.</summary>
        public const string StartStation = "Alignment start station";

        /// <summary>The start point's easting, metres.</summary>
        public const string StartE = "Alignment start E";

        /// <summary>The start point's northing, metres.</summary>
        public const string StartN = "Alignment start N";

        /// <summary>The direction the alignment starts in, degrees clockwise from north.</summary>
        public const string StartAzimuth = "Alignment start azimuth";

        /// <summary>T2's key column: elements are taken in ascending No.</summary>
        public const string No = "No.";

        /// <summary>Straight, Arc or Clothoid.</summary>
        public const string Type = "Type";

        /// <summary>Length along the alignment, metres.</summary>
        public const string Length = "Length";

        /// <summary>The radius at the element's start, metres; blank is infinite.</summary>
        public const string StartRadius = "Start radius";

        /// <summary>The radius at the element's end, metres.</summary>
        public const string EndRadius = "End radius";

        /// <summary>Left or Right, looking toward increasing stations.</summary>
        public const string Turn = "Turn";

        /// <summary>T1's headers, in order.</summary>
        public static IReadOnlyList<string> SettingsHeaders => throw new NotImplementedException();

        /// <summary>T2's headers, in order.</summary>
        public static IReadOnlyList<string> ElementHeaders => throw new NotImplementedException();

        /// <summary>The four settings of the alignment's start, in the order the window shows them.</summary>
        public static IReadOnlyList<AlignmentField> StartFields => throw new NotImplementedException();

        /// <summary>T2's six columns, in order.</summary>
        public static IReadOnlyList<AlignmentField> ElementFields => throw new NotImplementedException();

        /// <summary>
        /// The field a header or setting names, matched trimmed and ignoring case; null when the layout has none.
        /// </summary>
        public static AlignmentField Field(string name)
        {
            throw new NotImplementedException();
        }
    }
}

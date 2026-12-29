using System;
using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;
using static mbi.rebarx.ui.drawing.SketchPen;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>A Settings illustration at the study's proportions, independent of any pile schedule (#2762).</summary>
    public sealed class SettingSketch
    {
        private SettingSketch(SketchPen pen, string caption, string version)
        {
            Scene = pen.Scene(version);
            Width = pen.Width;
            Height = pen.Height;
            Caption = caption;
        }

        /// <summary>The drawing, with the chosen setting's shapes marked.</summary>
        public Scene Scene { get; }
        /// <summary>The width of the whole drawing room, including margins.</summary>
        public double Width { get; }
        /// <summary>The height of the whole drawing room, including margins.</summary>
        public double Height { get; }
        /// <summary>The setting and its full value, including the unit where it has one.</summary>
        public string Caption { get; }

        private static string Header(string column) => RebarXTables.HeaderOf(PileTables.Settings, column);

        private const string On = "On", Off = "Off";

        // RecordCells displays On/Off for the same flags that ChoiceText supplies as TRUE/FALSE.
        private static string Flag(string column, string value)
        {
            if (value == RebarXTables.ChoiceText(PileTables.Settings, column, 1)) return On;
            if (value == RebarXTables.ChoiceText(PileTables.Settings, column, 0)) return Off;
            return value;
        }

        /// <summary>Draws the topic from values read by setting header, or returns null for a topic with no sketch.</summary>
        public static SettingSketch Of(string topic, string setting, Func<string, string> read)
        {
            if (topic != "cover" && topic != "head") return null;
            var pen = new SketchPen(setting);
            var version = new List<string> { topic, setting };
            string Read(string header)
            {
                string value = read(header);
                version.Add(value);
                if (header == Header(PileTables.SpiralIntoCap)) return Flag(PileTables.SpiralIntoCap, value);
                if (header == Header(PileTables.TransverseBelowHead)) return Flag(PileTables.TransverseBelowHead, value);
                return value;
            }

            string chosen = Read(setting);
            string caption = string.IsNullOrWhiteSpace(chosen) ? setting : setting + " · " + chosen;
            string Value(string column)
            {
                string header = Header(column);
                return header == setting ? chosen : Read(header);
            }

            if (topic == "head")
                Head(pen, setting, Value, caption);
            else if (setting == Header(PileTables.Cover) || setting == Header(PileTables.BottomCover))
                Cover(pen, setting == Header(PileTables.Cover), Value(PileTables.Cover), Value(PileTables.BottomCover));
            else
                Spacing(pen, setting == Header(PileTables.LapClearSpacing), Value(PileTables.MinClearSpacing), Value(PileTables.LapClearSpacing));

            return new SettingSketch(pen, caption, string.Join("\u001f", version));
        }

        private static void Cover(SketchPen p, bool side, string cover, string bottom)
        {
            p.Ring(145, 72, 57);
            p.Line(Fine, side, (187, 72), (187, 31));
            p.Line(Fine, side, (202, 72), (202, 31));
            p.Line(Fine, side, (176, 38), (266, 38));
            p.Line(Fine, side, (187, 72), (202, 72));
            p.HDim(187, 38, 15, side);
            p.Text(239, 29, cover, side, 13);

            p.Box(390, 24, 110, 103, openTop: true);
            p.Bars(408, 21, 85);
            p.Wind(402, 30, 6, 0, !side);
            p.Line(Axis, false, (445, 13), (445, 136));
            p.Line(Fine, false, (382, 25), (430, 25), (436, 20), (445, 30), (452, 25), (508, 25));
            p.Line(Fine, !side, (482, 106), (524, 106));
            p.Line(Fine, !side, (500, 127), (524, 127));
            p.VDim(518, 106, 21, !side);
            p.Text(559, 121, bottom, !side, 10);
            p.Text(150, 157, "Pile section");
            p.Text(445, 157, "Pile toe");
        }

        private static void Spacing(SketchPen p, bool lapChosen, string spacing, string lap)
        {
            bool pair = lap == RebarXTables.ChoiceText(PileTables.Settings, PileTables.LapClearSpacing, (int)LapClearSpacing.PairAsOneBar);
            p.Box(62, 67, 476, 56);
            p.Line(Axis, false, (42, 95), (558, 95));
            foreach (int centre in new[] { 144, 456 })
            {
                p.Disc(centre, 95, 16, Bar.Role);
                p.Circle(centre, 95, 10, Fine);
            }
            if (pair)
            {
                p.Disc(176, 95, 16, Bar.Role);
                p.Disc(424, 95, 16, Bar.Role);
            }
            int x = pair ? 192 : 160;
            p.Line(Fine, false, (x, 95), (x, 42));
            p.Line(Fine, false, (600 - x, 95), (600 - x, 42));
            p.HDim(x, 48, 600 - 2 * x, true);
            p.Text(300, 35, spacing, true);
            p.Text(300, 152, lap, lapChosen);
        }

        private static void Head(SketchPen p, string setting, Func<string, string> value, string caption)
        {
            bool embedded = setting == Header(PileTables.Embedment), projected = setting == Header(PileTables.Projection);
            bool spiral = !embedded && !projected;
            p.Box(142, 29, 260, 52);
            foreach (int x in new[] { 203, 341 }) p.Line(Axis, false, (x, 65), (x, 135));
            p.Line(Axis, false, (198, 65), (346, 65));
            p.Line(Axis, false, (271, 10), (271, 143));
            foreach (int x in new[] { 203, 341 }) p.Line(Bar, false, (x, 65), (x, 135));
            foreach (int x in new[] { 214, 222, 322, 330 }) p.Line(Bar, false, (x, 134), (x, 13));
            p.Wind(209, 91, 4, -6, spiral, 126, 12);
            if (value(PileTables.SpiralIntoCap) == On) p.Wind(209, 44, 4, -6, spiral, 126, 12);
            if (value(PileTables.TransverseBelowHead) == Off) p.Line(Spiral, spiral, (209, 68), (335, 62));

            p.Line(Fine, false, (142, 81), (118, 81));
            p.Line(Fine, false, (204, 65), (119, 65));
            p.Line(Fine, false, (329, 13), (414, 13));
            p.Line(Fine, false, (342, 65), (414, 65));
            p.VDim(129, 65, 16, embedded);
            p.Text(79, 77, value(PileTables.Embedment), embedded);
            p.VDim(409, 13, 52, projected);
            p.Text(476, 48, value(PileTables.Projection), projected, 17);
            p.Text(300, 157, caption, true, 55);
        }
    }
}

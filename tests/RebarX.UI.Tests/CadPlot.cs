using System;
using System.Collections.Generic;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using CSMath;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// What a CAD file prints on a sheet, in millimetres of paper, read back from the file: the sheet's own items, the frame it
    /// reads, and the model's items through each of its viewports. It needs no CAD program.
    /// </summary>
    internal sealed class CadPlot
    {
        internal sealed class Mark
        {
            internal Entity Of;
            internal string Words;
            internal double Height, Turn;
            internal double Scale;
            internal XY[] Points;
            internal string Kind => Of.GetType().Name + "|" + Of.Layer.Name + "|" + Words + "|" + Points.Length;
            internal double From(Mark other) => Math.Max(Math.Abs(Height - other.Height),
                Points.Zip(other.Points, (a, b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y))).DefaultIfEmpty(0).Max());
        }

        internal readonly List<Mark> Marks = new List<Mark>();

        /// <summary>A drawing that holds one sheet at the size of its paper, as each sheet's DWG was before layouts, and as a frame's file is.</summary>
        internal static CadPlot Model(CadDocument document)
        {
            var plot = new CadPlot();
            plot.Add(document.ModelSpace.Entities, p => p, 1, _ => true);
            return plot;
        }

        /// <summary>A layout, with the frame's file where the drawing reads one.</summary>
        internal static CadPlot Layout(CadDocument document, string name, CadDocument frame)
        {
            var plot = new CadPlot();
            var paper = document.Layouts.Single(l => l.Name == name).AssociatedBlock.Entities.ToArray();
            plot.Add(paper, p => p, 1, _ => true);
            foreach (var insert in paper.OfType<Insert>())
            {
                // The frame lies where it was drawn, at its own size.
                if (insert.InsertPoint.X != 0 || insert.InsertPoint.Y != 0 || insert.XScale != 1 || insert.YScale != 1 || insert.Rotation != 0)
                    throw new InvalidOperationException("The frame is moved or scaled.");
                plot.Add((string.IsNullOrEmpty(insert.Block.BlockEntity.XRefPath) ? insert.Block : frame.ModelSpace).Entities, p => p, 1, _ => true);
            }
            // The first viewport is the paper's own.
            foreach (var view in paper.OfType<Viewport>().Where(v => v.Id != 1))
            {
                double scale = view.Height / view.ViewHeight, width = view.Width / scale;
                plot.Add(document.ModelSpace.Entities,
                    p => new XY(view.Center.X + (p.X - view.ViewCenter.X) * scale, view.Center.Y + (p.Y - view.ViewCenter.Y) * scale), scale,
                    points => points.All(p => Math.Abs(p.X - view.ViewCenter.X) <= width / 2 + 1e-6 && Math.Abs(p.Y - view.ViewCenter.Y) <= view.ViewHeight / 2 + 1e-6));
            }
            return plot;
        }

        private void Add(IEnumerable<Entity> entities, Func<XY, XY> paper, double scale, Func<XY[], bool> seen)
        {
            foreach (var entity in entities)
            {
                if (entity is Dimension dimension)
                {
                    Add(dimension.Block.Entities, paper, scale, seen);
                    continue;
                }
                double height = 0, turn = 0;
                string words = null;
                XY[] points;
                switch (entity)
                {
                    case Insert _:
                    case Viewport _:
                        continue;
                    case MText text:
                        words = text.AttachmentPoint + text.Value;
                        height = text.Height;
                        turn = Math.Atan2(text.AlignmentPoint.Y, text.AlignmentPoint.X);
                        points = new[] { new XY(text.InsertPoint.X, text.InsertPoint.Y) };
                        break;
                    case LwPolyline line:
                        points = line.Vertices.Select(v => v.Location).ToArray();
                        words = string.Join(" ", line.Vertices.Select(v => Math.Round(v.Bulge, 3))) + line.IsClosed;
                        break;
                    case Arc arc:
                        arc.GetEndVertices(out XYZ start, out XYZ end);
                        points = new[] { new XY(arc.Center.X, arc.Center.Y), new XY(start.X, start.Y), new XY(end.X, end.Y) };
                        break;
                    case Circle circle:
                        points = new[] { new XY(circle.Center.X, circle.Center.Y), new XY(circle.Center.X + circle.Radius, circle.Center.Y) };
                        break;
                    case Hatch hatch:
                        words = hatch.Pattern.Name;
                        points = hatch.Paths.SelectMany(p => p.Edges).SelectMany(Ends).ToArray();
                        break;
                    default: throw new NotSupportedException(entity.GetType().Name);
                }
                if (points.Length > 0 && !seen(points)) continue;
                Marks.Add(new Mark { Of = entity, Words = words, Height = height * scale, Turn = turn, Scale = scale, Points = points.Select(paper).ToArray() });
            }
        }

        internal static IEnumerable<XY> Ends(Hatch.BoundaryPath.Edge edge)
        {
            switch (edge)
            {
                case Hatch.BoundaryPath.Polyline line: return line.Vertices.Select(v => new XY(v.X, v.Y));
                case Hatch.BoundaryPath.Line line: return new[] { line.Start, line.End };
                case Hatch.BoundaryPath.Arc arc: return new[] { arc.Center, new XY(arc.Center.X + arc.Radius, arc.Center.Y) };
                default: throw new NotSupportedException(edge.GetType().Name);
            }
        }

        /// <summary>The items of one that the other does not print at the same place, within a distance in millimetres.</summary>
        internal string[] Missing(CadPlot other, double within)
        {
            var left = other.Marks.ToLookup(m => m.Kind).ToDictionary(g => g.Key, g => g.ToList());
            var missing = new List<string>();
            foreach (var mark in Marks)
            {
                var near = left.TryGetValue(mark.Kind, out var same) ? same.OrderBy(m => m.From(mark)).FirstOrDefault() : null;
                if (near == null || near.From(mark) > within) missing.Add(mark.Kind + " at " + mark.Points.FirstOrDefault() + (near == null ? "" : ", off by " + near.From(mark)));
                else same.Remove(near);
            }
            return missing.ToArray();
        }
    }
}

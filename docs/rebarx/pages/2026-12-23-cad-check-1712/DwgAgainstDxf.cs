using System;using System.Linq;using System.Collections.Generic;using System.Globalization;using ACadSharp;using ACadSharp.Entities;using ACadSharp.IO;
class P{static string N(double d)=>Math.Round(d,5).ToString(CultureInfo.InvariantCulture);
static string D(Entity e){string s=e.GetType().Name+"|"+e.Layer.Name+"|"+e.LineWeight+"|"+e.LineType.Name+"|"+e.Color+"|"+e.Transparency.Value+"|";
switch(e){case LwPolyline p:s+=p.IsClosed+string.Join(";",p.Vertices.Select(v=>N(v.Location.X)+","+N(v.Location.Y)));break;
case Circle c:s+=N(c.Center.X)+","+N(c.Center.Y)+","+N(c.Radius)+(c is Arc a?","+N(a.StartAngle)+","+N(a.EndAngle):"");break;
case MText m:s+=N(m.InsertPoint.X)+","+N(m.InsertPoint.Y)+","+N(m.Height)+","+m.AttachmentPoint+","+N(m.AlignmentPoint.X)+","+N(m.AlignmentPoint.Y)+","+m.Style.Name+","+m.Value;break;
case Hatch h:s+=h.IsSolid+h.Pattern.Name+h.Paths.Count+","+string.Join(";",h.Paths.SelectMany(q=>q.Edges).Select(q=>q is Hatch.BoundaryPath.Polyline l?string.Join(" ",l.Vertices.Select(v=>N(v.X)+","+N(v.Y))):q is Hatch.BoundaryPath.Arc r?N(r.Center.X)+","+N(r.Center.Y)+","+N(r.Radius):q.GetType().Name));break;
case Dimension d:s+=d.Text+","+d.Style.Name+","+N(d.DefinitionPoint.X)+","+N(d.DefinitionPoint.Y)+","+N(d.TextMiddlePoint.X)+","+N(d.TextMiddlePoint.Y)+","+N(d.Measurement)+",block "+(d.Block==null?-1:d.Block.Entities.Count);break;}return s;}
static void Main(string[] a){foreach(var f in a){var w=DwgReader.Read(f+".dwg",null).Entities.Select(D).ToList();var x=DxfReader.Read(f+".dxf",null).Entities.Select(D).ToList();
var ow=new List<string>(w);foreach(var s in x)ow.Remove(s);var ox=new List<string>(x);foreach(var s in w)ox.Remove(s);
Console.WriteLine($"{System.IO.Path.GetFileName(f)}: dwg {w.Count} dxf {x.Count}, only dwg {ow.Count}, only dxf {ox.Count}, same order {w.SequenceEqual(x)}");foreach(var s in ow.Take(4))Console.WriteLine("  W "+s.Substring(0,Math.Min(300,s.Length)));foreach(var s in ox.Take(4))Console.WriteLine("  X "+s.Substring(0,Math.Min(300,s.Length)));}}}

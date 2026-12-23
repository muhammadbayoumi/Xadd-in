"""Draws #1525's options in an export of main: RXNAME, "size|line|line...", is how the PROJECT block prints the name (sized and
broken by fit.py), its lines centred in the block. Unset, the block prints as today. usage: python -P patch.py <export>.
The product's repository is never touched."""
import pathlib,sys
p=pathlib.Path(sys.argv[1])/'platform/mbi.platform/Drawing/SheetBlockContent.cs'; s=p.read_text(encoding='utf-8')
a='            AddText(primitives, cx, top - 5.5, englishName, 4.2, LabelAlignment.BottomCentre, SheetRoles.Text);\n'
assert s.count(a)==1
b='''            string form = Environment.GetEnvironmentVariable("RXNAME");
            if (!string.IsNullOrEmpty(form))
            {
                string[] parts = form.Split('|');
                double size = double.Parse(parts[0], CultureInfo.InvariantCulture), pitch = 1.33 * size;
                double first = top - 8 + (parts.Length - 2) * pitch / 2 - pitch / 2;
                for (int i = 1; i < parts.Length; i++)
                    AddText(primitives, cx, first - (i - 1) * pitch, parts[i], size, LabelAlignment.BottomCentre, SheetRoles.Text);
                return primitives.AsReadOnly();
            }
'''
p.write_text(s.replace(a,b+a),encoding='utf-8')

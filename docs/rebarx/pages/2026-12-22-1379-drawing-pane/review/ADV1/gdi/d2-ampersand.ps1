# How a ToolStripLabel draws a mark that holds '&' (D2's heading takes the mark since MOCK P1).
# The strip is drawn into a bitmap; no window is shown.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @"
using System.Collections.Generic;
using System.Windows.Forms;
public sealed class RecordingRenderer : ToolStripSystemRenderer
{
    public readonly List<string> Seen = new List<string>();
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        Seen.Add("text=[" + e.Text + "] format=" + e.TextFormat);
        base.OnRenderItemText(e);
    }
}
"@
$strip = New-Object System.Windows.Forms.ToolStrip
$strip.GripStyle = 'Hidden'
$strip.CanOverflow = $false
$strip.AutoSize = $false
$strip.Size = New-Object System.Drawing.Size(420, 40)
$renderer = New-Object RecordingRenderer
$strip.Renderer = $renderer
$label = New-Object System.Windows.Forms.ToolStripLabel
$label.Text = [string]::Concat('Elevation and sections ', [char]0xB7, ' A&B')
$null = $strip.Items.Add($label)
$null = $strip.Handle; $strip.PerformLayout(); $bmp = New-Object System.Drawing.Bitmap(420, 40)
$strip.DrawToBitmap($bmp, (New-Object System.Drawing.Rectangle(0, 0, 420, 40)))
$renderer.Seen | ForEach-Object { $_ }
'accessible name=[' + $label.AccessibilityObject.Name + ']'
$f = $label.Font
$flagsHide = [System.Windows.Forms.TextFormatFlags]'HidePrefix, SingleLine'
$flagsNo = [System.Windows.Forms.TextFormatFlags]'NoPrefix, SingleLine'
'width with HidePrefix ' + [System.Windows.Forms.TextRenderer]::MeasureText('A&B', $f, [System.Drawing.Size]::Empty, $flagsHide).Width + ', AB ' + [System.Windows.Forms.TextRenderer]::MeasureText('AB', $f, [System.Drawing.Size]::Empty, $flagsNo).Width + ', A&B literal ' + [System.Windows.Forms.TextRenderer]::MeasureText('A&B', $f, [System.Drawing.Size]::Empty, $flagsNo).Width
$bmp.Dispose(); $strip.Dispose()

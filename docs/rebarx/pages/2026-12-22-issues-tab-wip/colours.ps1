# Reads the window's theme colours the Issues tab draws with (round 8: the lines under a title in LinesInk), for Clay light and dark, and prints each pair's
# contrast (WCAG 2.2 relative luminance). Run: pwsh -File colours.ps1 -Bin <gallery bin folder>
param([string]$Bin)
Add-Type -AssemblyName System.Drawing
[void][Reflection.Assembly]::LoadFrom((Join-Path $Bin 'mbi.window.core.dll'))
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $Bin 'mbi.platform.dll'))
$registry = $asm.GetTypes() | Where-Object { $_.Name -eq 'PackRegistry' } | Select-Object -First 1
$themeType = $asm.GetTypes() | Where-Object { $_.FullName -eq 'mbi.platform.window.WindowTheme' }

function Lin([double]$c) { $c = $c / 255.0; if ($c -le 0.04045) { $c / 12.92 } else { [Math]::Pow(($c + 0.055) / 1.055, 2.4) } }
function Lum($col) { 0.2126 * (Lin $col.R) + 0.7152 * (Lin $col.G) + 0.0722 * (Lin $col.B) }
function Ratio($a, $b) { $la = Lum $a; $lb = Lum $b; $hi = [Math]::Max($la, $lb); $lo = [Math]::Min($la, $lb); [Math]::Round(($hi + 0.05) / ($lo + 0.05), 4) }
function Hex($c) { '#{0:x2}{1:x2}{2:x2}' -f $c.R, $c.G, $c.B }

$out = [ordered]@{}
foreach ($name in 'ClayLight', 'ClayDark', 'SupabaseLight', 'SupabaseDark', 'Contrast') {
    if ($name -eq 'Contrast') { $t = $themeType.GetMethod('Contrast').Invoke($null, @()) }
    else { $pack = $registry.GetField($name).GetValue($null); $t = $themeType.GetMethod('From').Invoke($null, @($pack)) }
    $page = $t.Page
    $bg = $t.Background
    $white = [System.Drawing.Color]::White
    $hover = $t.Hover
    $lines0 = if ($t.IsContrast) { $t.Foreground } else { $t.InactiveForeground }
    $lines1 = if ($t.IsContrast) { $t.HoverForeground } elseif ((Ratio $lines0 $hover) -ge 4.5) { $lines0 } else { $t.HoverForeground }
    # Q2 B: concept v26's --bad for the look (v26.html:30-31), white words (#ptabs .n color:#fff).
    $mint = $name -like 'Supabase*'
    $dark = $name -like '*Dark'
    $pillHex = if ($mint) { if ($dark) { '#fa8880' } else { '#ab413e' } } else { if ($dark) { '#f28b82' } else { '#b3261e' } }
    $pill = [System.Drawing.ColorTranslator]::FromHtml($pillHex)
    $rows = [ordered]@{
        'title: Foreground on Background' = @($t.Foreground, $bg)
        'title hovered: HoverForeground on Hover' = @($t.HoverForeground, $hover)
        # Round 8 (FR-C21): the Detail and the place take v26's --fg3, InactiveForeground, and WindowText in a contrast theme;
        # on a hovered row they keep it where it holds 4.5:1 on the fill, else they take the hover foreground (LinesInk).
        'detail and place: LinesInk on Background' = @($lines0, $bg)
        'detail and place hovered: LinesInk on Hover' = @($lines1, $hover)
        'chevron: InactiveForeground on Background' = @($t.InactiveForeground, $bg)
        'chevron hovered: InactiveForeground on Hover' = @($t.InactiveForeground, $hover)
        'Error sign: StopText on Background' = @($page.StopText, $bg)
        'Error sign hovered: StopText on Hover' = @($page.StopText, $hover)
        'Warning sign: WarningText on Background' = @($page.WarningText, $bg)
        'Warning sign hovered: WarningText on Hover' = @($page.WarningText, $hover)
        'Info sign: Info on Background' = @($page.Info, $bg)
        'Info sign hovered: Info on Hover' = @($page.Info, $hover)
        'line under a row: Border on Background' = @($t.Border, $bg)
        'focus ring: Focus on Background' = @($t.Focus, $bg)
        'focus ring hovered: Focus on Hover' = @($t.Focus, $hover)
        'skeleton: Skeleton on Background' = @($page.Skeleton, $bg)
        'tab count, open tab: HoverForeground on Pressed' = @($t.HoverForeground, $t.Pressed)
        'tab count, other tab: Foreground on Background' = @($t.Foreground, $bg)
        'Q2 C words, open tab: InactiveForeground on Pressed' = @($t.InactiveForeground, $t.Pressed)
        'Q2 C words, open tab in contrast: HoverForeground on Pressed' = @($t.HoverForeground, $t.Pressed)
        'Q2 C words, other tab: InactiveForeground on Background' = @($t.InactiveForeground, $bg)
        'Q5 B selected words: HoverForeground on Hover' = @($t.HoverForeground, $hover)
        'Q5 B selected sign and chevron, handed over in CellFormatting: HoverForeground on Hover' = @($t.HoverForeground, $hover)
        ('Q2 B pill: white on ' + $pillHex) = @($white, $pill)
    }
    $kindType = [mbi.window.core.BannerKind]
    foreach ($kind in [Enum]::GetValues($kindType)) {
        $own = [Reflection.BindingFlags]'Instance, NonPublic, Public'
        $text = $page.GetType().GetMethod('Text', $own).Invoke($page, @($kind))
        $fill = $page.GetType().GetMethod('Fill', $own).Invoke($page, @($kind))
        $rows[('Q1 B badge ' + $kind + ': Page.Text on Page.Fill')] = @($text, $fill)
    }
    $lines = @()
    foreach ($k in $rows.Keys) { $p = $rows[$k]; $lines += ('{0}: {1} on {2}, {3}:1' -f $k, (Hex $p[0]), (Hex $p[1]), (Ratio $p[0] $p[1])) }
    $out[$name] = $lines
}
$out | ConvertTo-Json -Depth 3

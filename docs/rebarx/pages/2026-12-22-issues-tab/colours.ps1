# Reads the window's theme colours the Issues tab draws with, for every pack, and prints each pair's contrast (WCAG 2.2 relative
# luminance). Round 9 (round 8, review A optional 4): the lines' and the chevron's colours come from the build's own LinesInk and
# ChevronInk, called on a list made without its constructor and given the theme, and every ratio is the build's own
# (PackColours.ContrastRatio), cut, never rounded, to four places, so no figure reads above its value.
# Run: pwsh -File colours.ps1 -Bin <gallery bin folder>
param([string]$Bin)
Add-Type -AssemblyName System.Drawing
[void][Reflection.Assembly]::LoadFrom((Join-Path $Bin 'mbi.window.core.dll'))
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $Bin 'mbi.platform.dll'))
$registry = $asm.GetTypes() | Where-Object { $_.Name -eq 'PackRegistry' } | Select-Object -First 1
$themeType = $asm.GetTypes() | Where-Object { $_.FullName -eq 'mbi.platform.window.WindowTheme' }
$listType = $asm.GetTypes() | Where-Object { $_.FullName -eq 'mbi.platform.window.FindingsList' }
$any = [Reflection.BindingFlags]'Instance, Static, NonPublic, Public'
$contrast = ($asm.GetTypes() | Where-Object { $_.FullName -eq 'mbi.platform.designsystem.PackColours' }).GetMethod('ContrastRatio', $any)
$themeField = $listType.GetField('_theme', $any)
$linesInk = $listType.GetMethod('LinesInk', $any)
$chevronInk = $listType.GetMethod('ChevronInk', $any)
if (-not ($contrast -and $themeField -and $linesInk -and $chevronInk)) { throw 'the build no longer holds ContrastRatio, _theme, LinesInk or ChevronInk' }

# The build's own ratio, cut to four places: 6.99886 reads 6.9988.
function Ratio($a, $b) { [Math]::Floor([double]$contrast.Invoke($null, @($a, $b)) * 10000) / 10000 }
function Hex($c) { '#{0:x2}{1:x2}{2:x2}' -f $c.R, $c.G, $c.B }

$out = [ordered]@{}
foreach ($name in 'ClayLight', 'ClayDark', 'SupabaseLight', 'SupabaseDark', 'Contrast') {
    if ($name -eq 'Contrast') { $t = $themeType.GetMethod('Contrast').Invoke($null, @()) }
    else { $pack = $registry.GetField($name).GetValue($null); $t = $themeType.GetMethod('From').Invoke($null, @($pack)) }
    $page = $t.Page
    $bg = $t.Background
    $white = [System.Drawing.Color]::White
    $hover = $t.Hover
    # The build's own rule: a list made without its constructor, given the theme, asked for its lines' and chevron's ink.
    $list = [System.Runtime.Serialization.FormatterServices]::GetUninitializedObject($listType)
    $themeField.SetValue($list, $t)
    $lines0 = $linesInk.Invoke($list, @($false))
    $lines1 = $linesInk.Invoke($list, @($true))
    $chevron0 = $chevronInk.Invoke($list, @($false))
    $chevron1 = $chevronInk.Invoke($list, @($true))
    # Q2 B: concept v26's --bad for the look (v26.html:30-31), white words (#ptabs .n color:#fff).
    $mint = $name -like 'Supabase*'
    $dark = $name -like '*Dark'
    $pillHex = if ($mint) { if ($dark) { '#fa8880' } else { '#ab413e' } } else { if ($dark) { '#f28b82' } else { '#b3261e' } }
    $pill = [System.Drawing.ColorTranslator]::FromHtml($pillHex)
    $rows = [ordered]@{
        'title: Foreground on Background' = @($t.Foreground, $bg)
        'title hovered: HoverForeground on Hover' = @($t.HoverForeground, $hover)
        # The Detail and the place take v26's --fg3 role, InactiveForeground, and WindowText in a contrast theme; on a hovered
        # row, the muted colour where the tertiary falls under 4.5:1 on the fill (round 9), else the hover foreground (LinesInk).
        'detail and place: LinesInk on Background' = @($lines0, $bg)
        'detail and place hovered: LinesInk on Hover' = @($lines1, $hover)
        'chevron: ChevronInk on Background' = @($chevron0, $bg)
        'chevron hovered: ChevronInk on Hover' = @($chevron1, $hover)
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

# HTML pages rendered by Edge for Render-ExtIcons.ps1: the icon sheet (every icon in a grid, cropped afterwards) and the
# preview board. Dot-sourced by Render-ExtIcons.ps1.

function ConvertTo-HtmlText([string]$Text) { [System.Net.WebUtility]::HtmlEncode($Text) }

<#
  Writes the icon sheet: $Items laid out on a $Columns-wide grid of $Size px cells, without gaps, on a transparent page.
  Round flags: the 1x1 SVG of $FlagsDir clipped to a disc (cover, like the app's ImageBrush UniformToFill).
  Tokens: the fill (flat or radial gradient with the app's geometry) and the label (Segoe UI Variable Text SemiBold,
  font size LabelScale x diameter, like RoundFlag). Every icon gets the same inset ring ($RingWidth px of $RingColor).
  Returns the page height in CSS px.
#>
function Write-IconSheetHtml {
    param(
        [Parameter(Mandatory)][object[]]$Items,
        [Parameter(Mandatory)][string]$FlagsDir,
        [Parameter(Mandatory)][string]$Out,
        [Parameter(Mandatory)][pscustomobject]$Gradient,
        [int]$Columns = 12,
        [int]$Size = 128,
        [double]$RingWidth = 4,
        [string]$RingColor = 'rgba(128,128,128,0.45)'
    )
    $inv = [Globalization.CultureInfo]::InvariantCulture
    $sb = [System.Text.StringBuilder]::new()
    $rows = [math]::Ceiling($Items.Count / $Columns)
    [void]$sb.AppendLine('<!DOCTYPE html><html><head><meta charset="utf-8"><style>')
    [void]$sb.AppendLine('html,body{margin:0;padding:0;background:transparent;overflow:hidden}')
    [void]$sb.AppendLine(('.i{{position:absolute;width:{0}px;height:{0}px;border-radius:50%;overflow:hidden}}' -f $Size))
    [void]$sb.AppendLine('.f{position:absolute;inset:0;background-size:cover;background-position:center;background-repeat:no-repeat}')
    [void]$sb.AppendLine('.t{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;' +
        "font-family:'Segoe UI Variable Text','Segoe UI',sans-serif;font-weight:600;white-space:nowrap}")
    [void]$sb.AppendLine(('.r{{position:absolute;inset:0;border-radius:50%;box-shadow:inset 0 0 0 {0}px {1}}}' -f $RingWidth.ToString($inv), $RingColor))
    [void]$sb.AppendLine('</style></head><body>')
    for ($n = 0; $n -lt $Items.Count; $n++) {
        $item = $Items[$n]
        $x = ($n % $Columns) * $Size
        $y = [math]::Floor($n / $Columns) * $Size
        [void]$sb.Append(('<div class="i" style="left:{0}px;top:{1}px">' -f $x, $y))
        if ($item.Kind -eq 'round') {
            $svg = ([Uri](Join-Path $FlagsDir ($item.Flag + '.svg'))).AbsoluteUri
            [void]$sb.Append(('<div class="f" style="background-image:url(''{0}'')"></div>' -f $svg))
        }
        else {
            if ($item.Gradient) {
                $fill = 'radial-gradient(circle {0}px at {1}px {2}px, {3} 0%, {4} {5}%, {6} 100%)' -f
                    ($Gradient.Radius * $Size).ToString($inv), ($Gradient.CenterX * $Size).ToString($inv), ($Gradient.CenterY * $Size).ToString($inv),
                    $item.Highlight, $item.Fill, ($Gradient.MidOffset * 100).ToString($inv), $item.Shade
            }
            else { $fill = $item.Fill }
            $fontSize = [math]::Max(1, $Size * $item.LabelScale)
            [void]$sb.Append(('<div class="f" style="background:{0}"></div>' -f $fill))
            [void]$sb.Append(('<div class="t" style="color:{0};font-size:{1}px">{2}</div>' -f $item.LabelColor, $fontSize.ToString($inv), (ConvertTo-HtmlText $item.Label)))
        }
        [void]$sb.AppendLine('<div class="r"></div></div>')
    }
    [void]$sb.AppendLine('</body></html>')
    [IO.File]::WriteAllText($Out, $sb.ToString(), [System.Text.UTF8Encoding]::new($false))
    return [int]($rows * $Size)
}

<#
  Writes the preview board: the PNG files of $Entries (objects with Code and File) on a light and a dark panel,
  at $Large px with the code below, and at $Small px (Command Palette list size). Returns the page size (Width, Height).
#>
function Write-PreviewHtml {
    param(
        [Parameter(Mandatory)][object[]]$Entries,
        [Parameter(Mandatory)][string]$Out,
        [int]$Columns = 8,
        [int]$Large = 48,
        [int]$Small = 20
    )
    $cell = $Large + 40
    $rows = [math]::Ceiling($Entries.Count / $Columns)
    $panelW = $Columns * $cell + 32
    $panelH = $rows * ($cell + $Small + 14) + 56
    $sb = [System.Text.StringBuilder]::new()
    [void]$sb.AppendLine('<!DOCTYPE html><html><head><meta charset="utf-8"><style>')
    [void]$sb.AppendLine("html,body{margin:0;padding:0;font-family:'Segoe UI Variable Text','Segoe UI',sans-serif}")
    [void]$sb.AppendLine(('.p{{float:left;width:{0}px;height:{1}px;padding:16px;box-sizing:border-box}}' -f $panelW, $panelH))
    [void]$sb.AppendLine('.light{background:#F3F3F3;color:#1A1A1A}.dark{background:#202020;color:#E6E6E6}')
    [void]$sb.AppendLine('h1{font-size:14px;font-weight:600;margin:0 0 12px}')
    [void]$sb.AppendLine(('.c{{display:inline-block;width:{0}px;text-align:center;vertical-align:top;margin-bottom:14px}}' -f $cell))
    [void]$sb.AppendLine('.c span{display:block;font-size:11px;margin-top:2px}.c img{display:block;margin:0 auto}')
    [void]$sb.AppendLine('</style></head><body>')
    foreach ($theme in 'light', 'dark') {
        [void]$sb.AppendLine(('<div class="p {0}"><h1>{0} theme: {1} px and {2} px</h1>' -f $theme, $Large, $Small))
        foreach ($e in $Entries) {
            $src = ([Uri]$e.File).AbsoluteUri
            [void]$sb.Append(('<div class="c"><img src="{0}" width="{1}" height="{1}"><span>{2}</span><img src="{0}" width="{3}" height="{3}"></div>' -f
                $src, $Large, (ConvertTo-HtmlText $e.Code), $Small))
        }
        [void]$sb.AppendLine('</div>')
    }
    [void]$sb.AppendLine('</body></html>')
    [IO.File]::WriteAllText($Out, $sb.ToString(), [System.Text.UTF8Encoding]::new($false))
    return [pscustomobject]@{ Width = 2 * $panelW; Height = $panelH }
}

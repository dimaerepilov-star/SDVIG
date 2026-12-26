param([Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Run)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dir=(Resolve-Path "$root/artifacts/UI04/$Run").Path
$py="$HOME/.codex/tools/headroom-venv/Scripts/python.exe"
$time=Get-Date -Format o
$space=& $py -B "$root/.forge/roles/storage.py" check --root $root --peak-mib 49152 --path $env:TEMP
$code=$LASTEXITCODE
Write-Host "$time glyph regions incl. 1024 MiB buffers + 48128 MiB concurrent, storage exit=$code $space"
if($code){throw 'storage'}
Add-Type -AssemblyName System.Drawing
function Get-Luminance([string]$rgb){
    $v=foreach($i in 0,2,4){
        $c=[Convert]::ToInt32($rgb.Substring($i,2),16)/255
        if($c -le .04045){$c/12.92}else{[math]::Pow(($c+.055)/1.055,2.4)}
    }
    .2126*$v[0]+.7152*$v[1]+.0722*$v[2]
}
# Screen-space ROIs for the default 1600x900 route. No matching against world pixels.
function Measure-Region($name,[string]$target,$x,$y,$w,$h,[string]$back=''){
    $counts=@{}
    for($i=$x;$i -lt $x+$w;$i++){for($j=$y;$j -lt $y+$h;$j++){
        $key=$im.GetPixel($i,$j).Name.Substring(2).ToUpperInvariant()
        $counts[$key]++
    }}
    $mode=$counts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1
    $row=[ordered]@{frame=$frame;sha256=$hash;region=$name;xywh="$x $y $w $h";target=$target;observed='';pixels=0;exact=[int]$counts[$target];background=$back;mode=$mode.Key;contrast='';result='UNRESOLVED'}
    if(!$back){
        $row.observed=$mode.Key
        $row.pixels=$mode.Value
        $row.result=if($row.exact -eq $w*$h){'EXACT'}else{'MISMATCH'}
    }else{
        # Repeated brightest/darkest glyph core, independent of the requested RGB.
        $light=(Get-Luminance $target) -gt (Get-Luminance $back)
        $fg=$counts.GetEnumerator() | Where-Object {$_.Value -ge 8 -and $_.Key -ne $mode.Key} |
            Sort-Object {Get-Luminance $_.Key} -Descending:$light | Select-Object -First 1
        if($fg){
            $f=Get-Luminance $fg.Key
            $b=Get-Luminance $mode.Key
            $row.observed=$fg.Key
            $row.pixels=$fg.Value
            $row.contrast=[math]::Round(([math]::Max($f,$b)+.05)/([math]::Min($f,$b)+.05),2)
            $row.result=if($fg.Key -eq $target -and $mode.Key -eq $back){'EXACT'}else{'MISMATCH'}
        }
    }
    [pscustomobject]$row
}
$rows=foreach($slot in 1,2){
    $frame="$slot/open"
    $file="$dir/pair/$slot/CampaignProof/open.png"
    $hash=(Get-FileHash $file).Hash
    $im=[Drawing.Bitmap]::new($file)
    try{
        if($im.Height -ne 900 -or $im.Width -notin 1600,2100){throw "Unexpected resolution $frame"}
        $x=[int](($im.Width-1600)/2)
        Measure-Region Title E5E5E2 ($x+15) 44 185 32 222528
        Measure-Region Panel 222528 ($x+210) 45 80 20
        Measure-Region Slot 92989B ($x+16) 102 83 21 222528
        Measure-Region Accent D6A555 ($x+18) 155 100 2
        Measure-Region Key D6A555 ($x+262) 782 35 25 222528
        Measure-Region Ground 141618 ($x+1220) 700 180 38
    }finally{$im.Dispose()}
}
$out="$dir/glyphs.csv"
$rows | Export-Csv $out -NoClobber
$rows | Format-Table frame,region,target,observed,pixels,exact,mode,contrast,result

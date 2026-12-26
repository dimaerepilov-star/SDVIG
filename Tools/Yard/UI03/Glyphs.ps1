param([Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Run)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dir=(Resolve-Path "$root/artifacts/UI03/$Run").Path
$py="$PSHOME/../../python/python.exe"
$time=Get-Date -Format o
$space=& $py -B "$root/.forge/roles/storage.py" check --root $root --peak-mib 28672 --path $env:TEMP
$code=$LASTEXITCODE
Write-Host "$time glyph regions incl. 1024 MiB buffers + 27648 MiB concurrent, storage exit=$code $space"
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
$rows=foreach($frame in 'hud-editor','hud-ammo','hud-slots','hud-interact','hud-pickup','hud-exit-repeat'){
    $file="$dir/CampaignProof/$frame.png"
    if(!(Test-Path -LiteralPath $file)){
        [pscustomobject]@{frame=$frame;sha256='';region='';xywh='';target='';observed='';pixels=0;exact=0;background='';mode='';contrast='';result='NOT_RUN'}
        continue
    }
    $hash=(Get-FileHash $file).Hash
    $im=[Drawing.Bitmap]::new($file)
    try{
        if($im.Width -ne 1600 -or $im.Height -ne 900){throw "1600x900 required: $frame"}
        switch($frame){
            'hud-editor' {
                Measure-Region Title E5E5E2 39 30 233 42 141618
                Measure-Region Selected 141618 718 35 86 28 D6A555
                Measure-Region Inactive E5E5E2 875 35 90 28 222528
                Measure-Region Hint 92989B 42 754 590 31 141618
                Measure-Region PreviewTask E5E5E2 67 323 253 38 222528
                Measure-Region Background 141618 300 30 120 30
                Measure-Region Panel 222528 975 35 35 24
                Measure-Region Accent D6A555 815 35 35 24
                Measure-Region Healthy 59D98A 94 535 12 16
                Measure-Region Wounded F3D653 88 559 24 24
                Measure-Region Severe FF9943 88 592 24 15
                Measure-Region Critical EF5353 73 560 7 50
            }
            'hud-ammo' {
                # Numbers are directly over the world. Count adjacent ink and offset shadow
                # only, without interpreting a world colour as the text background.
                $pairs=@{};$exact=0
                for($i=1310;$i -lt 1564;$i++){for($j=815;$j -lt 862;$j++){
                    $ink=$im.GetPixel($i,$j)
                    if($ink.R -lt 190 -or $ink.G -lt 190 -or $ink.B -lt 190){continue}
                    $rgb=$ink.Name.Substring(2).ToUpperInvariant()
                    if($rgb -eq 'E5E5E2'){$exact++}
                    $shadow=$im.GetPixel(($i+1),($j+2))
                    if($shadow.R -le 50 -and $shadow.G -le 50 -and $shadow.B -le 50){
                        $pairs[$rgb+':'+$shadow.Name.Substring(2).ToUpperInvariant()]++
                    }
                }}
                $best=$pairs.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1
                $seen=$shade='';$result='UNRESOLVED'
                if($best.Value -ge 8){
                    $seen,$shade=$best.Key.Split(':')
                    $result=if($best.Key -eq 'E5E5E2:141618'){'EXACT'}else{'MISMATCH'}
                }
                [pscustomobject]@{frame=$frame;sha256=$hash;region='AmmoShadowPairs';xywh='1310 815 254 47';target='E5E5E2';observed=$seen;pixels=[int]$best.Value;exact=$exact;background='141618';mode=$shade;contrast='';result=$result}
            }
            'hud-slots' {
                $active=$im.GetPixel(630,156).Name.Substring(2) -eq 'd6a555'
                $a=if($active){530}else{805}
                $b=if($active){805}else{530}
                Measure-Region ActiveSlot D6A555 $a 107 258 43 222528
                Measure-Region OtherSlot E5E5E2 $b 107 258 43 222528
                Measure-Region SlotPanel 222528 535 104 90 6
                Measure-Region ActiveLine D6A555 ($a+15) 156 190 1
            }
            'hud-interact' {
                Measure-Region Prompt E5E5E2 712 509 176 37 141618
                Measure-Region PromptBackground 141618 780 507 40 4
            }
            'hud-pickup' {
                Measure-Region Item E5E5E2 1243 744 216 29 141618
                Measure-Region Quantity D6A555 1494 744 62 29 141618
            }
            'hud-exit-repeat' {
                Measure-Region Exit E5E5E2 535 29 397 40 141618
                Measure-Region Seconds D6A555 966 29 95 40 141618
                Measure-Region ExitBackground 141618 530 27 120 5
            }
        }
    }finally{$im.Dispose()}
}
$out="$dir/glyphs.csv"
for($n=2;Test-Path -LiteralPath $out;$n++){$out="$dir/glyphs-$n.csv"}
$rows | Export-Csv $out -NoClobber
Write-Host $out
$rows | Format-Table frame,region,target,observed,pixels,exact,mode,contrast,result

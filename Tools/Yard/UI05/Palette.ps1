param([Parameter(Mandatory)][string]$Frames,[Parameter(Mandatory)][string]$OutDir,
      [Parameter(Mandatory)][ValidateRange(1024,1048576)][int]$PeakMiB)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$Frames=(Resolve-Path -LiteralPath $Frames).Path
$OutDir=(Resolve-Path -LiteralPath $OutDir).Path
$log=Join-Path $OutDir 'palette-storage.log'
"$(Get-Date -Format o) 1024 MiB PNG buffers + concurrent work, total $PeakMiB MiB, TEMP=$env:TEMP" | Add-Content $log
& "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B "$root/.forge/roles/storage.py" check --root $root --peak-mib $PeakMiB --path $env:TEMP --path $OutDir --path $Frames | Add-Content $log
$code=$LASTEXITCODE
"exit=$code" | Add-Content $log
if($code){throw 'storage check failed'}
Add-Type -AssemblyName System.Drawing
if(!('Swatch05' -as [type])){
Add-Type @"
using System;
using System.Collections.Generic;
public static class Swatch05 {
    public static int[] Count(int[] pixels,int[] colors) {
        var counts=new Dictionary<int,int>();
        foreach(int p in pixels){int c=p&0xFFFFFF;int n;counts.TryGetValue(c,out n);counts[c]=n+1;}
        var result=new int[colors.Length*3];
        for(int i=0;i<colors.Length;i++){
            int target=colors[i],best=int.MaxValue,n=0,nearest=0,exact;
            counts.TryGetValue(target,out exact);
            foreach(var kv in counts){
                int c=kv.Key,dist=0;
                for(int shift=0;shift<=16;shift+=8)dist=Math.Max(dist,Math.Abs(((c>>shift)&255)-((target>>shift)&255)));
                if(dist<best || (dist==best && kv.Value>n)){best=dist;nearest=c;n=kv.Value;}
            }
            result[i*3]=exact;result[i*3+1]=nearest;result[i*3+2]=best;
        }
        return result;
    }
}
"@
}
$colors='141618','222528','E5E5E2','92989B','D6A555'
$rgb=[int[]]($colors|ForEach-Object {[Convert]::ToInt32($_,16)})
$rows=foreach($file in Get-ChildItem -LiteralPath $Frames -Recurse -File -Filter '*.png'){
    $im=[Drawing.Bitmap]::new($file.FullName)
    try{
        $row=[ordered]@{frame=$file.FullName;size="$($im.Width)x$($im.Height)";sha256=(Get-FileHash -LiteralPath $file.FullName).Hash}
        $rect=[Drawing.Rectangle]::new(0,0,$im.Width,$im.Height)
        $data=$im.LockBits($rect,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try{
            $pixels=[int[]]::new($im.Width*$im.Height)
            [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$pixels,0,$pixels.Length)
            $counts=[Swatch05]::Count($pixels,$rgb)
            for($i=0;$i -lt $colors.Count;$i++){
                $color=$colors[$i]
                $row[$color]=$counts[3*$i]
                $row["nearest_$color"]=$counts[3*$i+1].ToString('X6')
                $row["maxChannelDelta_$color"]=$counts[3*$i+2]
            }
        }finally{$im.UnlockBits($data)}
        [pscustomobject]$row
    }finally{$im.Dispose()}
}
if(!$rows){throw 'No PNG frames found'}
$rows | Export-Csv (Join-Path $OutDir 'palette.csv') -NoClobber -NoTypeInformation
$rows | Format-Table frame,size,'141618','222528',E5E5E2,92989B,D6A555

param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$py="$PSHOME/../../python/python.exe"
"$(Get-Date -Format o) read-only PNG samples, 1024 MiB incl. buffers, 23552 MiB concurrent, TEMP=$env:TEMP" | Add-Content "$root/artifacts/UI03/$Run/storage.log"
& $py -B .forge/roles/storage.py check --root $root --peak-mib 24576 --path $env:TEMP | Add-Content "$root/artifacts/UI03/$Run/storage.log"
$code=$LASTEXITCODE
"exit=$code" | Add-Content "$root/artifacts/UI03/$Run/storage.log"
if($code){throw 'storage'}
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Collections.Generic;
public static class Swatch03 {
    public static int[] Count(int[] pixels,int[] colors) {
        var table=new Dictionary<int,int>();
        for(int i=0;i<colors.Length;i++)table[colors[i]]=i;
        var count=new int[colors.Length];
        foreach(var pixel in pixels)if(table.TryGetValue(pixel & 0xFFFFFF,out int i))count[i]++;
        return count;
    }
}
"@
$colors='141618','222528','E5E5E2','92989B','D6A555','59D98A','F3D653','FF9943','EF5353'
$rgb=[int[]]($colors|ForEach-Object {[Convert]::ToInt32($_,16)})
$rows=foreach($file in Get-ChildItem "$root/artifacts/UI03/$Run/CampaignProof/*.png"){
    $im=[Drawing.Bitmap]::new($file.FullName)
    try{
        $row=[ordered]@{frame=$file.BaseName;size="$($im.Width)x$($im.Height)";sha256=(Get-FileHash $file.FullName).Hash}
        $rect=[Drawing.Rectangle]::new(0,0,$im.Width,$im.Height)
        $data=$im.LockBits($rect,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try{
            $pixels=[int[]]::new($im.Width*$im.Height)
            [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$pixels,0,$pixels.Length)
            $counts=[Swatch03]::Count($pixels,$rgb)
            for($i=0;$i -lt $colors.Count;$i++){$row[$colors[$i]]=$counts[$i]}
        }finally{$im.UnlockBits($data)}
        [pscustomobject]$row
    }finally{$im.Dispose()}
}
$rows | Export-Csv "$root/artifacts/UI03/$Run/palette.csv" -NoClobber
$rows | Where-Object frame -in 'hud-editor','hud-exit','hud-slots','hud-ammo','hud-interact','ui02-settings','hud-field' | Format-Table frame,size,'141618','222528',E5E5E2,92989B,D6A555,'59D98A',F3D653,FF9943,EF5353

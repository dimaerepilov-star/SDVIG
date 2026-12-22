#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$expectedVersion=(Get-Content -Raw -LiteralPath (Join-Path (Split-Path $Game) 'release.json') | ConvertFrom-Json).version
$portable=Join-Path (Split-Path $Game) 'PortableSettings'
if(Test-Path -LiteralPath $portable){throw 'Use a disposable installation without PortableSettings'}
if(Test-Path -LiteralPath $Output){if(Get-ChildItem -LiteralPath $Output -Force){throw 'Use an empty output folder'}}
$Output=(New-Item -ItemType Directory -Force -Path $Output).FullName
# Read-only snapshots of this player only. Short-lived connections between samples and UDP
# are outside this evidence. No ETW driver, packet capture, or firewall changes.
if(!('ProfileTcp204' -as [type])){
    Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;
public static class ProfileTcp204 {
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr data,ref int length,bool sort,int family,int table,uint reserved);
    public static string[] Sample(int pid) {
        var result=new List<string>();
        foreach(int family in new[]{2,23}) {
            int length=0;
            uint error=GetExtendedTcpTable(IntPtr.Zero,ref length,false,family,5,0);
            if(error!=122 || length<4)throw new InvalidOperationException("TCP size "+error);
            IntPtr data=Marshal.AllocHGlobal(length);
            try {
                error=GetExtendedTcpTable(data,ref length,false,family,5,0);
                if(error==122)continue;
                if(error!=0)throw new InvalidOperationException("TCP snapshot "+error);
                bool v4=family==2;
                int count=Marshal.ReadInt32(data),stride=v4?24:56;
                for(int i=0;i<count;i++){
                    var row=IntPtr.Add(data,4+i*stride);
                    if(Marshal.ReadInt32(row,stride-4)!=pid)continue;
                    int state=Marshal.ReadInt32(row,v4?0:48);
                    if(state==2)continue;
                    byte[] address=new byte[v4?4:16];
                    Marshal.Copy(IntPtr.Add(row,v4?12:24),address,0,address.Length);
                    var ip=new IPAddress(address);
                    int port=(ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(row,v4?16:44));
                    result.Add((IPAddress.IsLoopback(ip)?"loopback":"other")+":"+port);
                }
            } finally {Marshal.FreeHGlobal(data);}
        }
        return result.ToArray();
    }
}
"@
}
$receiver=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$receiver.Start()
$port=$receiver.LocalEndpoint.Port
$encoding=[Text.Encoding]::GetEncoding(28591)
$world=Join-Path $Output 'test-world.sqlite'
Set-Content -LiteralPath $world -Value 'WORLD_SECRET_204'
$worldHash=(Get-FileHash $world).Hash
function Receive-Report {
    param([string]$Action,[string]$Archive)
    $socket=$receiver.AcceptTcpClient()
    try {
        $stream=$socket.GetStream()
        $stream.ReadTimeout=8000
        $header=''
        while(!$header.EndsWith("`r`n`r`n")){
            $b=$stream.ReadByte()
            if($b -lt 0 -or $header.Length -gt 16384){throw 'Malformed request'}
            $header+=[char]$b
        }
        if($header -notmatch '^POST /feedback HTTP/' -or $header -notmatch '(?im)^Content-Length: (\d+)'){throw 'Bad feedback headers'}
        $size=[int]$Matches[1]
        if($size -gt 65536){throw 'Oversized request'}
        if($header -match 'Expect: 100-continue'){$stream.Write([Text.Encoding]::ASCII.GetBytes("HTTP/1.1 100 Continue`r`n`r`n"))}
        $body=[byte[]]::new($size)
        for($offset=0;$offset -lt $size;){
            $read=$stream.Read($body,$offset,$size-$offset)
            if(!$read){throw 'Truncated report'}
            $offset+=$read
        }
        $stream.Write([Text.Encoding]::ASCII.GetBytes("HTTP/1.1 200 OK`r`nContent-Length: 0`r`nConnection: close`r`n`r`n"))
        [IO.File]::WriteAllBytes((Join-Path $Output "$Action.multipart"),$body)
        $raw=$encoding.GetString($body)
        if(!$raw.Contains("feedback-$Action") -or $raw -match 'TEST_SECRET_204|TEST_PERSON_204|CODE_204|WORLD_SECRET_204'){throw 'Bad feedback body'}
        if($Action -eq 'text' -and ($raw.Contains('diagnostics') -or $raw.Contains("PK$([char]3)"))){throw 'Unexpected attachment'}
        if($Action -eq 'attach' -and !$raw.Contains($encoding.GetString([IO.File]::ReadAllBytes($Archive)))){throw 'Wrong attachment'}
    } finally { $socket.Dispose() }
}
function Invoke-InstalledProfile {
    param([string]$Mode,[string]$Action,[string]$Profile)
    $root=Join-Path $Output "$Mode-$Profile"
    $transfer=Join-Path $Output "$Mode-transfer.json"
    $log=Join-Path $Output "$Mode-$Action.log"
    $arguments=@('-batchmode','-nographics','-yardOnly','-logFile',$log,'--settings-root',$root,'-yardProfileProof',$Action,$transfer,"$port")
    if($Mode -eq 'portable'){$arguments+='--portable'}
    $info=[Diagnostics.ProcessStartInfo]::new($Game)
    $info.WorkingDirectory=Split-Path $Game
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    foreach($arg in $arguments){$info.ArgumentList.Add($arg)}
    if($Action -eq 'game'){
        . "$PSScriptRoot/Hidden203.ps1"
        $serverPort=Get-Random -Minimum 46000 -Maximum 47000
        $process=[Hidden203]::Start($Game,"-batchmode -campaignTest install204 -yardProfileProof -proofRT -testPort $serverPort --settings-root `"$root`" -logFile `"$log`"",$Output)
    }else{
        $process=[Diagnostics.Process]::Start($info)
    }
    $seen=0
    $samples=0
    $destinations=[Collections.Generic.HashSet[string]]::new()
    try {
        $timeout=[Diagnostics.Stopwatch]::StartNew()
        while(!$process.WaitForExit(40)){
            $samples++
            foreach($destination in [ProfileTcp204]::Sample($process.Id)){[void]$destinations.Add($destination)}
            if($timeout.Elapsed.TotalSeconds -gt 60){throw "Timeout $log"}
            if($receiver.Pending()){
                if($Action -notin 'attach','text' -or $seen){throw 'Unrequested report'}
                Receive-Report $Action (Join-Path $root 'Settings/diagnostics.zip')
                $seen++
            }
        }
        if($receiver.Pending() -or $seen -ne [int]($Action -in 'attach','text')){throw 'Wrong report count'}
        $marker=if($Action -eq 'game'){'[Installed204]'}else{"[ProfileProof] PASS $Action"}
        if($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch $marker)){throw "Failed $log"}
        "$Mode $Action samples=$samples tcp=$($destinations -join ',')" | Add-Content (Join-Path $Output 'tcp.txt')
        if($destinations -match '^other:'){throw "Unexpected non-loopback TCP during $Action"}
        if($Action -eq 'game' -and !$destinations.Contains("loopback:$serverPort")){throw 'Game connection not observed'}
        "$Mode $Action requests=$seen PASS" | Tee-Object -FilePath (Join-Path $Output 'results.txt') -Append
    } finally {
        if(!$process.HasExited){$process.Kill();$process.WaitForExit()}
        $process.Dispose()
    }
}
try {
    Invoke-InstalledProfile windows game session
    Start-Sleep -Seconds 4
    $save=@(Get-ChildItem "$Output/TestData/Worlds/*/world.json")
    if($save.Count -ne 1){throw 'Expected one isolated world'}
    $saveHash=(Get-FileHash $save[0].FullName).Hash
    $session=Join-Path $Output 'windows-session/Settings/profile.json'
    $sessionHash=(Get-FileHash $session).Hash
    $sessionData=Get-Content -Raw -LiteralPath $session | ConvertFrom-Json
    if($sessionData.levels[0] -ne 43 -or $sessionData.motion -ne 21){throw 'Campaign settings missing'}
    foreach($mode in 'windows','portable'){
        Invoke-InstalledProfile $mode export A
        $source=Join-Path $Output "$mode-A/Settings/profile.json"
        $destination=Join-Path $Output "$mode-B/Settings/profile.json"
        if($mode -eq 'portable'){
            $source=Join-Path $Output 'portable-original.json'
            $destination=Join-Path $portable 'profile.json'
            Move-Item -LiteralPath $destination -Destination $source
        }
        $baseline=(Get-FileHash $source).Hash
        Invoke-InstalledProfile $mode import B
        Invoke-InstalledProfile $mode restart B
        if((Get-FileHash $destination).Hash -ne $baseline -or (Get-FileHash $source).Hash -ne $baseline){throw 'Profile drift'}
    }
    $archive=Join-Path $Output 'windows-B/Settings/diagnostics.zip'
    if(Test-Path -LiteralPath $archive){throw 'Unrequested archive'}
    foreach($action in 'decline','text','attach'){
        Invoke-InstalledProfile windows $action B
        $zip=[IO.Compression.ZipFile]::OpenRead($archive)
        try {
            if($zip.Entries.Count -ne 1 -or $zip.Entries[0].FullName -ne 'incident.json'){throw 'Unexpected archive contents'}
            $reader=[IO.StreamReader]::new($zip.Entries[0].Open())
            try {$json=$reader.ReadToEnd()} finally {$reader.Dispose()}
            $item=ConvertFrom-Json $json
            if(($item.PSObject.Properties.Name -join ',') -ne 'version,playerVersion,category,occurredUtc' -or $item.version -ne $expectedVersion -or !$item.playerVersion -or $item.playerVersion -eq 'unknown' -or $item.category -ne 'Error' -or !$item.occurredUtc -or $json -match 'TEST_SECRET_204|TEST_PERSON_204|CODE_204|WORLD_SECRET_204|Users|[A-Za-z]:[\\/]'){throw 'Unexpected incident data'}
            Set-Content -LiteralPath (Join-Path $Output "$action-incident.json") -Value $json
        } finally {$zip.Dispose()}
    }
    if((Get-FileHash $session).Hash -ne $sessionHash){throw 'Campaign settings changed'}
    if((Get-FileHash $save[0].FullName).Hash -ne $saveHash){throw 'Isolated campaign world changed'}
    if((Get-FileHash $world).Hash -ne $worldHash){throw 'World marker changed'}
    'PASS isolated redirected Windows settings, portable settings, opt-in feedback to loopback. No system-wide network trace.' | Tee-Object -FilePath (Join-Path $Output 'results.txt') -Append
} finally {$receiver.Stop()}

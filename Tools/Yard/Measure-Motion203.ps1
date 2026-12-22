#requires -Version 7
param([Parameter(Mandatory)][string]$Run,[switch]$PlayerOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path $Run).Path
$summary=foreach($role in 'a','b'){
    $logs=if($PlayerOnly){'Player'}else{'Player','Reload'}
    foreach($log in $logs){
        $states=0;$renders=0;$moving=0;$nonzero=0;$serverError=0.;$maximumPending=0.;$maximumLead=0.;$maximumCamera=0.;$sum=0.
        $last=$null
        foreach($line in [IO.File]::ReadLines("$root/$role/$log.log")){
            if($line.StartsWith('[Applied203] ')){
                if($line -notmatch '^\[Applied203\] (tick=\d+ time=\S+ zone=\d+ ack=(\d+)) sx=(\S+) sz=(\S+) px=(\S+) pz=(\S+) ax=(\S+) az=(\S+)$'){throw "Invalid application $line"}
                $last=$Matches[1];$ack=[int]$Matches[2];$sx=[double]$Matches[3];$sz=[double]$Matches[4]
                $pending=[Math]::Sqrt([Math]::Pow([double]$Matches[5],2)+[Math]::Pow([double]$Matches[6],2))
                $ax=[double]$Matches[7];$az=[double]$Matches[8]
                $err=[Math]::Sqrt([Math]::Pow($ax-$sx,2)+[Math]::Pow($az-$sz,2))
                $states++;if($ack -gt 0){$moving++};if($pending -gt 0){$nonzero++}
                $serverError=[Math]::Max($serverError,$err)
                $maximumPending=[Math]::Max($maximumPending,$pending)
            }elseif($line.StartsWith('[Camera203] ')){
                if($line -notmatch '^\[Camera203\] (tick=\d+ time=\S+ zone=\d+ ack=\d+) ax=(\S+) az=(\S+) lx=(\S+) lz=(\S+) gx=\S+ gz=\S+ cx=(\S+) cz=(\S+)$'){throw "Invalid camera $line"}
                if($Matches[1] -ne $last -or [double]$Matches[2] -ne $ax -or [double]$Matches[3] -ne $az){throw "Unmatched frame $line"}
                $lead=[Math]::Sqrt([Math]::Pow([double]$Matches[4],2)+[Math]::Pow([double]$Matches[5],2))
                $delta=[Math]::Sqrt([Math]::Pow([double]$Matches[6]-$sx,2)+[Math]::Pow([double]$Matches[7]-$sz,2))
                $renders++;$sum+=$delta
                $maximumLead=[Math]::Max($maximumLead,$lead)
                $maximumCamera=[Math]::Max($maximumCamera,$delta)
            }
        }
        if(!$moving -or !$renders -or $serverError -gt .0001 -or $maximumPending -gt .2201){throw "Check motion $role $log"}
        [ordered]@{role=$role;log=$log;frames=$states;nonzeroAck=$moving;nonzeroPending=$nonzero;maxPendingM=$maximumPending
            maxAppliedErrorM=$serverError;matchedCameraFrames=$renders;maxLeadM=$maximumLead;maxCameraOffsetM=$maximumCamera;meanCameraOffsetM=$sum/$renders}
    }
}
ConvertTo-Json -InputObject @($summary) | Set-Content "$root/motion-summary203.json"

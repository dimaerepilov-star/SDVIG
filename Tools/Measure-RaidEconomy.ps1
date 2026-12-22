# Illustrative balance model, independent of game saves. Amounts are in rubles.
# Success rates, shares and cost rates use fractions in the interval [0,1].
[CmdletBinding()]
param(
    [ValidateRange(0,1)][double]$SuccessRate = 0.55,
    [ValidateRange(0,1)][double]$ExpenseRate = 0.375,
    [ValidateRange(0,100000000)][double]$FailureCost = 200000,
    [ValidateRange(1,1440)][double]$MinutesPerAttempt = 30,
    [ValidateRange(1,4)][int]$Players = 1,
    [ValidateRange(0,1)][double]$BaseShare = 0.35,
    [ValidateRange(0,1)][double]$StashShare = 0.30,
    [ValidateRange(0,100000000)][double]$BonusPerSuccess = 0,
    [ValidateRange(0,100000000)][double]$ExtraCostPerAttempt = 0,
    [Alias('UnpricedRooms')][ValidateRange(0,100000000)][double]$OtherRoomCosts = 3984000,
    [ValidateRange(0,100000000)][double]$KitPrice = 1750000,
    [double[]]$Weights = @(20,15,15,15,10,10,10,5),
    [double[]]$Revenue = @(150000,200000,250000,350000,450000,500000,650000,800000)
)

$ErrorActionPreference = 'Stop'
if ($BaseShare + $StashShare -gt 1) { throw 'Savings shares cannot exceed 100% together.' }
if ($Weights.Count -ne 8 -or $Revenue.Count -ne 8) { throw 'Use eight entries in district order.' }
$weightedSum = 0.0
$weightSum = 0.0
for ($i = 0; $i -lt 8; $i++) {
    if ($Weights[$i] -lt 0 -or $Revenue[$i] -lt 0) { throw 'Negative district weights or revenue.' }
    $weightedSum += $Weights[$i] * $Revenue[$i]
    $weightSum += $Weights[$i]
}
if ($weightSum -le 0) { throw 'At least one district must have positive weight.' }

# The district mix is conditional on successful extraction. Bonus is the
# player's share after splitting any contract rewards. Transport is included.
$gross = $weightedSum / $weightSum
$netSuccess = $gross * (1 - $ExpenseRate) + $BonusPerSuccess
$netAttempt = $SuccessRate * $netSuccess - (1 - $SuccessRate) * $FailureCost - $ExtraCostPerAttempt
$perHour = $netAttempt * 60 / $MinutesPerAttempt
$basePerHour = $perHour * $BaseShare * $Players
$stashPerHour = $perHour * $StashShare
$baseCost = 1860000 + 440000 + $OtherRoomCosts
$stashCost = 5500000

# No finite savings horizon when the net flow is zero or negative.
[pscustomobject]@{
    Players = $Players
    RevenuePerSuccess = [math]::Round($gross,2)
    NetPerSuccess = [math]::Round($netSuccess - $ExtraCostPerAttempt,2)
    NetPerAttempt = [math]::Round($netAttempt,2)
    NetPerPlayerHour = [math]::Round($perHour,2)
    BreakEvenPercent = if ($netSuccess + $FailureCost -gt 0) {
        [math]::Round(100 * ($FailureCost + $ExtraCostPerAttempt) / ($netSuccess + $FailureCost),2)
    }
    KitSuccessfulRaids = if ($netSuccess -gt $ExtraCostPerAttempt) {
        [math]::Ceiling($KitPrice / ($netSuccess - $ExtraCostPerAttempt))
    }
    KitAttemptsIfSavingAll = if ($netAttempt -gt 0) { [math]::Ceiling($KitPrice / $netAttempt) }
    BaseCost = $baseCost
    BaseIncomePerHour = [math]::Round($basePerHour,2)
    BaseHours = if ($basePerHour -gt 0) { [math]::Round($baseCost / $basePerHour,1) }
    StashHours = if ($stashPerHour -gt 0) { [math]::Round($stashCost / $stashPerHour,1) }
}

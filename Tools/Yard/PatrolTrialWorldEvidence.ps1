function ItemOccurrences($node,[int]$id) {
    if($node -is [System.Collections.IDictionary]){
        if($node.Contains('id') -and $node.id -eq $id -and $node.Contains('key') -and $node.Contains('qty')){1}
        foreach($value in $node.Values){ItemOccurrences $value $id}
    } elseif($node -is [array]){
        foreach($value in $node){ItemOccurrences $value $id}
    }
}
function Verify-SurrenderItem($world,$event) {
    $region=$world.maps.Values | Where-Object {$_.id -eq $event.scene -and $_.generation -eq $event.generation}
    $cache=$region.caches | Where-Object id -EQ $event.detail.surrenderCache
    $npc=$region.targets | Where-Object id -EQ $event.actor
    $id=$event.detail.weapon
    $cache -and $npc.rival.surrendered -and !$npc.heldWeapon -and
        @($cache.items | Where-Object id -EQ $id).Count -eq 1 -and @(ItemOccurrences $world $id).Count -eq 1
}

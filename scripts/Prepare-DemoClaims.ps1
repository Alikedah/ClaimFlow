[CmdletBinding()]
param(
    [ValidateSet('https://localhost:7178', 'https://localhost:7191')]
    [string]$Api = 'https://localhost:7178',
    [Parameter(Mandatory)][string]$Manifest,
    [Security.SecureString]$DemoPassword
)

$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Manifest) {
    throw 'The manifest already exists. Use a new path and an empty demo database.'
}
if (!$DemoPassword) { $DemoPassword = Read-Host 'Existing synthetic demo password' -AsSecureString }

function Invoke-ClaimApi($Identity, $Path, $Method = 'Get', $Body = $null) {
    $request = @{ Uri = "$Api/api/v1/$Path"; Method = $Method; TimeoutSec = 20 }
    if ($Identity) { $request.Headers = @{ Authorization = "Bearer $($Identity.accessToken)" } }
    if ($null -ne $Body) {
        $request.ContentType = 'application/json'
        $request.Body = $Body | ConvertTo-Json -Compress
    }
    try { Invoke-RestMethod @request }
    catch {
        $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 'connection error' }
        throw "$Method /api/v1/$Path failed ($status). No request body or token was logged."
    }
}

$accounts = @{
    A = @('claimant@example.test', 'MY', 'Claimant')
    B = @('claimant-other@example.test', 'MY', 'Claimant')
    S = @('claimant-sg@example.test', 'SG', 'Claimant')
    M1 = @('officer@example.test', 'MY', 'Officer')
    M2 = @('officer-other@example.test', 'MY', 'Officer')
    S1 = @('officer-sg@example.test', 'SG', 'Officer')
}
$sessions = @{}
foreach ($key in @('A','B','S','M1','M2','S1')) {
    $email, $market, $role = $accounts[$key]
    $login = Invoke-ClaimApi $null 'auth/login' 'Post' @{
        email = $email
        password = [System.Net.NetworkCredential]::new('', $DemoPassword).Password
    }
    if ($login.user.email -ne $email -or $login.user.market -ne $market -or $role -notin $login.user.roles) {
        throw "Unexpected profile for $email. No claims were created."
    }
    $sessions[$key] = $login
}
Remove-Variable DemoPassword
foreach ($key in @('A','B','S')) {
    $summary = Invoke-ClaimApi $sessions[$key] 'dashboard/personal'
    if ($summary.totalClaims -ne 0) { throw 'Demo claimant already has claims. Use a fresh isolated database.' }
}
foreach ($key in @('M1','S1')) {
    if ((Invoke-ClaimApi $sessions[$key] 'dashboard/summary').totalClaims -ne 0) {
        throw 'The market already has claims. Use a fresh isolated database.'
    }
}

# Amounts are integer minor units. Dates are relative to the UTC date at preparation.
$scenarios = @(
    @{ Owner='A'; State='Submitted'; Type='Motor'; Days=3; Claimed=148050; Description='Rear bumper was damaged when a vehicle rolled backward in a parking bay.' }
    @{ Owner='A'; Officer='M1'; State='UnderReview'; Type='Property'; Days=11; Claimed=325075; Description='A burst laundry supply hose damaged laminate flooring.' }
    @{ Owner='A'; Officer='M2'; State='Assessment'; Type='Motor'; Days=16; Claimed=480025; Estimate=375050; Description='A low-speed car park collision damaged a door and side mirror.' }
    @{ Owner='A'; Officer='M1'; State='AwaitingInformation'; Type='Property'; Days=20; Claimed=610040; Estimate=540075; Description='Wind displaced roof tiles and rain entered an upstairs room.' }
    @{ Owner='A'; Officer='M1'; State='Settled'; Type='Motor'; Days=42; Claimed=255090; Estimate=230050; Approved=220025; Description='A tree branch cracked the windscreen while the vehicle was parked.' }
    @{ Owner='A'; Officer='M2'; State='Rejected'; Type='Property'; Days=47; Claimed=292525; Estimate=175050; Description='A timber cabinet showed swelling and visible moisture damage.' }
    @{ Owner='B'; State='Submitted'; Type='Property'; Days=5; Claimed=215090; Description='Rain entered through a damaged window frame and stained the landing wall.' }
    @{ Owner='B'; Officer='M1'; State='Assessment'; Type='Motor'; Days=12; Claimed=294525; Estimate=240060; Description='A parking manoeuvre damaged the rear quarter panel.' }
    @{ Owner='B'; Officer='M2'; State='AwaitingInformation'; Type='Property'; Days=24; Claimed=770050; Estimate=620025; Description='A kitchen pipe leak damaged lower cabinets and nearby flooring.' }
    @{ Owner='B'; Officer='M2'; State='Approved'; Type='Motor'; Days=29; Claimed=516075; Estimate=440050; Approved=420025; Description='Road debris damaged the front grille and radiator support.' }
    @{ Owner='S'; State='Submitted'; Type='Motor'; Days=4; Claimed=118075; Description='Another vehicle scraped the rear door while pulling out of a parking space.' }
    @{ Owner='S'; Officer='S1'; State='Assessment'; Type='Property'; Days=17; Claimed=460050; Estimate=340025; Description='Water from a failed valve damaged a storeroom ceiling.' }
    @{ Owner='S'; Officer='S1'; State='AwaitingInformation'; Type='Motor'; Days=25; Claimed=265040; Estimate=215075; Description='A falling object damaged the bonnet in a covered car park.' }
    @{ Owner='S'; Officer='S1'; State='Settled'; Type='Property'; Days=53; Claimed=380090; Estimate=320050; Approved=298075; Description='An internal water leak damaged built-in shelving and wall finishes.' }
    @{ Owner='B'; State='Submitted'; Type='Motor'; Days=2; Claimed=175025; Description='Concurrent pickup test. A bicycle rack tipped against a parked vehicle and dented the tailgate.' }
)

$rows = [System.Collections.Generic.List[object]]::new()
foreach ($scenario in $scenarios) {
    $owner = $sessions[$scenario.Owner]
    $officer = if ($scenario.Officer) { $sessions[$scenario.Officer] }
    try {
        $claim = Invoke-ClaimApi $owner 'claims' 'Post' @{
            type = $scenario.Type
            incidentDate = [DateTime]::UtcNow.AddDays(-$scenario.Days).ToString('yyyy-MM-dd')
            description = "[Final demo] $($scenario.Description)"
            claimedAmount = $scenario.Claimed
        }
        $path = "claims/$($claim.summary.id)"
        if ($officer) { $claim = Invoke-ClaimApi $officer "$path/assign" 'Post' }
        if ($scenario.Estimate) {
            $claim = Invoke-ClaimApi $officer "$path/assess" 'Post' @{ amount = $scenario.Estimate }
        }
        if ($scenario.State -eq 'AwaitingInformation') {
            $claim = Invoke-ClaimApi $officer "$path/request-information" 'Post' @{
                text = 'Please provide the repair estimate and describe which items were damaged.'
            }
        }
        if ($scenario.State -eq 'Settled') {
            $claim = Invoke-ClaimApi $officer "$path/request-information" 'Post' @{ text = 'Please confirm the repair scope.' }
            $claim = Invoke-ClaimApi $owner "$path/information-response" 'Post' @{ text = 'The estimate covers only the damaged parts and labour.' }
            $claim = Invoke-ClaimApi $officer "$path/assess" 'Post' @{ amount = $scenario.Estimate }
        }
        if ($scenario.Approved) {
            $claim = Invoke-ClaimApi $officer "$path/approve" 'Post' @{ amount = $scenario.Approved }
        }
        if ($scenario.State -eq 'Settled') {
            $claim = Invoke-ClaimApi $officer "$path/settle" 'Post' @{ amount = $scenario.Approved }
        }
        if ($scenario.State -eq 'Rejected') {
            $claim = Invoke-ClaimApi $officer "$path/reject" 'Post' @{
                text = 'The synthetic inspection describes gradual deterioration and does not substantiate the reported sudden incident.'
            }
        }
        if ($claim.summary.status -ne $scenario.State) { throw 'The resulting claim status did not match the data plan.' }
        Write-Host "$($claim.summary.reference): $($claim.summary.status)"
    }
    catch {
        Write-Warning "Stopped on $($scenario.Type) for $($owner.user.email): $($_.Exception.Message)"
        throw
    }
    finally {
        if ($claim) {
            $assignedEmail = if ($claim.summary.officerId -and $officer) { $officer.user.email }
            $rows.Add([pscustomobject]@{
                Reference = $claim.summary.reference
                Id = $claim.summary.id
                Owner = $owner.user.email
                Officer = $assignedEmail
                Status = $claim.summary.status
                Type = $claim.summary.type
                Currency = $claim.summary.currency
                ClaimedMinor = $claim.summary.claimedAmount
                EstimatedMinor = $claim.estimatedAmount
                ApprovedMinor = $claim.approvedAmount
                SettledMinor = $claim.settledAmount
                PickupRace = $scenario.Description.StartsWith('Concurrent pickup test.')
            })
            $rows | Export-Csv -LiteralPath $Manifest -NoTypeInformation -Encoding UTF8
            $claim = $null
        }
    }
}

function Assert-Counts($Actual, $Expected, $Label) {
    foreach ($property in $Expected.Keys) {
        if ($Actual.$property -ne $Expected[$property]) {
            throw "Unexpected $Label value for ${property}: expected $($Expected[$property]), found $($Actual.$property)."
        }
    }
}
$personal = @{
    A = @{ totalClaims=6; activeClaims=4; awaitingResponse=1; approvedAwaitingSettlement=0; completedClaims=2 }
    B = @{ totalClaims=5; activeClaims=5; awaitingResponse=1; approvedAwaitingSettlement=1; completedClaims=0 }
    S = @{ totalClaims=4; activeClaims=3; awaitingResponse=1; approvedAwaitingSettlement=0; completedClaims=1 }
}
foreach ($key in @('A','B','S')) {
    Assert-Counts (Invoke-ClaimApi $sessions[$key] 'dashboard/personal') $personal[$key] "claimant $key"
}
$my = Invoke-ClaimApi $sessions.M1 'dashboard/summary'
$myPeer = Invoke-ClaimApi $sessions.M2 'dashboard/summary'
$sg = Invoke-ClaimApi $sessions.S1 'dashboard/summary'
foreach ($report in @($my, $myPeer)) {
    Assert-Counts $report @{ totalClaims=11; openClaims=9; unassignedClaims=3; myActiveClaims=3; completedClaims=2 } 'MY dashboard'
    Assert-Counts $report.liabilities[0] @{ currency='MYR'; outstandingMinorUnits=2195235; unknownEstimates=4 } 'MY liability'
}
Assert-Counts $sg @{ totalClaims=4; openClaims=3; unassignedClaims=1; myActiveClaims=2; completedClaims=1 } 'SG dashboard'
Assert-Counts $sg.liabilities[0] @{ currency='SGD'; outstandingMinorUnits=555100; unknownEstimates=1 } 'SG liability'
Assert-Counts ($my.workload | Where-Object officerId -eq $sessions.M1.user.id) @{ openClaims=3; settledClaims=1; rejectedClaims=0; completedClaims=1 } 'MY officer 1'
Assert-Counts ($my.workload | Where-Object officerId -eq $sessions.M2.user.id) @{ openClaims=3; settledClaims=0; rejectedClaims=1; completedClaims=1 } 'MY officer 2'
Assert-Counts ($sg.workload | Where-Object officerId -eq $sessions.S1.user.id) @{ openClaims=2; settledClaims=1; rejectedClaims=0; completedClaims=1 } 'SG officer'
Write-Host 'Verified claimant totals, market dashboards, officer workload and liability through the API.'
Write-Host "Prepared $($rows.Count) claims. Manifest: $Manifest"

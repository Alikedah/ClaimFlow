# Final multi-account demo data

Use this dataset for manual verification. The original `claimflow.db` is separate. The prepared `claimflow-final-demo.db` contains only the six standard synthetic accounts and 15 synthetic cases. Its account IDs and password belong to this isolated database. The accounts in the original database were left intact.

## Start the prepared demo

In a PowerShell **API** terminal:

```powershell
Set-Location C:\Projects\ClaimFlow
dotnet dev-certs https --check --trust
$env:ConnectionStrings__ClaimFlow = "Data Source=$(Join-Path $PWD 'claimflow-final-demo.db')"
$env:Demo__Enabled = 'false'
$key = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($key)
$rng.Dispose()
$env:Jwt__SigningKey = [Convert]::ToBase64String($key)
Remove-Item Env:Kafka__BootstrapServers -ErrorAction SilentlyContinue
dotnet run --project backend/ClaimFlow.Api --launch-profile https
```

In a second PowerShell **Angular** terminal:

```powershell
Set-Location C:\Projects\ClaimFlow\frontend
npm.cmd start
```

Open [ClaimFlow](http://localhost:4200/). API and Scalar run at [localhost:7178](https://localhost:7178/scalar/v1). The API must run for preparation and review; Angular is needed for browser review. Kafka is optional for both. Without a broker configuration, lifecycle events remain queued. To publish them, start Kafka with `docker compose up -d --wait` and set `$env:Kafka__BootstrapServers = '127.0.0.1:9092'` before starting the API.

The generated synthetic password is encrypted for the current Windows account. In a third PowerShell terminal, copy it directly to the clipboard without printing it. Paste it into the password field for any of the six listed [synthetic accounts](HUMAN_REVIEW.md#a-run-the-complete-app-on-windows), then clear the clipboard if desired.

```powershell
$secure = Get-Content -LiteralPath "$env:LOCALAPPDATA\ClaimFlow\final-demo-password.dpapi" | ConvertTo-SecureString
Set-Clipboard -Value ([System.Net.NetworkCredential]::new('', $secure).Password)
Remove-Variable secure
# After pasting into the login form
Set-Clipboard -Value ''
```

## Reproduce on another fresh database

In **API**, use the setup above with a new filename such as `claimflow-final-demo-2.db`. Before starting the API, run `dotnet ef database update --project backend/ClaimFlow.Api`, set `$env:Demo__Enabled = 'true'`, and set the synthetic seed password in that shell:

```powershell
$seed = Read-Host 'Choose a synthetic password with uppercase, lowercase, digit and symbol' -AsSecureString
$env:Demo__Password = [System.Net.NetworkCredential]::new('', $seed).Password
Remove-Variable seed
```

With that API listening on HTTPS and using the new database, run in **Checks** from the repository root. The script prompts for the same password. It checks the account roles and markets and refuses a database with existing claims in either market, or an existing manifest. Run one preparation process at a time. Each saved claim is recorded in the manifest, including partial progress if a later action fails.

```powershell
New-Item -ItemType Directory -Path .\frontend\tmp -Force | Out-Null
.\scripts\Prepare-DemoClaims.ps1 -Manifest .\frontend\tmp\final-demo-claims-2.csv
```

## Expected dashboard baseline

All counts below are before manual changes. The [generated manifest](../frontend/tmp/final-demo-claims.csv) lists full references, IDs, owners, statuses, assigned officers, currencies, and claimed, estimated, approved and settled amounts. Monetary columns are minor units. `PickupRace=True` identifies the reserved Malaysian case.

| Claimant | Total | Active | Awaiting response | Approved awaiting settlement | Completed |
| --- | ---: | ---: | ---: | ---: | ---: |
| claimant@example.test | 6 | 4 | 1 | 0 | 2 |
| claimant-other@example.test | 5 | 5 | 1 | 1 | 0 |
| claimant-sg@example.test | 4 | 3 | 1 | 0 | 1 |

| Market queue | Total | Open | Unassigned | Under review | Assessment | Awaiting information | Approved | Settled | Rejected | Completed |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Malaysia, either officer | 11 | 9 | 3 | 1 | 2 | 2 | 1 | 1 | 1 | 2 |
| Singapore officer | 4 | 3 | 1 | 0 | 1 | 1 | 0 | 1 | 0 | 1 |

| Officer | Open assigned | Settled | Rejected | Completed |
| --- | ---: | ---: | ---: | ---: |
| officer@example.test | 3 | 1 | 0 | 1 |
| officer-other@example.test | 3 | 0 | 1 | 1 |
| officer-sg@example.test | 2 | 1 | 0 | 1 |

| Market | Outstanding liability | Open without estimate |
| --- | ---: | ---: |
| Malaysia | MYR 21,952.35 | 4 |
| Singapore | SGD 5,551.00 | 1 |

## Manual verification sequence

1. Sign in as each claimant. Compare their dashboard and list with the manifest. As the other Malaysian claimant, a direct details request for a claim you do not own should return 404.
2. Sign in separately as both Malaysian officers. Compare their market queues and distinct personal assignments. Attempt an action on the other officer's assigned claim and expect 403. As the Singapore officer, a direct read of a Malaysian claim should return 404.
3. Respond to one Awaiting Information claim as its owner. Verify the timeline and the return to Under Review. As its assignee, assess it again. Approve or reject an assessed claim and check history and dashboard counts.
4. Settle the seeded Approved claim as `officer-other@example.test` for **MYR 4,200.25**. With no other changes, Malaysian liability should fall to **MYR 17,752.10** and that officer's completed count should rise to two.
5. Use the manifest row with `PickupRace=True`. In two sessions, submit pickup as the two Malaysian officers nearly simultaneously. Expect one success, one 409 from the API, and one assignment in the history.

Stop the API and Angular with **Ctrl+C**. If you started Kafka for this review, `docker compose stop kafka` preserves the volume.

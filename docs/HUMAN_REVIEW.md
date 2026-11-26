# ClaimFlow Human Review

## A. Run the complete app on Windows

1. Open `C:\Projects\ClaimFlow` as a folder in VS Code. Start Docker Desktop and wait for its Linux engine. In VS Code, open **Terminal → New Terminal** and select PowerShell. Use three terminals named **API**, **Angular** and **Checks**. Kafka runs detached. The verified toolchain uses .NET SDK 10.0.404, Node.js 26.13.1, npm 11.20.0 and Docker Compose v5.7.1.
2. In **Checks**, start the broker. The Docker context should point to the working Linux engine, for example `desktop-linux`.

   ```powershell
   Set-Location C:\Projects\ClaimFlow
   docker context show
   docker info --format '{{.OSType}}'
   docker compose up -d --wait
   docker compose ps
   Test-NetConnection 127.0.0.1 -Port 9092
   ```

   Expect Linux, a healthy Kafka service and `TcpTestSucceeded : True`. If Docker Desktop is running but the active context points elsewhere, use `docker --context desktop-linux compose up -d --wait` and the same context prefix in the later Docker commands.
3. In **API**, prepare the database. Stop if any command fails. Checking the certificate is read-only. If it fails, review and run `dotnet dev-certs https --trust` yourself and accept the local trust prompt before continuing. Recheck trust and reopen the browser if necessary.

   ```powershell
   Set-Location C:\Projects\ClaimFlow
   dotnet dev-certs https --check --trust
   dotnet restore ClaimFlow.slnx
   dotnet tool restore
   $env:ConnectionStrings__ClaimFlow = "Data Source=$(Join-Path $PWD 'claimflow.db')"
   dotnet ef database update --project backend/ClaimFlow.Api
   ```

4. In the same **API** terminal, generate a signing key and choose a synthetic password containing uppercase and lowercase letters, a digit and a symbol. Existing accounts retain their original passwords. For an independent repeatable demo, choose a fresh ignored SQLite filename in step 3 and apply migrations to it. Leave the API running.

   ```powershell
   $key = New-Object byte[] 32
   $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
   $rng.GetBytes($key)
   $rng.Dispose()
   $env:Jwt__SigningKey = [Convert]::ToBase64String($key)
   $env:Demo__Enabled = 'true'
   $password = Read-Host 'Synthetic demo password' -AsSecureString
   $env:Demo__Password = [System.Net.NetworkCredential]::new('', $password).Password
   $env:Kafka__BootstrapServers = '127.0.0.1:9092'
   dotnet run --project backend/ClaimFlow.Api --launch-profile https
   ```

5. In **Angular**, install and start the frontend. Leave it running. Use the exact localhost origin below. If the CLI offers another port because 4200 is occupied, free port 4200 before retrying so the Development CORS origin still matches.

   ```powershell
   Set-Location C:\Projects\ClaimFlow\frontend
   npm.cmd ci
   npm.cmd start
   ```

6. In **Checks**, verify the endpoints. The API health endpoint checks whether the process responds. Use the Kafka and workflow checks below to exercise dependencies.

   ```powershell
   (Invoke-WebRequest 'https://localhost:7178/health' -UseBasicParsing).Content
   (Invoke-WebRequest 'https://localhost:7178/openapi/v1.json' -UseBasicParsing).StatusCode
   (Invoke-WebRequest 'http://localhost:4200/' -UseBasicParsing).StatusCode
   docker compose ps
   ```

   Expected results are `Healthy`, 200, 200 and a healthy broker. The Angular app is at [localhost:4200](http://localhost:4200/). The API base is `https://localhost:7178/api/v1`. The HTTPS launch profile also binds HTTP port 5103 for redirection. API documentation is available in [Scalar](https://localhost:7178/scalar/v1) and [OpenAPI JSON](https://localhost:7178/openapi/v1.json).
7. Sign in using the password chosen when the database was first seeded.

   | Market | Claimants | Officers |
   | --- | --- | --- |
   | MY | `claimant@example.test`, `claimant-other@example.test` | `officer@example.test`, `officer-other@example.test` |
   | SG | `claimant-sg@example.test` | `officer-sg@example.test` |

8. To inspect Kafka events, submit a claim first, then run in **Checks**. Use an extra terminal if you want to continue running verification commands while watching the stream.

   ```powershell
   docker compose exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:29092 --topic claimflow.claim-events.v1 --from-beginning --property print.key=true
   ```

9. Shut down safely. Press **Ctrl+C** in the consumer, Angular and API terminals. In **Checks**, run `docker compose stop kafka` from the root. This preserves SQLite data and the Kafka named volume. Close the API PowerShell terminal to clear its process-local credentials and key. If rerunning, a fresh signing key invalidates tokens from the previous run.

## C. Source review findings

Severity reflects the current local prototype and how the issue would affect broader use. Findings are from code inspection. No fixes were applied.

| Severity | Location | Explanation and impact | Recommended correction |
| --- | --- | --- | --- |
| Medium | [AuthController.Login](../backend/ClaimFlow.Api/Auth/AuthController.cs#L24), [ClaimsController.Actor](../backend/ClaimFlow.Api/Claims/ClaimsController.cs#L14), [DashboardController.Summary](../backend/ClaimFlow.Api/Claims/DashboardController.cs#L14) | Claims and dashboard trust role and market from a valid 30-minute token. A later role or market change, or account removal, can leave old access effective until expiration. The demo has no account administration workflow. | Before exposing account management, use a server-validated security stamp or check current account scope for protected operations. Test a role or market change while a token is still active. |
| Medium | [OutboxPublisher.PublishNextAsync](../backend/ClaimFlow.Api/Messaging/OutboxPublisher.cs#L36) | The worker always picks the oldest unpublished row before checking its retry time. One repeatedly failing event blocks later events, including unrelated claims. | Keep same-claim order but allow other claims to publish. Add alerting or a failure quarantine only if that operational need arises. |
| Medium | [ClaimService.ChangeAsync](../backend/ClaimFlow.Api/Claims/ClaimService.cs#L91), [ClaimFlowDbContext.OnModelCreating](../backend/ClaimFlow.Api/Data/ClaimFlowDbContext.cs#L16) | Responding assumes exactly one open information request through `Single`. Normal transitions aim to maintain that rule. A future import or manual repair that leaves zero or multiple open requests produces a server error. | Add a database constraint for at most one unanswered request per claim and handle an inconsistent state explicitly. Test the failure path. |
| Medium | [ClaimWorkflowTests.cs](../backend/ClaimFlow.Tests/ClaimWorkflowTests.cs), [AuthenticationTests.cs](../backend/ClaimFlow.Tests/AuthenticationTests.cs), [app.spec.ts](../frontend/src/app/app.spec.ts) | The assignment test uses parallel requests and proves one winner, but does not force both to read the original version. Login throttling and a full live browser workflow also lack direct evidence. | Add a deterministic concurrency test for the stale-version path and a rate-limit test. Run the browser acceptance checklist using trusted HTTPS. |
| Low | [ClaimService.ListAsync and DashboardAsync](../backend/ClaimFlow.Api/Claims/ClaimService.cs#L19), [ClaimFlowDbContext.OnModelCreating](../backend/ClaimFlow.Api/Data/ClaimFlowDbContext.cs#L16) | Deep offset paging can get slower as data grows. The market index puts status before timestamp, so an unfiltered timestamp sort may need extra work. Dashboard counters use several queries and can reflect slightly different moments during updates. | Measure with representative data and SQLite query plans before adding indexes, cursor paging or snapshot reads. |
| Resolved | [API request example](../backend/ClaimFlow.Api/ClaimFlow.Api.http), [app.routes.ts](../frontend/src/app/app.routes.ts) | The unused weather API was removed during the enhancement. The final navigation correction uses the existing Angular Router. | Verify browser history and logout with the checklist below. |
| Low | [claims-api.ts](../frontend/src/app/claims-api.ts#L57) | The API origin is hardcoded. This is simple for the assessment, but changing the backend port or scheme requires rebuilding the UI. | Introduce one environment-based API base URL only if a second environment is needed. |

No Critical or High issue was identified in this source review. The service and controller split is proportionate for the current app. The concepts that merit rehearsal are **JWT lifetime versus account state**, **optimistic concurrency versus a process lock**, and **at-least-once delivery versus claiming exactly-once processing**. Trace them using the [guide](DEVELOPER_GUIDE.md) and the tests before reviewing the publisher configuration.

## D. Prepare independent review

Share a clean source snapshot and the following files. Use the source from the local checkpoint and attach the human-review documents separately if they remain uncommitted.

- Context and constraints. `README.md`, `MASTER_PROMPT.md`, `AGENTS.md`, `PROJECT_CONTEXT.md`, and `docs/REQUIREMENTS_TRACKER.md`. Include `docs/ARCHITECTURE.md`, `docs/API.md`, `docs/TESTING.md`, this document and the developer guide.
- Backend. `ClaimFlow.slnx`, `dotnet-tools.json`, `backend/ClaimFlow.Api/` source, project files, checked-in settings and migrations, and `backend/ClaimFlow.Tests/` source and project file.
- Frontend and messaging. `frontend/src/`, `frontend/package.json`, `frontend/package-lock.json`, `frontend/angular.json`, frontend TypeScript config files and `compose.yaml`.
- For history, supply `git log -3 --oneline` or reviewed journal excerpts. Screen the material for local details before sharing. Exclude `.git/`, `.codex/`, local settings, environment files, certificates, tokens, databases and sidecars, `node_modules/`, `bin/`, `obj/`, `dist/`, caches and confidential material. EF migrations and lockfiles are reproducibility inputs and belong in the source bundle.

### Manual acceptance checklist

Use fresh synthetic cases and record expected versus observed results. Use independent browser tabs or profiles for different users. Keep claim IDs from the submit response or browser Network panel for API checks. To test actions the UI correctly hides, use the API with Scalar or PowerShell and a token obtained via `POST /api/v1/auth/login`. See the [API reference](API.md) for exact routes and bodies. Keep tokens out of notes and screenshots.

For direct PowerShell checks, repeat this in **Checks** for the account under test. Assign the login response to a variable so the token is kept out of terminal output.

```powershell
$base = 'https://localhost:7178/api/v1'
$email = Read-Host 'Synthetic account email'
$secret = Read-Host 'Synthetic demo password' -AsSecureString
$body = @{
    email = $email
    password = [System.Net.NetworkCredential]::new('', $secret).Password
} | ConvertTo-Json
$login = Invoke-RestMethod "$base/auth/login" -Method Post -ContentType 'application/json' -Body $body
$headers = @{ Authorization = "Bearer $($login.accessToken)" }
(Invoke-WebRequest "$base/auth/me" -Headers $headers -UseBasicParsing).StatusCode
Remove-Variable body,secret
```

Use `$headers` on the protected requests. For exact status checks in Windows PowerShell, a failed request throws, so use `catch { [int]$_.Exception.Response.StatusCode }`. Close **Checks** after the review to clear its session variables.

- [ ] Confirm health and the UI open on the documented URLs. Try an incorrect password, then sign in correctly. Verify that `GET /api/v1/auth/me` returns 200 with a valid token and 401 with no token or an invalid token. Refresh Angular and confirm it requires login again.
- [ ] As the MY claimant, submit one Motor and one Property claim. Enter `1500.50` in one form and verify it displays as MYR 1,500.50. Check counts and recent updates on the dashboard, then filter My Claims and verify the details and initial timeline. Try a future incident date and confirm HTTP 400. The UI rejects negative amounts before submission.
- [ ] As the other MY claimant, verify the cases are absent from the list and direct detail/history requests return 404. As the SG officer, verify the MY cases are absent and direct pickup returns 404. As the owner, direct pickup returns 403.
- [ ] As the MY officer, pick up a Submitted case. Confirm UnderReview. As the second MY officer, verify a duplicate pickup returns 409 and an assessment attempt returns 403. For a fresh case, have two MY officers issue pickup nearly simultaneously and confirm only one success and one assignment history entry.
- [ ] As the assignee, confirm premature approval returns 409, then request information and confirm AwaitingInformation. As the owner, reply and see UnderReview with the recorded response. As the assignee, assess and approve with a positive amount. Confirm the owner's claim details show the decision.
- [ ] With the case Approved, try settling less than the approved amount and expect 400. Record the full approved amount and confirm Settled. Try the action again and expect 409.
- [ ] On the second case, assess and reject. Confirm a blank reason gives 400, a valid reason appears to the claimant, and later approval is rejected with 409.
- [ ] In the MY dashboard, refresh and compare open status and MYR liability before approval and after settlement or rejection. In Team Workload, check the assignee's all-time settled, rejected and completed figures and the row for the zero-load officer. Verify pending estimates are counted separately. Create an SG claim and verify the SG dashboard uses SGD and excludes MY cases.
- [ ] Watch the lifecycle topic and match the event key to the claim ID. In **Checks**, stop only Kafka with `docker compose stop kafka`. Submit and retrieve a fresh claim while the broker is down. Restart with `docker compose up -d --wait`, then rerun the consumer. Confirm the queued claim event appears and the earlier event remains readable. Confirm the event omits the claim description and user IDs.
- [ ] Record discrepancies and perform the safe shutdown above.
- [ ] Submit a fresh claimant case. Verify Back opens the Angular form and Forward opens the new detail page. Return to the list and verify that only one case was created. Repeat queue/detail navigation after an officer action and confirm the history contains that action once.
- [ ] Sign out and use Back. Verify sign-in remains required and no protected dashboard, list or claim details are visible. Sign in as the other claimant and verify the original claim is out of scope.

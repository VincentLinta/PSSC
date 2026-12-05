# PSSC Housing Allocation (Option B)

A local .NET 10 / C# 14 implementation of the three bounded contexts:

```text
Application evaluation  -- HousingCandidateQualifiedEvent -->  Allocation and offers
Allocation and offers    -- HousingAllocationsPublishedEvent -->  Housing and occupancy
```

Each context has one aggregate with closed record states and five typed transitions. The API persists successful changes through EF Core before publishing either integration event. Two Service Bus consumers build their own SQL projections; arrival and transfer do not publish to any other context.

## Run locally

Requirements: .NET 10 SDK and Docker running **Linux containers**. The emulator and SQL Server are for local development only.

```powershell
dotnet build
dotnet test --no-build
dotnet tool restore
```

Read the [emulator license](https://github.com/Azure/azure-service-bus-emulator-installer/blob/main/EMULATOR_EULA.txt) and [SQL Server license](https://go.microsoft.com/fwlink/?LinkId=746388). If you agree to both, run the following in PowerShell 7 from the solution directory:

```powershell
$env:ACCEPT_EULA = 'Y'
$env:MSSQL_SA_PASSWORD = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(20)) + '!aA9'
docker compose up -d --wait
Invoke-WebRequest http://127.0.0.1:5300/health
```

Repeat the health request until it returns HTTP 200. SQL Server listens on `127.0.0.1,15433`, and AMQP on `127.0.0.1:5672`. The Compose volume retains the application database; use the same local SQL password when restarting against that volume.

Set both connection strings for the two hosts. `SAS_KEY_VALUE` is the [documented fixed emulator key](https://learn.microsoft.com/azure/service-bus-messaging/test-locally-with-service-bus-emulator#choosing-the-right-connection-string), not an Azure credential.

```powershell
$sql = "Server=127.0.0.1,15433;Database=PsscHousing;User Id=sa;Password=$env:MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True"
$bus = 'Endpoint=sb://127.0.0.1;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;'
foreach ($project in '.\Housing.Api', '.\Housing.EventProcessor') {
    dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $sql --project $project
    dotnet user-secrets set 'ConnectionStrings:ServiceBus' $bus --project $project
}
```

Create local identities. Authentication is limited to loopback in Development. The API takes the student ID from the authenticated identity, never from a student's request body. Do not reuse these local tokens for any other purpose.

```powershell
$identities = @(
    @{ Role = 'Student';       Id = '10000000-0000-4000-8000-000000000001'; Variable = 'HOUSING_STUDENT_TOKEN' }
    @{ Role = 'Administrator'; Id = '10000000-0000-4000-8000-000000000002'; Variable = 'HOUSING_ADMIN_TOKEN' }
    @{ Role = 'Committee';      Id = '10000000-0000-4000-8000-000000000003'; Variable = 'HOUSING_COMMITTEE_TOKEN' }
    @{ Role = 'PaymentSystem';  Id = '10000000-0000-4000-8000-000000000004'; Variable = 'HOUSING_PAYMENT_TOKEN' }
)
for ($i = 0; $i -lt $identities.Count; $i++) {
    $identity = $identities[$i]
    $token = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    [Environment]::SetEnvironmentVariable($identity.Variable, $token, 'Process')
    dotnet user-secrets set "LocalAccess:Identities:${i}:Id" $identity.Id --project .\Housing.Api
    dotnet user-secrets set "LocalAccess:Identities:${i}:Role" $identity.Role --project .\Housing.Api
    dotnet user-secrets set "LocalAccess:Identities:${i}:Token" $token --project .\Housing.Api
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project .\Housing.Data --startup-project .\Housing.Api
```

Run each command in its own terminal:

```powershell
dotnet run --project .\Housing.EventProcessor --launch-profile Allocation
dotnet run --project .\Housing.EventProcessor --launch-profile Occupancy
dotnet run --project .\Housing.Api
```

Open [the local API reference](http://127.0.0.1:5187/scalar/v1) or [the OpenAPI document](http://127.0.0.1:5187/openapi/v1.json). Run the main sequence in [Housing.http](Housing.Api/Housing.http) from an HTTP client that has the four `HOUSING_*_TOKEN` environment variables. The SQL migration creates the schema without seeding applications or residents.

## Local rules and operations

- The sample weights and inventory in [the API configuration](Housing.Api/appsettings.json) are illustrative. With the configured weights, distance earns `min(distance / cap, 1)` of its points, grade earns `grade / 10`, and lower income earns `1 - min(income / cap, 1)`. Special circumstances add their configured points. The total is rounded to two decimal places. Eligibility captures the scoring-policy version before scoring.
- Before starting allocation, finish evaluating applications and check the candidate registry endpoint. Starting freezes the delivered candidates. A genuinely late candidate is logged and dead-lettered rather than changing the ranking. Overlapping housing terms are not supported in this lab, so separate rounds cannot promise the same inventory.
- Capacity is tracked per pool. Ties are settled by earlier submission, then application ID. A student can decline their offer; the operator can expire it after its deadline. Both release the place for the next eligible candidate while the offer window is still open. Expiry is an explicit command, not a background timer.
- The protected payment endpoint simulates a trusted payment-system attestation in RON; it does not collect money. Acceptance requires a matching receipt. A bed transfer stays in the same pool, changes rooms, and requires distinct handover and release receipts. The database rechecks availability when the assignment commits.
- If qualification or finalization returns an infrastructure error while sending, retry the same command after restoring the broker. The persisted state is reused and both consumers tolerate duplicate delivery. This lab uses explicit retry, not a transactional outbox.

Use `docker compose down` to stop the local containers without deleting the database volume.

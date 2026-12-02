# Manual Schema Export Test

This test (`ManualSchemaExportTests.cs`) provides a utility to deploy all platform schemas to SQL Server containers and extract them back to update the SQL Server project.

## Purpose

The test is designed to help maintain the SQL Server database project stored under `src/Incursa.Platform.SqlServer/Database` by:
1. Deploying platform schemas to two separate SQL Server databases (Control Plane and Multi-Database)
2. Extracting the deployed schemas using SqlPackage
3. Generating two separate DACPAC files that can be applied independently

## Prerequisites

- Docker must be running (for Testcontainers to spin up SQL Server)
- The .NET SDK pinned by the repository's `global.json`
- SqlPackage tool (automatically installed as a local dotnet tool)

## How to Run

### Option 1: Run the test explicitly

The test is intentionally disabled in source with a `Skip` parameter. A test
filter selects the test but does not override xUnit's skip behavior. To run the
utility deliberately:

1. In `ManualSchemaExportTests.cs`, temporarily change the test attribute from
   `[Fact(Skip = "...")]` to `[Fact]`.
2. Restore the repository-local tools:
   ```bash
   dotnet tool restore
   ```
3. From the repository root, run only the manual export test:
   ```bash
   dotnet test tests/Incursa.Platform.SqlServer.Tests/Incursa.Platform.SqlServer.Tests.csproj --filter "FullyQualifiedName=Incursa.Platform.Tests.ManualSchemaExportTests.DeploySchemaAndExportToSqlProject"
   ```
4. Restore the checked-in `Skip` attribute before committing any generated
   schema update.

### Option 2: Run using test explorer

1. In Visual Studio, open Test Explorer
2. Find `ManualSchemaExportTests.DeploySchemaAndExportToSqlProject`
3. Temporarily remove the source `Skip` parameter as described above
4. Right-click and select "Run"
5. Restore the checked-in `Skip` attribute afterward

## What the Test Does

1. **Spins up a SQL Server container** using Testcontainers
2. **Creates two separate databases**:
   - **Control Plane Database** (`IncursaPlatform_ControlPlane`)
   - **Multi-Database Schema** (`IncursaPlatform_MultiDatabase`)
3. **Deploys Control Plane schemas** to the Control Plane database:
   - Central Metrics (infra schema)
4. **Deploys Multi-Database schemas** to the Multi-Database:
   - Outbox and Outbox work queue
   - Inbox and Inbox work queue
   - Scheduler (Jobs, JobRuns, Timers)
   - Lease and DistributedLock
   - Fanout (Policy and Cursor)
   - Metrics (local metrics, infra schema)
5. **Extracts two separate DACPAC files**:
   - Control Plane DACPAC
   - Multi-Database DACPAC

## Output

After running the test, you'll find:
- **Control Plane DACPAC**: `src/Incursa.Platform.SqlServer/Database/Incursa.Platform.ControlPlane.dacpac`
- **Multi-Database DACPAC**: `src/Incursa.Platform.SqlServer/Database/Incursa.Platform.MultiDatabase.dacpac`

These two DACPAC files can be applied separately:
- The Control Plane DACPAC is applied to the central control plane database
- The Multi-Database DACPAC is applied to each tenant/application database

## Next Steps

After running the test:

1. **Review the generated DACPAC files** to ensure they contain the expected schemas
2. **Use the DACPAC files** to:
   - Deploy the Control Plane DACPAC to the central control plane database
   - Deploy the Multi-Database DACPAC to each tenant/application database
3. **Use SQL Server Data Tools (SSDT)** in Visual Studio to:
   - Import the DACPACs into the SQL project
   - Or use Schema Compare to sync the project with the DACPACs
4. **Commit the changes** to the SQL project if they are correct

## Using SSDT to Update the SQL Project

For a more integrated experience, you can use Visual Studio with SQL Server Data Tools:

1. Open the solution in Visual Studio
2. Right-click the SQL Server Database project
3. Select "Schema Compare"
4. Set the source to your deployed database (or the generated DACPAC)
5. Set the target to the project
6. Review and apply the changes

## Troubleshooting

### Docker not running
If you get an error about Docker, make sure Docker Desktop is running.

### SqlPackage errors
If SqlPackage fails, check that the tool is installed:
```bash
dotnet tool restore
```

### Schema differences
If the extracted schema differs significantly from what you expect, verify that all schema deployment methods in `DatabaseSchemaManager.cs` are being called in the test.

## Notes

- This is a **manual utility** that is intentionally skipped in the checked-in
  source and does not run in ordinary CI or filtered test commands
- A test filter does not override xUnit's source-level `Skip` parameter
- The test is safe to run multiple times - it creates a fresh container each time
- The container is automatically cleaned up after the test completes
- This test does not modify your actual databases - it only uses a temporary Docker container

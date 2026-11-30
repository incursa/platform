using System.Diagnostics;
using System.Text.Json;
using Npgsql;

const string expectedTarget = "postgres-test";

static string Required(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Missing {name}");

var host = Required("POSTGRES_TEST_HOST");
var caFile = Path.GetFullPath(Required("POSTGRES_TEST_CA_FILE"));
var faultSsh = Required("POSTGRES_TEST_FAULT_SSH");
if (!string.Equals(Required("POSTGRES_TEST_EXPECTED_TARGET"), expectedTarget, StringComparison.Ordinal) ||
    !string.Equals(Required("POSTGRES_TEST_ENABLE_DESTRUCTIVE"), expectedTarget, StringComparison.Ordinal))
{
    throw new InvalidOperationException("Positive target and destructive-test confirmations are required.");
}

var passwords = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["postgres_test_lifecycle"] = Required("POSTGRES_TEST_LIFECYCLE_PASSWORD"),
    ["postgres_test_migrator"] = Required("POSTGRES_TEST_MIGRATOR_PASSWORD"),
    ["postgres_test_worker_a"] = Required("POSTGRES_TEST_WORKER_A_PASSWORD"),
    ["postgres_test_worker_b"] = Required("POSTGRES_TEST_WORKER_B_PASSWORD"),
};
var checks = new List<object>();

NpgsqlConnection Connect(string role, string database = "postgres_test", int port = 5432)
{
    var builder = new NpgsqlConnectionStringBuilder
    {
        Host = host,
        Port = port,
        Database = database,
        Username = role,
        Password = passwords[role],
        SslMode = SslMode.VerifyFull,
        RootCertificate = caFile,
        Timeout = 10,
        CommandTimeout = 40,
        ApplicationName = $"qualification-{role}",
        Pooling = false,
    };
    var connection = new NpgsqlConnection(builder.ConnectionString);
    connection.Open();
    return connection;
}

if (args is ["--worker-probe", var probeRole])
{
    using var connection = Connect(probeRole);
    using var command = new NpgsqlCommand("SELECT pg_backend_pid()", connection);
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        processId = Environment.ProcessId,
        databaseBackendPid = (int)(command.ExecuteScalar() ?? 0),
        role = probeRole,
    }));
    return;
}

Process StartWorkerProbe(string role)
{
    var processPath = Environment.ProcessPath ?? throw new InvalidOperationException("Current process path is unavailable.");
    var assemblyPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
    var start = new ProcessStartInfo(processPath)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    start.ArgumentList.Add(assemblyPath);
    start.ArgumentList.Add("--worker-probe");
    start.ArgumentList.Add(role);
    return Process.Start(start) ?? throw new InvalidOperationException($"Could not start independent worker {role}.");
}

void Fault(string action)
{
    var start = new ProcessStartInfo("ssh")
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    foreach (var arg in new[]
    {
        "-o", "BatchMode=yes", faultSsh, "sudo", "/usr/local/sbin/postgres-test-fault",
        "--confirm", expectedTarget, action,
    })
    {
        start.ArgumentList.Add(arg);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start ssh.");
    var standardOutput = process.StandardOutput.ReadToEndAsync();
    var standardError = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(45_000))
    {
        process.Kill(entireProcessTree: true);
        throw new TimeoutException($"Fault action {action} timed out.");
    }
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"Fault action {action} failed: {standardError.GetAwaiter().GetResult()}");
    }
    _ = standardOutput.GetAwaiter().GetResult();
}

var started = DateTimeOffset.UtcNow;
Fault("status");

using (var worker = Connect("postgres_test_worker_a"))
using (var command = new NpgsqlCommand(
    """
    SELECT current_setting('server_version'), current_database(), current_user,
           current_setting('fsync'), current_setting('full_page_writes'),
           current_setting('synchronous_commit'),
           (SELECT ssl FROM pg_stat_ssl WHERE pid = pg_backend_pid())
    """, worker))
using (var reader = command.ExecuteReader())
{
    reader.Read();
    if (!string.Equals(reader.GetString(1), "postgres_test", StringComparison.Ordinal) ||
        !string.Equals(reader.GetString(2), "postgres_test_worker_a", StringComparison.Ordinal) ||
        !string.Equals(reader.GetString(3), "on", StringComparison.Ordinal) ||
        !string.Equals(reader.GetString(4), "on", StringComparison.Ordinal) ||
        !string.Equals(reader.GetString(5), "on", StringComparison.Ordinal) ||
        !reader.GetBoolean(6))
    {
        throw new InvalidOperationException("Target identity, TLS, or durability settings did not match.");
    }
    checks.Add(new
    {
        check = "tls-and-target-identity",
        result = "passed",
        serverVersion = reader.GetString(0),
        database = reader.GetString(1),
        role = reader.GetString(2),
        tls = reader.GetBoolean(6),
        durability = new { fsync = reader.GetString(3), fullPageWrites = reader.GetString(4), synchronousCommit = reader.GetString(5) },
    });
}

var scratch = $"postgres_test_reset_{Guid.NewGuid():N}"[..32];
using (var lifecycle = Connect("postgres_test_lifecycle", "postgres"))
{
    using var create = new NpgsqlCommand($"CREATE DATABASE \"{scratch}\" OWNER postgres_test_lifecycle", lifecycle);
    create.ExecuteNonQuery();
    using var exists = new NpgsqlCommand("SELECT count(*) FROM pg_database WHERE datname = @name", lifecycle);
    exists.Parameters.AddWithValue("name", scratch);
    if ((long)(exists.ExecuteScalar() ?? 0L) != 1L)
    {
        throw new InvalidOperationException("Scratch database was not created.");
    }

    using var drop = new NpgsqlCommand($"DROP DATABASE \"{scratch}\"", lifecycle);
    drop.ExecuteNonQuery();
}
checks.Add(new { check = "dedicated-lifecycle-create-reset", result = "passed", scratchDatabase = scratch, removed = true });

using (var workerAProcess = StartWorkerProbe("postgres_test_worker_a"))
using (var workerBProcess = StartWorkerProbe("postgres_test_worker_b"))
{
    var workerAOutput = workerAProcess.StandardOutput.ReadToEndAsync();
    var workerBOutput = workerBProcess.StandardOutput.ReadToEndAsync();
    if (!workerAProcess.WaitForExit(15_000) || !workerBProcess.WaitForExit(15_000) ||
        workerAProcess.ExitCode != 0 || workerBProcess.ExitCode != 0)
    {
        throw new InvalidOperationException("An independent worker process failed to connect.");
    }

    using var workerA = JsonDocument.Parse(workerAOutput.GetAwaiter().GetResult());
    using var workerB = JsonDocument.Parse(workerBOutput.GetAwaiter().GetResult());
    var workerAProcessId = workerA.RootElement.GetProperty("processId").GetInt32();
    var workerBProcessId = workerB.RootElement.GetProperty("processId").GetInt32();
    var workerABackendPid = workerA.RootElement.GetProperty("databaseBackendPid").GetInt32();
    var workerBBackendPid = workerB.RootElement.GetProperty("databaseBackendPid").GetInt32();
    if (workerAProcessId == workerBProcessId || workerABackendPid == workerBBackendPid)
    {
        throw new InvalidOperationException("Worker process or PostgreSQL backend identities were not independent.");
    }

    checks.Add(new
    {
        check = "two-independent-worker-processes",
        result = "passed",
        workerA = new { processId = workerAProcessId, databaseBackendPid = workerABackendPid },
        workerB = new { processId = workerBProcessId, databaseBackendPid = workerBBackendPid },
    });
}

var table = $"qualification_{Guid.NewGuid():N}"[..26];
using (var migrator = Connect("postgres_test_migrator"))
{
    using var command = new NpgsqlCommand($"""
        CREATE TABLE app."{table}" (id text PRIMARY KEY, value text NOT NULL);
        CREATE TABLE IF NOT EXISTS app.restart_evidence (id text PRIMARY KEY, created_at timestamptz NOT NULL DEFAULT now());
        CREATE TABLE IF NOT EXISTS app.ambiguous_commit_evidence (id text PRIMARY KEY, created_at timestamptz NOT NULL DEFAULT now());
        """, migrator);
    command.ExecuteNonQuery();
}

using (var worker = Connect("postgres_test_worker_a"))
{
    var denied = false;
    try
    {
        using var ddl = new NpgsqlCommand("CREATE TABLE app.runtime_must_not_create (id integer)", worker);
        ddl.ExecuteNonQuery();
    }
    catch (PostgresException error) when (string.Equals(error.SqlState, PostgresErrorCodes.InsufficientPrivilege, StringComparison.Ordinal))
    {
        denied = true;
    }
    if (!denied)
    {
        throw new InvalidOperationException("Runtime DDL was not denied.");
    }

    using var insert = new NpgsqlCommand($"INSERT INTO app.\"{table}\" (id, value) VALUES ('worker-a', 'created')", worker);
    insert.ExecuteNonQuery();
}
using (var worker = Connect("postgres_test_worker_b"))
using (var select = new NpgsqlCommand($"SELECT value FROM app.\"{table}\" WHERE id = 'worker-a'", worker))
{
    if (!string.Equals((string?)select.ExecuteScalar(), "created", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("Worker B could not read Worker A's committed row.");
    }
}
checks.Add(new { check = "migrator-and-two-independent-workers", result = "passed", table = $"app.{table}", runtimeDdlDenied = true });

var crossDatabaseDenied = false;
try
{
    using var forbidden = Connect("postgres_test_worker_a", "postgres");
}
catch (NpgsqlException)
{
    crossDatabaseDenied = true;
}
if (!crossDatabaseDenied)
{
    throw new InvalidOperationException("Worker A unexpectedly connected to the maintenance database.");
}

checks.Add(new { check = "cross-database-access-denied", result = "passed", role = "postgres_test_worker_a", database = "postgres" });

var durableId = $"restart-{Guid.NewGuid():N}";
using (var worker = Connect("postgres_test_worker_a"))
using (var insert = new NpgsqlCommand("INSERT INTO app.restart_evidence (id) VALUES (@id)", worker))
{
    insert.Parameters.AddWithValue("id", durableId);
    insert.ExecuteNonQuery();
}
Fault("restart");
var retained = false;
for (var attempt = 0; attempt < 30 && !retained; attempt++)
{
    try
    {
        using var worker = Connect("postgres_test_worker_b");
        using var select = new NpgsqlCommand("SELECT count(*) FROM app.restart_evidence WHERE id = @id", worker);
        select.Parameters.AddWithValue("id", durableId);
        retained = (long)(select.ExecuteScalar() ?? 0L) == 1L;
    }
    catch (NpgsqlException)
    {
        Thread.Sleep(1000);
    }
}
if (!retained)
{
    throw new InvalidOperationException("Committed row was not recovered after restart.");
}

checks.Add(new { check = "service-restart-and-durable-recovery", result = "passed", retainedRow = durableId });

var interrupted = false;
var sleeper = Task.Run(() =>
{
    try
    {
        using var worker = Connect("postgres_test_worker_a");
        using var sleep = new NpgsqlCommand("SELECT pg_sleep(30)", worker);
        sleep.ExecuteNonQuery();
    }
    catch (NpgsqlException)
    {
        interrupted = true;
    }
});
Thread.Sleep(1000);
Fault("terminate-workers");
if (!sleeper.Wait(10_000) || !interrupted)
{
    throw new InvalidOperationException("Worker connection was not interrupted.");
}

checks.Add(new { check = "worker-connection-interruption", result = "passed", exception = "NpgsqlException" });

Fault("proxy-reset");
var operationId = $"ambiguous-{Guid.NewGuid():N}";
var uncertain = false;
using (var proxy = Connect("postgres_test_worker_a", port: 6543))
{
    using var transaction = proxy.BeginTransaction();
    using var insert = new NpgsqlCommand("INSERT INTO app.ambiguous_commit_evidence (id) VALUES (@id)", proxy);
    insert.Transaction = transaction;
    insert.Parameters.AddWithValue("id", operationId);
    insert.ExecuteNonQuery();
    Fault("ack-delay");
    var commit = Task.Run(() =>
    {
        try { transaction.Commit(); }
        catch (NpgsqlException) { uncertain = true; }
    });
    Thread.Sleep(1000);
    Fault("proxy-down");
    if (!commit.Wait(15_000) || !uncertain)
    {
        throw new InvalidOperationException("Commit acknowledgement was not interrupted.");
    }
}
Fault("proxy-reset");
using (var verifier = Connect("postgres_test_worker_b"))
using (var select = new NpgsqlCommand("SELECT count(*) FROM app.ambiguous_commit_evidence WHERE id = @id", verifier))
{
    select.Parameters.AddWithValue("id", operationId);
    if ((long)(select.ExecuteScalar() ?? 0L) != 1L)
    {
        throw new InvalidOperationException("Authoritative row was not retained after acknowledgement interruption.");
    }
}
checks.Add(new { check = "commit-acknowledgement-interruption", result = "passed", clientOutcome = "uncertain", authoritativeRowRetained = true, operationId });

Console.WriteLine(JsonSerializer.Serialize(new
{
    schemaVersion = 1,
    target = expectedTarget,
    startedAtUtc = started,
    completedAtUtc = DateTimeOffset.UtcNow,
    checks,
}, new JsonSerializerOptions { WriteIndented = true }));

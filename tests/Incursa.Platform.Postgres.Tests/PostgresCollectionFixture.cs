// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Npgsql;
using Testcontainers.PostgreSql;

namespace Incursa.Platform.Tests;

/// <summary>
/// Shared PostgreSQL container fixture for all database integration tests.
/// This reduces test execution time by reusing a single Docker container across multiple test classes.
/// Each test class gets its own database within the shared container to ensure isolation.
/// </summary>
public sealed class PostgresCollectionFixture : IAsyncLifetime
{
    private static readonly TimeSpan ServerReadyTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ProbeInterval = TimeSpan.FromSeconds(1);
    private const string ExternalConnectionStringVariable = "INCURSA_POSTGRES_TEST_ADMIN_CONNECTION_STRING";
    private const string ExternalTargetVariable = "INCURSA_POSTGRES_TEST_EXPECTED_TARGET";
    private const string ExpectedExternalTarget = "postgres-test";
    private readonly PostgreSqlContainer? postgresContainer;
    private readonly List<string> externalDatabases = [];
    private readonly bool useExternalServer;
    private string? connectionString;
    private int databaseCounter;

    public PostgresCollectionFixture()
    {
        useExternalServer = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ExternalConnectionStringVariable));
        if (!useExternalServer)
        {
            postgresContainer = new PostgreSqlBuilder("postgres:16-alpine")
                .WithReuse(true)
                .Build();
        }
    }

    /// <summary>
    /// Gets the master connection string for the PostgreSQL container.
    /// </summary>
    public string MasterConnectionString => connectionString ?? throw new InvalidOperationException("Container has not been started yet.");

    public async ValueTask InitializeAsync()
    {
        if (useExternalServer)
        {
            if (!string.Equals(
                    Environment.GetEnvironmentVariable(ExternalTargetVariable),
                    ExpectedExternalTarget,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{ExternalTargetVariable} must equal '{ExpectedExternalTarget}' before an external PostgreSQL target can be used.");
            }

            connectionString = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(ExternalConnectionStringVariable))
            {
                Pooling = false,
                Timeout = 60,
                CommandTimeout = 120,
            }.ConnectionString;
            await ValidateExternalTargetAsync(connectionString, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return;
        }

        await postgresContainer!.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        var builder = new NpgsqlConnectionStringBuilder(postgresContainer.GetConnectionString())
        {
            Pooling = false,
            Timeout = 60,
            CommandTimeout = 120,
        };
        connectionString = builder.ConnectionString;
        await WaitForServerReadyAsync(connectionString, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (useExternalServer)
        {
            if (connectionString != null)
            {
                await DropExternalDatabasesAsync(connectionString).ConfigureAwait(false);
            }

            return;
        }

        await postgresContainer!.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a new isolated database for a test class within the shared container.
    /// This ensures test isolation while sharing the same Docker container.
    /// </summary>
    /// <returns>A connection string to the newly created database.</returns>
    public async Task<string> CreateTestDatabaseAsync(string name)
    {
        if (connectionString == null)
        {
            throw new InvalidOperationException("Container has not been initialized. Ensure InitializeAsync has been called before creating databases.");
        }

        var dbNumber = Interlocked.Increment(ref databaseCounter);
        var dbName = $"test_{dbNumber}_{name}_{Guid.NewGuid():N}".ToUpperInvariant();

        var masterBuilder = new NpgsqlConnectionStringBuilder(connectionString);
        var connection = new NpgsqlConnection(masterBuilder.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
#pragma warning disable CA2100
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{dbName}\"", connection);
#pragma warning restore CA2100
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            if (useExternalServer)
            {
                externalDatabases.Add(dbName);
            }

            var dbBuilder = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Database = dbName,
                Pooling = false,
            };

            return dbBuilder.ConnectionString;
        }
    }

    private static async Task WaitForServerReadyAsync(string connectionString, CancellationToken cancellationToken)
    {
        var timeoutAt = DateTimeOffset.UtcNow.Add(ServerReadyTimeout);

        while (DateTimeOffset.UtcNow < timeoutAt)
        {
            try
            {
                var connection = new NpgsqlConnection(connectionString);
                await using (connection.ConfigureAwait(false))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }
            }
            catch (NpgsqlException)
            {
                await Task.Delay(ProbeInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                await Task.Delay(ProbeInterval, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new TimeoutException("PostgreSQL did not become available before the timeout.");
    }

    private static async Task ValidateExternalTargetAsync(string externalConnectionString, CancellationToken cancellationToken)
    {
        await WaitForServerReadyAsync(externalConnectionString, cancellationToken).ConfigureAwait(false);
        await using var connection = new NpgsqlConnection(externalConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            "SELECT current_setting('incursa.test_target', true), current_setting('server_version_num')::integer;",
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ||
            !string.Equals(reader.GetString(0), ExpectedExternalTarget, StringComparison.Ordinal) ||
            reader.GetInt32(1) < 180000)
        {
            throw new InvalidOperationException("The external PostgreSQL endpoint did not identify itself as the approved postgres-test target.");
        }
    }

    private async Task DropExternalDatabasesAsync(string externalConnectionString)
    {
        await using var connection = new NpgsqlConnection(externalConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        foreach (var databaseName in externalDatabases)
        {
#pragma warning disable CA2100
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)", connection);
#pragma warning restore CA2100
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}

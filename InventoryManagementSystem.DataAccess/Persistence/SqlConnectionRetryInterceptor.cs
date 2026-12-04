using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace InventoryManagementSystem.DataAccess.Persistence;

/// <summary>
/// Attaches Microsoft.Data.SqlClient's exponential connection-open retry provider to
/// <see cref="SqlConnection"/> instances before opening, without enabling EF Core
/// command-level or transaction-level retries.
/// </summary>
public sealed class SqlConnectionRetryInterceptor : DbConnectionInterceptor
{
    public const int DefaultNumberOfTries = 4;
    public static readonly TimeSpan DefaultDeltaTime = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DefaultMinTimeInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DefaultMaxTimeInterval = TimeSpan.FromSeconds(30);

    private readonly SqlRetryLogicBaseProvider _retryProvider;

    public SqlConnectionRetryInterceptor()
    {
        var options = new SqlRetryLogicOption
        {
            NumberOfTries = DefaultNumberOfTries,
            DeltaTime = DefaultDeltaTime,
            MinTimeInterval = DefaultMinTimeInterval,
            MaxTimeInterval = DefaultMaxTimeInterval,
            TransientErrors = null
        };

        _retryProvider = SqlConfigurableRetryFactory.CreateExponentialRetryProvider(options);
    }

    public SqlRetryLogicBaseProvider RetryProvider => _retryProvider;

    public override InterceptionResult ConnectionOpening(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
    {
        AttachRetryProvider(connection);
        return base.ConnectionOpening(connection, eventData, result);
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        AttachRetryProvider(connection);
        return base.ConnectionOpeningAsync(connection, eventData, result, cancellationToken);
    }

    private void AttachRetryProvider(DbConnection connection)
    {
        if (connection is SqlConnection sqlConnection)
        {
            // Apply only to SqlConnection.Open/OpenAsync; SqlCommand.RetryLogicProvider remains unset.
            sqlConnection.RetryLogicProvider = _retryProvider;
        }
    }
}

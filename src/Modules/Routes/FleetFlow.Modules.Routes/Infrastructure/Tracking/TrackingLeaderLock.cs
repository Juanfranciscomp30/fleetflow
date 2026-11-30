using Npgsql;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>
/// Con varias instancias de la API solo una ejecuta el simulador GPS: la que consigue un bloqueo de sesión de PostgreSQL
/// (<c>pg_try_advisory_lock</c>). El bloqueo vive en una conexión propia; si esa instancia cae, la conexión se cierra,
/// PostgreSQL lo libera y otra instancia toma el relevo en su siguiente paso. Al pararse, lo suelta a mano.
/// </summary>
public sealed class TrackingLeaderLock(NpgsqlDataSource dataSource) : IAsyncDisposable
{
    /// <summary>Clave fija del bloqueo (cualquier bigint; solo tiene que ser única en la base de datos).</summary>
    private const long LockKey = 7_007_001;

    private NpgsqlConnection? _connection;
    private bool _held;

    /// <summary>True si esta instancia es (o acaba de convertirse en) la que mueve los viajes.</summary>
    public async Task<bool> TryAcquireAsync(CancellationToken ct)
    {
        if (_held && _connection is { State: System.Data.ConnectionState.Open })
        {
            return true;
        }

        await ReleaseAsync();
        _connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", _connection);
        command.Parameters.AddWithValue("key", LockKey);
        _held = await command.ExecuteScalarAsync(ct) is true;
        if (!_held)
        {
            await ReleaseAsync();
        }

        return _held;
    }

    public async ValueTask DisposeAsync() => await ReleaseAsync();

    private async Task ReleaseAsync()
    {
        if (_connection is null)
        {
            _held = false;
            return;
        }

        try
        {
            // La conexión vuelve al pool sin cerrarse: hay que soltar el bloqueo a mano.
            if (_held && _connection.State == System.Data.ConnectionState.Open)
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", _connection);
                command.Parameters.AddWithValue("key", LockKey);
                await command.ExecuteScalarAsync();
            }
        }
        finally
        {
            _held = false;
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}

using System.Text.Json;
using Npgsql;

namespace CareConnect.Chat.Api;

public static class OutboxWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task AddAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ChatEvent chatEvent,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "INSERT INTO outbox (id, payload) VALUES (@id, CAST(@payload AS jsonb))",
            connection,
            transaction);
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("payload", JsonSerializer.Serialize(chatEvent, JsonOptions));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

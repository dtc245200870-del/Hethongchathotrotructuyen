using System.Text;
using Npgsql;
using RabbitMQ.Client;

namespace CareConnect.Chat.Api;

public sealed class OutboxPublisher(
    NpgsqlDataSource dataSource,
    RabbitSettings settings,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const string QueueName = "careconnect.events";
    private readonly ConnectionFactory _factory = new()
    {
        HostName = settings.Host,
        UserName = settings.UserName,
        Password = settings.Password,
        ClientProvidedName = "careconnect-chat-api"
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IConnection? connection = null;
        IChannel? channel = null;

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (connection?.IsOpen != true || channel?.IsOpen != true)
                    {
                        await DisposeRabbitAsync(channel, connection);
                        connection = await _factory.CreateConnectionAsync(stoppingToken);
                        channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                        await channel.QueueDeclareAsync(
                            QueueName,
                            durable: true,
                            exclusive: false,
                            autoDelete: false,
                            arguments: null,
                            cancellationToken: stoppingToken);
                    }

                    var entries = await ReadPendingAsync(stoppingToken);
                    if (entries.Count == 0)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                        continue;
                    }

                    foreach (var entry in entries)
                    {
                        var properties = new BasicProperties
                        {
                            Persistent = true,
                            ContentType = "application/json",
                            MessageId = entry.Id.ToString()
                        };
                        await channel.BasicPublishAsync(
                            exchange: string.Empty,
                            routingKey: QueueName,
                            mandatory: true,
                            basicProperties: properties,
                            body: Encoding.UTF8.GetBytes(entry.Payload),
                            cancellationToken: stoppingToken);
                        await MarkPublishedAsync(entry.Id, stoppingToken);
                        logger.LogInformation("Published outbox event {EventId}", entry.Id);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Outbox publisher failed; pending events will be retried.");
                    await DisposeRabbitAsync(channel, connection);
                    channel = null;
                    connection = null;
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
            }
        }
        finally
        {
            await DisposeRabbitAsync(channel, connection);
        }
    }

    private async Task<List<OutboxEntry>> ReadPendingAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT id, payload::text
            FROM outbox
            WHERE published_at IS NULL
            ORDER BY created_at
            LIMIT 20
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var entries = new List<OutboxEntry>();
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new OutboxEntry(reader.GetGuid(0), reader.GetString(1)));
        }

        return entries;
    }

    private async Task MarkPublishedAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "UPDATE outbox SET published_at = now() WHERE id = @id",
            connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task DisposeRabbitAsync(IChannel? channel, IConnection? connection)
    {
        if (channel is not null)
        {
            await channel.DisposeAsync();
        }

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }

    private sealed record OutboxEntry(Guid Id, string Payload);
}

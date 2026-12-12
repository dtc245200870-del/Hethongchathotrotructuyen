using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CareConnect.Realtime;

public sealed class RabbitEventConsumer(
    RabbitSettings settings,
    IHubContext<ChatHub> hubContext,
    ILogger<RabbitEventConsumer> logger) : BackgroundService
{
    private const string QueueName = "careconnect.events";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConnectionFactory _factory = new()
    {
        HostName = settings.Host,
        UserName = settings.UserName,
        Password = settings.Password,
        ClientProvidedName = "careconnect-realtime"
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeUntilDisconnectedAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "RabbitMQ consumer stopped; reconnecting.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task ConsumeUntilDisconnectedAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.BasicQosAsync(0, 1, global: false, cancellationToken: cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var chatEvent = JsonSerializer.Deserialize<ChatEvent<JsonElement>>(delivery.Body.Span, JsonOptions)
                    ?? throw new JsonException("RabbitMQ event payload was empty.");
                if (string.IsNullOrWhiteSpace(chatEvent.ConversationId) ||
                    chatEvent.Target is not ("MessageReceived" or "ConversationUpdated") ||
                    chatEvent.Data.ValueKind == JsonValueKind.Undefined)
                {
                    throw new JsonException("RabbitMQ event payload is missing required fields.");
                }

                await hubContext.Clients
                    .Group(chatEvent.ConversationId)
                    .SendAsync(chatEvent.Target, chatEvent.Data, cancellationToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
                logger.LogInformation(
                    "Broadcast {EventTarget} for conversation {ConversationId}",
                    chatEvent.Target,
                    chatEvent.ConversationId);
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "Discarding malformed RabbitMQ event.");
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Could not broadcast event; returning it to the queue.");
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);
        logger.LogInformation("Consuming durable queue {QueueName}", QueueName);

        while (!cancellationToken.IsCancellationRequested && connection.IsOpen && channel.IsOpen)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }
    }
}

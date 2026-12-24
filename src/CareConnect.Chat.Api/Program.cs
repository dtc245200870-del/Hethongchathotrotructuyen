using System.Text.Json;
using CareConnect.Chat.Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("ChatDatabase")
    ?? throw new InvalidOperationException("ConnectionStrings:ChatDatabase is required.");
var rabbitHost = builder.Configuration["RabbitMq:Host"] ?? "localhost";
var rabbitUser = builder.Configuration["RabbitMq:UserName"] ?? "guest";
var rabbitPassword = builder.Configuration["RabbitMq:Password"] ?? "guest";

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton(new RabbitSettings(rabbitHost, rabbitUser, rabbitPassword));
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();
var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
await DatabaseInitializer.InitializeAsync(dataSource, app.Lifetime.ApplicationStopping);

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.MapGet("/api/conversations", async (NpgsqlDataSource db, CancellationToken cancellationToken) =>
{
    await using var connection = await db.OpenConnectionAsync(cancellationToken);
    await using var command = new NpgsqlCommand(
        """
        SELECT id, customer_name, subject, status, assigned_agent, created_at
        FROM conversations
        ORDER BY created_at DESC
        """,
        connection);
    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
    var conversations = new List<ConversationResponse>();
    while (await reader.ReadAsync(cancellationToken))
    {
        conversations.Add(new ConversationResponse(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetFieldValue<DateTimeOffset>(5)));
    }

    return Results.Ok(conversations);
});

app.MapPost("/api/conversations", async (
    CreateConversationRequest request,
    NpgsqlDataSource db,
    CancellationToken cancellationToken) =>
{
    var subject = string.IsNullOrWhiteSpace(request.Subject) ? "Hỗ trợ mới" : request.Subject.Trim();
    if (subject.Length > 120)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["subject"] = ["Tiêu đề không được vượt quá 120 ký tự."]
        });
    }

    var conversation = new ConversationResponse(
        $"CC{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
        "An Nguyễn",
        subject,
        "Waiting",
        null,
        DateTimeOffset.UtcNow);

    await using var connection = await db.OpenConnectionAsync(cancellationToken);
    await using var command = new NpgsqlCommand(
        """
        INSERT INTO conversations (id, customer_name, subject, status, created_at)
        VALUES (@id, @customer_name, @subject, @status, @created_at)
        """,
        connection);
    command.Parameters.AddWithValue("id", conversation.Id);
    command.Parameters.AddWithValue("customer_name", conversation.CustomerName);
    command.Parameters.AddWithValue("subject", conversation.Subject);
    command.Parameters.AddWithValue("status", conversation.Status);
    command.Parameters.AddWithValue("created_at", conversation.CreatedAt);
    await command.ExecuteNonQueryAsync(cancellationToken);

    return Results.Created($"/api/conversations/{conversation.Id}", conversation);
});

app.MapGet("/api/conversations/{id}/messages", async (
    string id,
    NpgsqlDataSource db,
    CancellationToken cancellationToken) =>
{
    await using var connection = await db.OpenConnectionAsync(cancellationToken);
    await using var command = new NpgsqlCommand(
        """
        SELECT id, conversation_id, sender, text, created_at
        FROM messages
        WHERE conversation_id = @id
        ORDER BY created_at, id
        """,
        connection);
    command.Parameters.AddWithValue("id", id);
    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
    var messages = new List<MessageResponse>();
    while (await reader.ReadAsync(cancellationToken))
    {
        messages.Add(new MessageResponse(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetFieldValue<DateTimeOffset>(4)));
    }

    return Results.Ok(messages);
});

app.MapPost("/api/conversations/{id}/messages", async (
    string id,
    SendMessageRequest request,
    NpgsqlDataSource db,
    CancellationToken cancellationToken) =>
{
    var text = request.Text?.Trim();
    if (string.IsNullOrWhiteSpace(text) || text.Length > 2000)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["text"] = ["Tin nhắn phải có từ 1 đến 2000 ký tự."]
        });
    }

    await using var connection = await db.OpenConnectionAsync(cancellationToken);
    await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
    await using var statusCommand = new NpgsqlCommand(
        "SELECT status, subject FROM conversations WHERE id = @id FOR UPDATE",
        connection,
        transaction);
    statusCommand.Parameters.AddWithValue("id", id);
    await using var statusReader = await statusCommand.ExecuteReaderAsync(cancellationToken);
    if (!await statusReader.ReadAsync(cancellationToken))
    {
        return Results.NotFound(new { error = "Không tìm thấy phiên hỗ trợ." });
    }

    var status = statusReader.GetString(0);
    var subject = statusReader.GetString(1);
    await statusReader.CloseAsync();

    if (status.Equals("Closed", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Conflict(new { error = "Phiên hỗ trợ đã đóng." });
    }

    var message = new MessageResponse(
        Guid.NewGuid(),
        id,
        "customer",
        text,
        DateTimeOffset.UtcNow);
    await using var insertMessage = new NpgsqlCommand(
        """
        INSERT INTO messages (id, conversation_id, sender, text, created_at)
        VALUES (@message_id, @conversation_id, @sender, @text, @created_at)
        """,
        connection,
        transaction);
    insertMessage.Parameters.AddWithValue("message_id", message.Id);
    insertMessage.Parameters.AddWithValue("conversation_id", message.ConversationId);
    insertMessage.Parameters.AddWithValue("sender", message.Sender);
    insertMessage.Parameters.AddWithValue("text", message.Text);
    insertMessage.Parameters.AddWithValue("created_at", message.CreatedAt);
    await insertMessage.ExecuteNonQueryAsync(cancellationToken);

    var reply = new MessageResponse(
        Guid.NewGuid(),
        id,
        "agent",
        SupportResponder.CreateReply(text, subject),
        message.CreatedAt.AddTicks(1));
    await using var insertReply = new NpgsqlCommand(
        """
        INSERT INTO messages (id, conversation_id, sender, text, created_at)
        VALUES (@message_id, @conversation_id, @sender, @text, @created_at)
        """,
        connection,
        transaction);
    insertReply.Parameters.AddWithValue("message_id", reply.Id);
    insertReply.Parameters.AddWithValue("conversation_id", reply.ConversationId);
    insertReply.Parameters.AddWithValue("sender", reply.Sender);
    insertReply.Parameters.AddWithValue("text", reply.Text);
    insertReply.Parameters.AddWithValue("created_at", reply.CreatedAt);
    await insertReply.ExecuteNonQueryAsync(cancellationToken);

    await OutboxWriter.AddAsync(connection, transaction, new ChatEvent(
        "MessageReceived",
        id,
        message), cancellationToken);
    await OutboxWriter.AddAsync(connection, transaction, new ChatEvent(
        "MessageReceived",
        id,
        reply), cancellationToken);
    await transaction.CommitAsync(cancellationToken);

    return Results.Created(
        $"/api/conversations/{id}/messages/{message.Id}",
        new SendMessageResponse(message, reply));
});

app.MapPatch("/api/conversations/{id}/status", async (
    string id,
    UpdateConversationStatusRequest request,
    NpgsqlDataSource db,
    CancellationToken cancellationToken) =>
{
    if (request.Status is not ("Active" or "Waiting" or "Closed"))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["Trạng thái phải là Active, Waiting hoặc Closed."]
        });
    }

    await using var connection = await db.OpenConnectionAsync(cancellationToken);
    await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
    await using var command = new NpgsqlCommand(
        """
        UPDATE conversations
        SET status = @status,
            assigned_agent = CASE
                WHEN @status = 'Active' AND assigned_agent IS NULL
                    THEN CASE WHEN subject = 'Kỹ thuật' THEN 'Kỹ thuật viên' ELSE 'Nhân viên hỗ trợ' END
                ELSE assigned_agent
            END
        WHERE id = @id
        RETURNING id, customer_name, subject, status, assigned_agent, created_at
        """,
        connection,
        transaction);
    command.Parameters.AddWithValue("id", id);
    command.Parameters.AddWithValue("status", request.Status);
    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
    if (!await reader.ReadAsync(cancellationToken))
    {
        return Results.NotFound(new { error = "Không tìm thấy phiên hỗ trợ." });
    }

    var conversation = new ConversationResponse(
        reader.GetString(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4),
        reader.GetFieldValue<DateTimeOffset>(5));
    await reader.CloseAsync();

    await OutboxWriter.AddAsync(connection, transaction, new ChatEvent(
        "ConversationUpdated",
        id,
        conversation), cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    return Results.Ok(conversation);
});

app.Run();

namespace CareConnect.Chat.Api;

public sealed record CreateConversationRequest(string? Subject);

public sealed record SendMessageRequest(string? Text);

public sealed record UpdateConversationStatusRequest(string Status);

public sealed record ConversationResponse(
    string Id,
    string CustomerName,
    string Subject,
    string Status,
    string? AssignedAgent,
    DateTimeOffset CreatedAt);

public sealed record MessageResponse(
    Guid Id,
    string ConversationId,
    string Sender,
    string Text,
    DateTimeOffset CreatedAt);

public sealed record SendMessageResponse(MessageResponse Message, MessageResponse Reply);

public sealed record ChatEvent(string Target, string ConversationId, object Data);

public sealed record RabbitSettings(string Host, string UserName, string Password);

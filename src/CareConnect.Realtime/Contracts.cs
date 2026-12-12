using System.Text.Json;

namespace CareConnect.Realtime;

public sealed record RabbitSettings(string Host, string UserName, string Password);

public sealed record ChatEvent<T>(string Target, string ConversationId, T Data);

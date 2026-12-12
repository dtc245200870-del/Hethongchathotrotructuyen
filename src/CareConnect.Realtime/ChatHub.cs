using Microsoft.AspNetCore.SignalR;

namespace CareConnect.Realtime;

public sealed class ChatHub : Hub
{
    public Task JoinConversation(string conversationId)
    {
        if (string.IsNullOrWhiteSpace(conversationId) || conversationId.Length > 40)
        {
            throw new HubException("Mã phiên hỗ trợ không hợp lệ.");
        }

        return Groups.AddToGroupAsync(Context.ConnectionId, conversationId);
    }

    public Task LeaveConversation(string conversationId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, conversationId);
}

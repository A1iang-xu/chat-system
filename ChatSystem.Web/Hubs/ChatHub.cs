// ChatSystem.Web/Hubs/ChatHub.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Threading.Tasks;

namespace ChatSystem.Web.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly ChatDbContext _context;

        public ChatHub(ChatDbContext context)
        {
            _context = context;
        }

        // ===================================
        // 1. 单聊逻辑 (保持不变)
        // ===================================
        public async Task SendPrivateMessage(string receiverId, string content, int messageType = 0)
        {
            var senderIdStr = Context.UserIdentifier;
            if (string.IsNullOrEmpty(senderIdStr)) return;

            int senderId = int.Parse(senderIdStr);
            int recId = int.Parse(receiverId);

            var message = new Message
            {
                SenderId = senderId,
                ReceiverId = recId,
                Type = (MessageType)messageType,
                Content = content,
                SendTime = DateTime.Now
            };
            
            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            await Clients.User(receiverId).SendAsync("ReceivePrivateMessage", senderId, content, message.SendTime.ToString("MM-dd HH:mm"), messageType);
            await Clients.User(senderIdStr).SendAsync("ReceivePrivateMessage", senderId, content, message.SendTime.ToString("MM-dd HH:mm"), messageType);
        }

        // ===================================
        // 2. 群聊逻辑 (全新添加)
        // ===================================
        
        // 客户端进入群聊页面时调用此方法，将当前连接加入 SignalR 群组
        public async Task JoinGroup(string groupId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, groupId);
        }

        // 发送群消息
        public async Task SendGroupMessage(string groupId, string content, int messageType = 0)
        {
            var senderIdStr = Context.UserIdentifier;
            var senderName = Context.User!.Identity!.Name;
            if (string.IsNullOrEmpty(senderIdStr)) return;

            int senderId = int.Parse(senderIdStr);
            int gId = int.Parse(groupId);

            // 持久化群消息
            var message = new Message
            {
                SenderId = senderId,
                GroupId = gId,
                Type = (MessageType)messageType,
                Content = content,
                SendTime = DateTime.Now
            };
            
            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            // 向该 SignalR 群组内的所有在线客户端广播消息
            await Clients.Group(groupId).SendAsync("ReceiveGroupMessage", senderId, senderName, content, message.SendTime.ToString("MM-dd HH:mm"), messageType);
        }
    }
}
using Microsoft.AspNetCore.SignalR;
using System;
using System.Threading.Tasks;
using WebQuanAo.Data;
using WebQuanAo.Models;

namespace WebQuanAo.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ApplicationDbContext _context;

        public ChatHub(ApplicationDbContext context)
        {
            _context = context;
        }

        // Customer joins their own group (SessionId)
        public async Task JoinSessionGroup(string sessionId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
        }

        // Admin joins the global admin group
        public async Task JoinAdminGroup()
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
        }

        // Customer sends message to Admin
        public async Task SendMessageToAdmin(string sessionId, string senderName, string messageContent)
        {
            var timestamp = DateTime.Now;

            // Save message to database
            var message = new ChatMessage
            {
                SessionId = sessionId,
                SenderName = senderName,
                MessageContent = messageContent,
                Timestamp = timestamp,
                IsFromAdmin = false,
                IsBotReply = false,
                IsWaitingForAgent = true
            };

            _context.ChatMessages.Add(message);
            await _context.SaveChangesAsync();

            // Broadcast message to all connected Admins in real-time
            await Clients.Group("Admins").SendAsync("ReceiveCustomerMessage", sessionId, senderName, messageContent, timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        }

        // Admin sends message to Customer
        public async Task SendMessageToCustomer(string sessionId, string adminName, string messageContent)
        {
            var timestamp = DateTime.Now;

            // Save message to database
            var message = new ChatMessage
            {
                SessionId = sessionId,
                SenderName = adminName,
                MessageContent = messageContent,
                Timestamp = timestamp,
                IsFromAdmin = true,
                IsBotReply = false,
                IsWaitingForAgent = true
            };

            _context.ChatMessages.Add(message);
            await _context.SaveChangesAsync();

            // Send message to the specific customer in real-time
            await Clients.Group(sessionId).SendAsync("ReceiveAdminMessage", adminName, messageContent, timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        }

        // Notify Admins about a new or escalated session
        public async Task NotifyAdminOfNewSession(string sessionId, string senderName, string lastMessage)
        {
            var timestamp = DateTime.Now;
            // Broadcast to all admins so they update their session list in real-time
            await Clients.Group("Admins").SendAsync("ReceiveCustomerMessage", sessionId, senderName, lastMessage, timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
        }
    }
}

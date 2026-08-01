using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebQuanAo.Models
{
    public class ChatMessage
    {
        [Key]
        public int MessageId { get; set; }

        [Required]
        [StringLength(100)]
        public string SessionId { get; set; } = string.Empty;

        public int? SenderId { get; set; }
        
        [ForeignKey("SenderId")]
        public User? Sender { get; set; }

        [StringLength(150)]
        public string? SenderName { get; set; }

        public int? ReceiverId { get; set; }
        
        [ForeignKey("ReceiverId")]
        public User? Receiver { get; set; }

        [Required]
        public string MessageContent { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; } = DateTime.Now;

        public bool IsFromAdmin { get; set; }

        public bool IsBotReply { get; set; }
        
        public bool IsWaitingForAgent { get; set; }
    }
}

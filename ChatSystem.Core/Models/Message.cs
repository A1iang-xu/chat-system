// ChatSystem.Core/Models/Message.cs
using ChatSystem.Core.Enums;
using System;
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Core.Models
{
    public class Message
    {
        [Key]
        public int Id { get; set; }

        public int SenderId { get; set; }
        public int? ReceiverId { get; set; } // 单聊接收者ID (群聊时为空)
        public int? GroupId { get; set; }    // 群聊ID (单聊时为空)

        public MessageType Type { get; set; } = MessageType.Text;
        
        [Required]
        public string Content { get; set; } = null!;
        
        public DateTime SendTime { get; set; } = DateTime.Now;
    }
}
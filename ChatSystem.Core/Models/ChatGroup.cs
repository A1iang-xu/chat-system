// ChatSystem.Core/Models/ChatGroup.cs
using System;
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Core.Models
{
    public class ChatGroup
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string GroupName { get; set; } = null!;

        public int CreatorId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
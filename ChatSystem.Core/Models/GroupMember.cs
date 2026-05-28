// ChatSystem.Core/Models/GroupMember.cs
using System;
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Core.Models
{
    public class GroupMember
    {
        [Key]
        public int Id { get; set; }

        public int GroupId { get; set; }
        public int UserId { get; set; }
        public DateTime JoinedAt { get; set; } = DateTime.Now;
    }
}
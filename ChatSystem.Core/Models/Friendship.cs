// ChatSystem.Core/Models/Friendship.cs
using ChatSystem.Core.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ChatSystem.Core.Models
{
    public class Friendship
    {
        [Key]
        public int Id { get; set; }

        public int UserAId { get; set; }
        [ForeignKey("UserAId")]
        public User UserA { get; set; } = null!;

        public int UserBId { get; set; }
        [ForeignKey("UserBId")]
        public User UserB { get; set; } = null!;

        public FriendshipStatus Status { get; set; } = FriendshipStatus.Pending;
    }
}
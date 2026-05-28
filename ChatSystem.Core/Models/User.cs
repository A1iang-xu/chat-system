// ChatSystem.Core/Models/User.cs
using ChatSystem.Core.Enums;
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Core.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        [MaxLength(50)]
        public string Username { get; set; } = null!;

        [Required]
        public string Password { get; set; } = null!;
        
        public UserRole Role { get; set; } = UserRole.NormalUser;
        public UserStatus Status { get; set; } = UserStatus.Pending;
    }
}
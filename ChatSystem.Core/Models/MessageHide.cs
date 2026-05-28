// ChatSystem.Core/Models/MessageHide.cs
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Core.Models
{
    /// <summary>
    /// 记录普通用户"删除"消息的操作——实际为软删除，仅对操作者不可见。
    /// 管理员删除消息时物理删除整条 Message 记录。
    /// </summary>
    public class MessageHide
    {
        [Key]
        public int Id { get; set; }

        public int MessageId { get; set; }

        public int UserId { get; set; }
    }
}

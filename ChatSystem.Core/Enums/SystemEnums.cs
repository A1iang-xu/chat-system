// ChatSystem.Core/Enums/SystemEnums.cs
namespace ChatSystem.Core.Enums
{
    public enum UserRole
    {
        Admin,      // 管理员
        NormalUser  // 一般用户
    }

    public enum UserStatus
    {
        Pending,    // 待审核
        Normal,     // 正常
        Banned      // 被封禁
    }

    public enum FriendshipStatus
    {
        Pending,    // 申请中
        Accepted    // 已同意
    }

    public enum MessageType
    {
        Text,       // 文本消息
        File        // 文件消息
    }
}
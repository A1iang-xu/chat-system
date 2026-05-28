// ChatSystem.Web/Models/Group/CreateGroupViewModel.cs
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Web.Models.Group
{
    public class CreateGroupViewModel
    {
        [Required(ErrorMessage = "请输入群组名称")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "群组名称长度必须在2到50个字符之间")]
        [Display(Name = "群组名称")]
        public string GroupName { get; set; } = null!;

        // 存储用户在前端勾选的好友ID列表
        public List<int> SelectedFriendIds { get; set; } = new List<int>();
    }
}
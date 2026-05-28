// ChatSystem.Web/Models/Account/RegisterViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Web.Models.Account
{
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "请输入用户名")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "用户名长度必须在3到50个字符之间")]
        [Display(Name = "用户名")]
        public string Username { get; set; } = null!;

        [Required(ErrorMessage = "请输入密码")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "密码长度至少为6个字符")]
        [Display(Name = "密码")]
        public string Password { get; set; } = null!;

        [DataType(DataType.Password)]
        [Display(Name = "确认密码")]
        [Compare("Password", ErrorMessage = "两次输入的密码不一致")]
        public string ConfirmPassword { get; set; } = null!;
    }
}
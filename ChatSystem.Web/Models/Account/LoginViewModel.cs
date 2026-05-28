// ChatSystem.Web/Models/Account/LoginViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace ChatSystem.Web.Models.Account
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "请输入用户名")]
        [Display(Name = "用户名")]
        public string Username { get; set; } = null!;

        [Required(ErrorMessage = "请输入密码")]
        [DataType(DataType.Password)]
        [Display(Name = "密码")]
        public string Password { get; set; } = null!;
    }
}
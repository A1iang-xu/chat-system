// ChatSystem.Web/Controllers/AccountController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using ChatSystem.Web.Models.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChatSystem.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly ChatDbContext _context;

        public AccountController(ChatDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // 注册功能模块
        // ==========================================
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userExists = await _context.Users.AnyAsync(u => u.Username == model.Username);
                if (userExists)
                {
                    ModelState.AddModelError("Username", "该用户名已被注册。");
                    return View(model);
                }

                var user = new User
                {
                    Username = model.Username,
                    Password = model.Password, 
                    Role = UserRole.NormalUser,
                    Status = UserStatus.Pending
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "注册申请已提交，请等待管理员审核。";
                return RedirectToAction("Login");
            }
            return View(model);
        }

        // ==========================================
        // 登录与登出功能模块
        // ==========================================
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                // 如果已登录，根据角色自动路由
                if (User.IsInRole("Admin")) return RedirectToAction("Index", "Admin");
                return RedirectToAction("Index", "Home");
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == model.Username && u.Password == model.Password);

                if (user == null)
                {
                    ModelState.AddModelError(string.Empty, "用户名或密码错误。");
                    return View(model);
                }

                if (user.Status == UserStatus.Pending)
                {
                    ModelState.AddModelError(string.Empty, "您的账号正在等待管理员审核，暂时无法登录。");
                    return View(model);
                }

                if (user.Status == UserStatus.Banned)
                {
                    ModelState.AddModelError(string.Empty, "您的账号已被管理员封禁，请联系客服。");
                    return View(model);
                }

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(ClaimTypes.Role, user.Role.ToString())
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

                // 【核心修改】登录成功后，根据角色区分跳转路径
                if (user.Role == UserRole.Admin)
                {
                    return RedirectToAction("Index", "Admin"); // 管理员跳转到审核大厅
                }

                return RedirectToAction("Index", "Home"); // 一般用户跳转到首页
            }

            return View(model);
        }

        // ==========================================
        // 桌面端 API：登录（无需防伪令牌，返回 JSON）
        // ==========================================
        [HttpPost]
        public async Task<IActionResult> ApiLogin([FromBody] LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "请求参数无效" });
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == model.Username && u.Password == model.Password);

            if (user == null)
            {
                return Ok(new { success = false, message = "用户名或密码错误。" });
            }

            if (user.Status == UserStatus.Pending)
            {
                return Ok(new { success = false, message = "您的账号正在等待管理员审核，暂时无法登录。" });
            }

            if (user.Status == UserStatus.Banned)
            {
                return Ok(new { success = false, message = "您的账号已被管理员封禁，请联系客服。" });
            }

            if (user.Role != UserRole.NormalUser)
            {
                return Ok(new { success = false, message = "该账号无权限登录桌面端。" });
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

            return Ok(new
            {
                success = true,
                userId = user.Id,
                username = user.Username,
                role = user.Role.ToString()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }
    }
}
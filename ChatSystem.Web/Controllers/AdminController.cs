// ChatSystem.Web/Controllers/AdminController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace ChatSystem.Web.Controllers
{
    [Authorize(Roles = "Admin")] // 强制验证管理员权限
    public class AdminController : Controller
    {
        private readonly ChatDbContext _context;

        public AdminController(ChatDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // 1. 注册审核模块 (原有功能)
        // ==========================================
        public async Task<IActionResult> Index()
        {
            var pendingUsers = await _context.Users
                .Where(u => u.Role == UserRole.NormalUser && u.Status == UserStatus.Pending)
                .ToListAsync();
            return View(pendingUsers);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null && user.Status == UserStatus.Pending)
            {
                user.Status = UserStatus.Normal;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"用户 {user.Username} 已通过审核。";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null && user.Status == UserStatus.Pending)
            {
                _context.Users.Remove(user);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"用户 {user.Username} 的注册申请已被拒绝并删除。";
            }
            return RedirectToAction(nameof(Index));
        }

        // ==========================================
        // 2. 账号管理模块 (禁止/解禁用户) - 新增
        // ==========================================
        public async Task<IActionResult> UserManagement()
        {
            // 列出所有已经通过审核的一般用户（状态为正常或被封禁）
            var users = await _context.Users
                .Where(u => u.Role == UserRole.NormalUser && u.Status != UserStatus.Pending)
                .ToListAsync();
            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleBanStatus(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null && user.Role == UserRole.NormalUser)
            {
                if (user.Status == UserStatus.Normal)
                {
                    user.Status = UserStatus.Banned;
                    TempData["SuccessMessage"] = $"已封禁用户：{user.Username}。";
                }
                else if (user.Status == UserStatus.Banned)
                {
                    user.Status = UserStatus.Normal;
                    TempData["SuccessMessage"] = $"已解禁用户：{user.Username}。";
                }
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(UserManagement));
        }

        // ==========================================
        // 3. 全局交流信息管理模块 (查询及删除) - 新增
        // ==========================================
        public async Task<IActionResult> GlobalHistory(string keyword)
        {
            var query = _context.Messages.AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(m => m.Content.Contains(keyword));
            }

            var messages = await query.OrderByDescending(m => m.SendTime).ToListAsync();

            // 字典映射
            var userIds = messages.Select(m => m.SenderId)
                .Union(messages.Where(m => m.ReceiverId.HasValue).Select(m => m.ReceiverId!.Value))
                .Distinct().ToList();
            var userDict = await _context.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Username);

            var groupIds = messages.Where(m => m.GroupId.HasValue).Select(m => m.GroupId!.Value).Distinct().ToList();
            var groupDict = await _context.ChatGroups.Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.GroupName);

            ViewBag.UserDict = userDict;
            ViewBag.GroupDict = groupDict;
            ViewBag.Keyword = keyword;

            return View(messages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMessage(int id)
        {
            var message = await _context.Messages.FindAsync(id);
            if (message != null)
            {
                // 管理员硬删除：先清除关联的隐藏记录，再物理删除消息
                var hides = await _context.MessageHides.Where(h => h.MessageId == id).ToListAsync();
                _context.MessageHides.RemoveRange(hides);
                _context.Messages.Remove(message);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "成功强制删除一条违规消息记录。";
            }
            return RedirectToAction(nameof(GlobalHistory));
        }
    }
}
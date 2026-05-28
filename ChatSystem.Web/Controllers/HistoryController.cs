// ChatSystem.Web/Controllers/HistoryController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ChatSystem.Web.Controllers
{
    [Authorize(Roles = "NormalUser")]
    public class HistoryController : Controller
    {
        private readonly ChatDbContext _context;

        public HistoryController(ChatDbContext context)
        {
            _context = context;
        }

        private int GetCurrentUserId()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        }

        // 获取当前用户已隐藏的消息 ID 集合
        private IQueryable<int> HiddenMessageIds(int userId)
        {
            return _context.MessageHides.Where(h => h.UserId == userId).Select(h => h.MessageId);
        }

        // GET: /History/Index
        public async Task<IActionResult> Index(string keyword)
        {
            var currentUserId = GetCurrentUserId();

            var myGroupIds = await _context.GroupMembers
                .Where(gm => gm.UserId == currentUserId)
                .Select(gm => gm.GroupId)
                .ToListAsync();

            var hiddenIds = HiddenMessageIds(currentUserId);

            var query = _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => m.SenderId == currentUserId ||
                            m.ReceiverId == currentUserId ||
                            (m.GroupId.HasValue && myGroupIds.Contains(m.GroupId.Value)));

            if (!string.IsNullOrWhiteSpace(keyword))
                query = query.Where(m => m.Content.Contains(keyword));

            var messages = await query.OrderByDescending(m => m.SendTime).ToListAsync();

            var userIds = messages.Select(m => m.SenderId)
                .Union(messages.Where(m => m.ReceiverId.HasValue).Select(m => m.ReceiverId!.Value))
                .Distinct().ToList();
            var userDict = await _context.Users.Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username);
            var groupDict = await _context.ChatGroups.Where(g => myGroupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id, g => g.GroupName);

            ViewBag.UserDict = userDict;
            ViewBag.GroupDict = groupDict;
            ViewBag.Keyword = keyword;
            ViewBag.CurrentUserId = currentUserId;

            return View(messages);
        }

        // ==========================================
        // 桌面端 API
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> ApiHistory(string? keyword)
        {
            var currentUserId = GetCurrentUserId();

            var myGroupIds = await _context.GroupMembers
                .Where(gm => gm.UserId == currentUserId)
                .Select(gm => gm.GroupId)
                .ToListAsync();

            var hiddenIds = HiddenMessageIds(currentUserId);

            var query = _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => m.SenderId == currentUserId ||
                            m.ReceiverId == currentUserId ||
                            (m.GroupId.HasValue && myGroupIds.Contains(m.GroupId.Value)));

            if (!string.IsNullOrWhiteSpace(keyword))
                query = query.Where(m => m.Content.Contains(keyword));

            var messages = await query.OrderByDescending(m => m.SendTime)
                .Select(m => new
                {
                    m.Id,
                    m.SenderId,
                    m.ReceiverId,
                    m.GroupId,
                    m.Content,
                    SendTime = m.SendTime.ToString("yyyy-MM-dd HH:mm"),
                    m.Type
                })
                .ToListAsync();

            var userIds = messages.Select(m => m.SenderId)
                .Union(messages.Where(m => m.ReceiverId.HasValue).Select(m => m.ReceiverId!.Value))
                .Distinct().ToList();
            var userDict = await _context.Users.Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username);
            var groupDict = await _context.ChatGroups
                .Where(g => myGroupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id, g => g.GroupName);

            return Ok(new { currentUserId, messages, userDict, groupDict });
        }

        [HttpPost]
        public async Task<IActionResult> ApiDeleteMessage([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            int id = body.GetProperty("id").GetInt32();

            var message = await _context.Messages.FindAsync(id);
            if (message != null && (message.SenderId == currentUserId || message.ReceiverId == currentUserId))
            {
                // 普通用户软删除：仅对当前用户隐藏
                if (!await _context.MessageHides.AnyAsync(h => h.MessageId == id && h.UserId == currentUserId))
                {
                    _context.MessageHides.Add(new MessageHide { MessageId = id, UserId = currentUserId });
                    await _context.SaveChangesAsync();
                }
                return Ok(new { success = true, message = "已删除（仅对您不可见）。" });
            }

            return Ok(new { success = false, message = "无法删除此消息。" });
        }

        // POST: /History/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var currentUserId = GetCurrentUserId();
            var message = await _context.Messages.FindAsync(id);

            if (message != null)
            {
                if (message.SenderId == currentUserId || message.ReceiverId == currentUserId)
                {
                    if (!await _context.MessageHides.AnyAsync(h => h.MessageId == id && h.UserId == currentUserId))
                    {
                        _context.MessageHides.Add(new MessageHide { MessageId = id, UserId = currentUserId });
                        await _context.SaveChangesAsync();
                    }
                    TempData["SuccessMessage"] = "已删除（仅对您不可见）。";
                }
                else
                {
                    TempData["ErrorMessage"] = "您没有权限删除此消息。";
                }
            }

            return RedirectToAction(nameof(Index));
        }
    }
}

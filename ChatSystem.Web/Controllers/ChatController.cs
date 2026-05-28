// ChatSystem.Web/Controllers/ChatController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using System.IO;
using System;
using System.Collections.Generic;

namespace ChatSystem.Web.Controllers
{
    [Authorize(Roles = "NormalUser")]
    public class ChatController : Controller
    {
        private readonly ChatDbContext _context;
        private readonly IWebHostEnvironment _env;

        public ChatController(ChatDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        private int GetCurrentUserId()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        }

        private IQueryable<int> HiddenMessageIds(int userId)
        {
            return _context.MessageHides.Where(h => h.UserId == userId).Select(h => h.MessageId);
        }

        // GET: /Chat/PrivateChat?targetId={id}
        public async Task<IActionResult> PrivateChat(int targetId)
        {
            var currentUserId = GetCurrentUserId();

            var targetUser = await _context.Users.FindAsync(targetId);
            if (targetUser == null) return NotFound();

            var isFriend = await _context.Friendships.AnyAsync(f =>
                ((f.UserAId == currentUserId && f.UserBId == targetId) ||
                 (f.UserAId == targetId && f.UserBId == currentUserId)) &&
                f.Status == FriendshipStatus.Accepted);

            if (!isFriend)
            {
                TempData["ErrorMessage"] = "您只能与已添加的好友进行聊天。";
                return RedirectToAction("Index", "Friend");
            }

            var hiddenIds = HiddenMessageIds(currentUserId);

            var messages = await _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => (m.SenderId == currentUserId && m.ReceiverId == targetId) ||
                            (m.SenderId == targetId && m.ReceiverId == currentUserId))
                .OrderBy(m => m.SendTime)
                .ToListAsync();

            ViewBag.CurrentUserId = currentUserId;
            ViewBag.TargetUser = targetUser;

            return View(messages);
        }

        // ==========================================
        // 桌面端 API：获取私聊历史
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> ApiHistory(int targetId)
        {
            var currentUserId = GetCurrentUserId();
            var hiddenIds = HiddenMessageIds(currentUserId);

            var messages = await _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => (m.SenderId == currentUserId && m.ReceiverId == targetId) ||
                            (m.SenderId == targetId && m.ReceiverId == currentUserId))
                .OrderBy(m => m.SendTime)
                .Select(m => new
                {
                    m.Id,
                    m.SenderId,
                    m.Content,
                    SendTime = m.SendTime.ToString("MM-dd HH:mm"),
                    m.Type
                })
                .ToListAsync();

            return Ok(new { currentUserId, messages });
        }

        // ==========================================
        // 桌面端 API：获取群聊历史
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> ApiGroupHistory(int groupId)
        {
            var currentUserId = GetCurrentUserId();

            var isMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isMember)
                return Ok(new { success = false, message = "您不是该群组的成员。" });

            var hiddenIds = HiddenMessageIds(currentUserId);

            var messages = await _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => m.GroupId == groupId)
                .OrderBy(m => m.SendTime)
                .Select(m => new
                {
                    m.Id,
                    m.SenderId,
                    m.Content,
                    SendTime = m.SendTime.ToString("MM-dd HH:mm"),
                    m.Type
                })
                .ToListAsync();

            var senderIds = messages.Select(m => m.SenderId).Distinct().ToList();
            var userDict = await _context.Users
                .Where(u => senderIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username);

            return Ok(new { currentUserId, messages, userDict });
        }

        // POST: /Chat/UploadFile
        [HttpPost]
        public async Task<IActionResult> UploadFile(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("没有接收到文件");

            string uploadsFolder = Path.Combine(_env.WebRootPath, "uploads");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            string uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
            string filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }

            return Ok(new { url = "/uploads/" + uniqueFileName });
        }

        // GET: /Chat/GroupChat?groupId={id}
        public async Task<IActionResult> GroupChat(int groupId)
        {
            var currentUserId = GetCurrentUserId();

            var group = await _context.ChatGroups.FindAsync(groupId);
            if (group == null) return NotFound();

            var isMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isMember)
            {
                TempData["ErrorMessage"] = "您不是该群组的成员。";
                return RedirectToAction("Index", "Group");
            }

            var hiddenIds = HiddenMessageIds(currentUserId);

            var messages = await _context.Messages
                .Where(m => !hiddenIds.Contains(m.Id))
                .Where(m => m.GroupId == groupId)
                .OrderBy(m => m.SendTime)
                .ToListAsync();

            var senderIds = messages.Select(m => m.SenderId).Distinct().ToList();
            var userDict = await _context.Users
                .Where(u => senderIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username);

            ViewBag.CurrentUserId = currentUserId;
            ViewBag.Group = group;
            ViewBag.UserDict = userDict;

            return View(messages);
        }
    }
}

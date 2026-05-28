// ChatSystem.Web/Controllers/FriendController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace ChatSystem.Web.Controllers
{
    [Authorize(Roles = "NormalUser")]
    public class FriendController : Controller
    {
        private readonly ChatDbContext _context;

        public FriendController(ChatDbContext context)
        {
            _context = context;
        }

        private int GetCurrentUserId()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        }

        // ==========================================
        // 好友列表与搜索模块
        // ==========================================

        // GET: /Friend/Index
        public async Task<IActionResult> Index()
        {
            var currentUserId = GetCurrentUserId();
            ViewBag.CurrentUserId = currentUserId;

            // 查询所有状态为“已同意”的好友关系
            var friends = await _context.Friendships
                .Include(f => f.UserA)
                .Include(f => f.UserB)
                .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) && f.Status == FriendshipStatus.Accepted)
                .ToListAsync();

            // 顺便查询一下有多少条未处理的好友申请，用于页面提示
            var pendingCount = await _context.Friendships
                .CountAsync(f => f.UserBId == currentUserId && f.Status == FriendshipStatus.Pending);
            ViewBag.PendingCount = pendingCount;

            return View(friends);
        }

        // GET: /Friend/Search
        [HttpGet]
        public IActionResult Search(string keyword)
        {
            var currentUserId = GetCurrentUserId();
            
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return View(new List<User>());
            }

            var users = _context.Users
                .Where(u => u.Id != currentUserId 
                         && u.Role == UserRole.NormalUser 
                         && u.Status == UserStatus.Normal 
                         && u.Username.Contains(keyword))
                .ToList();

            ViewBag.Keyword = keyword;
            return View(users);
        }

        // POST: /Friend/AddFriend
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddFriend(int targetUserId)
        {
            var currentUserId = GetCurrentUserId();

            var existing = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    (f.UserAId == currentUserId && f.UserBId == targetUserId) ||
                    (f.UserAId == targetUserId && f.UserBId == currentUserId));

            if (existing != null)
            {
                if (existing.Status == FriendshipStatus.Accepted)
                    TempData["ErrorMessage"] = "你们已经是好友了。";
                else
                    TempData["ErrorMessage"] = "已经存在相关的待处理好友申请。";
                
                return RedirectToAction(nameof(Search));
            }

            var friendship = new Friendship
            {
                UserAId = currentUserId, // UserA 是发起方
                UserBId = targetUserId,  // UserB 是接收方
                Status = FriendshipStatus.Pending
            };

            _context.Friendships.Add(friendship);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "好友申请已发送，请等待对方同意！";
            return RedirectToAction(nameof(Search));
        }

        // ==========================================
        // 处理好友申请模块 (同意/拒绝)
        // ==========================================

        // GET: /Friend/PendingRequests
        public async Task<IActionResult> PendingRequests()
        {
            var currentUserId = GetCurrentUserId();

            var pendingRequests = await _context.Friendships
                .Include(f => f.UserA) 
                .Where(f => f.UserBId == currentUserId && f.Status == FriendshipStatus.Pending)
                .ToListAsync();

            return View(pendingRequests);
        }

        // POST: /Friend/Accept
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Accept(int requestId)
        {
            var currentUserId = GetCurrentUserId();
            var request = await _context.Friendships.FindAsync(requestId);

            if (request != null && request.UserBId == currentUserId && request.Status == FriendshipStatus.Pending)
            {
                request.Status = FriendshipStatus.Accepted;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "已成功添加好友！";
            }
            
            return RedirectToAction(nameof(PendingRequests));
        }

        // POST: /Friend/Reject
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int requestId)
        {
            var currentUserId = GetCurrentUserId();
            var request = await _context.Friendships.FindAsync(requestId);

            if (request != null && request.UserBId == currentUserId && request.Status == FriendshipStatus.Pending)
            {
                _context.Friendships.Remove(request);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "已拒绝该好友申请。";
            }
            
            return RedirectToAction(nameof(PendingRequests));
        }

        // ==========================================
        // 桌面端 API：获取好友列表（返回 JSON）
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> ApiFriends()
        {
            var currentUserId = GetCurrentUserId();

            var friendIds = await _context.Friendships
                .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) && f.Status == FriendshipStatus.Accepted)
                .Select(f => f.UserAId == currentUserId ? f.UserBId : f.UserAId)
                .ToListAsync();

            var friends = await _context.Users
                .Where(u => friendIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Username })
                .ToListAsync();

            return Ok(friends);
        }

        // ==========================================
        // 桌面端 API
        // ==========================================

        [HttpGet]
        public IActionResult ApiSearch(string keyword)
        {
            var currentUserId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(keyword))
                return Ok(new List<object>());

            var users = _context.Users
                .Where(u => u.Id != currentUserId
                         && u.Role == UserRole.NormalUser
                         && u.Status == UserStatus.Normal
                         && u.Username.Contains(keyword))
                .Select(u => new { u.Id, u.Username })
                .ToList();

            return Ok(users);
        }

        [HttpPost]
        public async Task<IActionResult> ApiAddFriend([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            int targetUserId = body.GetProperty("targetUserId").GetInt32();

            var existing = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    (f.UserAId == currentUserId && f.UserBId == targetUserId) ||
                    (f.UserAId == targetUserId && f.UserBId == currentUserId));

            if (existing != null)
            {
                return Ok(new { success = false, message = existing.Status == FriendshipStatus.Accepted ? "你们已经是好友了。" : "已经存在待处理的好友申请。" });
            }

            _context.Friendships.Add(new Friendship
            {
                UserAId = currentUserId,
                UserBId = targetUserId,
                Status = FriendshipStatus.Pending
            });
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "好友申请已发送！" });
        }

        [HttpGet]
        public async Task<IActionResult> ApiPendingRequests()
        {
            var currentUserId = GetCurrentUserId();

            var requests = await _context.Friendships
                .Include(f => f.UserA)
                .Where(f => f.UserBId == currentUserId && f.Status == FriendshipStatus.Pending)
                .Select(f => new { f.Id, SenderId = f.UserAId, SenderName = f.UserA.Username })
                .ToListAsync();

            return Ok(requests);
        }

        [HttpPost]
        public async Task<IActionResult> ApiAccept([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            int requestId = body.GetProperty("requestId").GetInt32();

            var request = await _context.Friendships.FindAsync(requestId);
            if (request != null && request.UserBId == currentUserId && request.Status == FriendshipStatus.Pending)
            {
                request.Status = FriendshipStatus.Accepted;
                await _context.SaveChangesAsync();
                return Ok(new { success = true, message = "已同意好友申请！" });
            }

            return Ok(new { success = false, message = "操作失败。" });
        }

        [HttpPost]
        public async Task<IActionResult> ApiReject([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            int requestId = body.GetProperty("requestId").GetInt32();

            var request = await _context.Friendships.FindAsync(requestId);
            if (request != null && request.UserBId == currentUserId && request.Status == FriendshipStatus.Pending)
            {
                _context.Friendships.Remove(request);
                await _context.SaveChangesAsync();
                return Ok(new { success = true, message = "已拒绝好友申请。" });
            }

            return Ok(new { success = false, message = "操作失败。" });
        }

        [HttpPost]
        public async Task<IActionResult> ApiRemoveFriend([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            int friendId = body.GetProperty("friendId").GetInt32();

            var friendship = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    ((f.UserAId == currentUserId && f.UserBId == friendId) ||
                     (f.UserAId == friendId && f.UserBId == currentUserId)) &&
                    f.Status == FriendshipStatus.Accepted);

            if (friendship != null)
            {
                _context.Friendships.Remove(friendship);
                await _context.SaveChangesAsync();
                return Ok(new { success = true, message = "已删除好友。" });
            }

            return Ok(new { success = false, message = "未找到好友记录。" });
        }

        // ==========================================
        // 删除好友模块
        // ==========================================

        // POST: /Friend/RemoveFriend
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFriend(int friendId)
        {
            var currentUserId = GetCurrentUserId();

            // 查找双方已同意的好友关系记录
            var friendship = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    ((f.UserAId == currentUserId && f.UserBId == friendId) ||
                     (f.UserAId == friendId && f.UserBId == currentUserId)) &&
                    f.Status == FriendshipStatus.Accepted);

            if (friendship != null)
            {
                // 删除记录即可解除双向关系
                _context.Friendships.Remove(friendship);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "已成功删除该好友。";
            }
            else
            {
                TempData["ErrorMessage"] = "删除失败，未找到好友记录。";
            }
            
            return RedirectToAction(nameof(Index));
        }
    }
}
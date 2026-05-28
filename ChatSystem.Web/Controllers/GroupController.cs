// ChatSystem.Web/Controllers/GroupController.cs
using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using ChatSystem.Web.Models.Group;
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
    public class GroupController : Controller
    {
        private readonly ChatDbContext _context;

        public GroupController(ChatDbContext context)
        {
            _context = context;
        }

        private int GetCurrentUserId()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        }

        // GET: /Group/Index
        // 显示我加入的群组列表
        public async Task<IActionResult> Index()
        {
            var currentUserId = GetCurrentUserId();

            // 查找当前用户参与的所有群组
            var myGroups = await _context.GroupMembers
                .Where(gm => gm.UserId == currentUserId)
                .Join(_context.ChatGroups, gm => gm.GroupId, g => g.Id, (gm, g) => g)
                .ToListAsync();

            return View(myGroups);
        }

        // GET: /Group/Create
        // 显示创建群组页面，并加载好友列表供邀请
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var currentUserId = GetCurrentUserId();

            // 获取我的所有已同意好友
            var friends = await _context.Friendships
                .Include(f => f.UserA)
                .Include(f => f.UserB)
                .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) && f.Status == FriendshipStatus.Accepted)
                .ToListAsync();

            // 提取好友的User对象
            var friendUsers = friends.Select(f => f.UserAId == currentUserId ? f.UserB : f.UserA).ToList();
            
            ViewBag.Friends = friendUsers;
            return View(new CreateGroupViewModel());
        }

        // POST: /Group/Create
        // 处理建群请求
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateGroupViewModel model)
        {
            var currentUserId = GetCurrentUserId();

            if (ModelState.IsValid)
            {
                // 1. 创建群组基本信息
                var newGroup = new ChatGroup
                {
                    GroupName = model.GroupName,
                    CreatorId = currentUserId,
                    CreatedAt = System.DateTime.Now
                };
                _context.ChatGroups.Add(newGroup);
                await _context.SaveChangesAsync(); // 保存以获取新生成的群组 ID

                // 2. 将群主(自己)加入群成员表
                _context.GroupMembers.Add(new GroupMember { GroupId = newGroup.Id, UserId = currentUserId });

                // 3. 将勾选的好友加入群成员表
                if (model.SelectedFriendIds != null && model.SelectedFriendIds.Any())
                {
                    foreach (var friendId in model.SelectedFriendIds)
                    {
                        _context.GroupMembers.Add(new GroupMember { GroupId = newGroup.Id, UserId = friendId });
                    }
                }

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"群组“{model.GroupName}”创建成功！";
                return RedirectToAction(nameof(Index));
            }

            // 失败时重新加载好友列表
            var friends = await _context.Friendships
                .Include(f => f.UserA)
                .Include(f => f.UserB)
                .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) && f.Status == FriendshipStatus.Accepted)
                .ToListAsync();
            ViewBag.Friends = friends.Select(f => f.UserAId == currentUserId ? f.UserB : f.UserA).ToList();
            
            return View(model);
        }

        // ==========================================
        // 桌面端 API
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> ApiGroups()
        {
            var currentUserId = GetCurrentUserId();

            var myGroups = await _context.GroupMembers
                .Where(gm => gm.UserId == currentUserId)
                .Join(_context.ChatGroups, gm => gm.GroupId, g => g.Id, (gm, g) => new
                {
                    g.Id,
                    g.GroupName,
                    CreatedAt = g.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    MemberCount = _context.GroupMembers.Count(m => m.GroupId == g.Id)
                })
                .ToListAsync();

            return Ok(myGroups);
        }

        [HttpPost]
        public async Task<IActionResult> ApiCreateGroup([FromBody] System.Text.Json.JsonElement body)
        {
            var currentUserId = GetCurrentUserId();
            string groupName = body.GetProperty("groupName").GetString()!;

            if (string.IsNullOrWhiteSpace(groupName) || groupName.Length < 2)
                return Ok(new { success = false, message = "群组名称至少2个字符。" });

            var newGroup = new ChatGroup
            {
                GroupName = groupName,
                CreatorId = currentUserId,
                CreatedAt = System.DateTime.Now
            };
            _context.ChatGroups.Add(newGroup);
            await _context.SaveChangesAsync();

            _context.GroupMembers.Add(new GroupMember { GroupId = newGroup.Id, UserId = currentUserId });

            if (body.TryGetProperty("selectedFriendIds", out var friendIds))
            {
                foreach (var id in friendIds.EnumerateArray())
                {
                    _context.GroupMembers.Add(new GroupMember { GroupId = newGroup.Id, UserId = id.GetInt32() });
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true, message = $"群组 [{groupName}] 创建成功！", groupId = newGroup.Id });
        }

        [HttpGet]
        public async Task<IActionResult> ApiGroupDetail(int groupId)
        {
            var currentUserId = GetCurrentUserId();

            var group = await _context.ChatGroups.FindAsync(groupId);
            if (group == null) return Ok(new { success = false, message = "群组不存在。" });

            var members = await _context.GroupMembers
                .Where(gm => gm.GroupId == groupId)
                .Join(_context.Users, gm => gm.UserId, u => u.Id, (gm, u) => new { u.Id, u.Username })
                .ToListAsync();

            return Ok(new { group.Id, group.GroupName, members });
        }
    }
}
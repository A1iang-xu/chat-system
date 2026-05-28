using ChatSystem.Core.Data;
using ChatSystem.Core.Enums;
using ChatSystem.Core.Models;
using ChatSystem.Web.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR(); // 注册 SignalR 服务
builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// 【新增】配置 Cookie 身份验证服务
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login"; // 指定未登录时自动跳转的登录页面
        options.AccessDeniedPath = "/Home/Error"; // 无权限访问时的页面
    });

var app = builder.Build();

// 确保数据库和表已创建，并种子测试数据
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
    db.Database.EnsureCreated();

    if (!db.Users.Any())
    {
        db.Users.AddRange(
            new User { Username = "测试用户1", Password = "123456", Role = UserRole.NormalUser, Status = UserStatus.Normal },
            new User { Username = "测试用户2", Password = "123456", Role = UserRole.NormalUser, Status = UserStatus.Normal },
            new User { Username = "admin", Password = "admin123", Role = UserRole.Admin, Status = UserStatus.Normal }
        );
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication(); // 【新增】启用身份验证中间件
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 映射 SignalR Hub 的终端节点
app.MapHub<ChatHub>("/chathub");

app.Run();
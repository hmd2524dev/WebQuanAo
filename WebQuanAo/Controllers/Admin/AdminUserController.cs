using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Filters;
using WebQuanAo.Models;
using Microsoft.AspNetCore.Http;

namespace WebQuanAo.Controllers.Admin
{
    [CustomAuthorize("Admin")]
    [Route("Admin/[action]")]
    public class AdminUserController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminUserController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Users()
        {
            var users = await _context.Users
                .OrderByDescending(u => u.CreatedDate)
                .ToListAsync();
            return View("~/Views/Admin/Users.cshtml", users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleLock(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var sessionUserId = HttpContext.Session.GetInt32("UserId");
            if (sessionUserId == id)
            {
                TempData["Error"] = "Bạn không thể tự khóa tài khoản quản trị của chính mình!";
                return RedirectToAction("Users");
            }

            user.IsLocked = !user.IsLocked;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Đã {(user.IsLocked ? "Khóa" : "Mở khóa")} thành công tài khoản: {user.FullName}";
            return RedirectToAction("Users");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeRole(int id, string role)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var sessionUserId = HttpContext.Session.GetInt32("UserId");
            if (sessionUserId == id)
            {
                TempData["Error"] = "Bạn không thể tự hạ cấp quyền quản trị của chính mình!";
                return RedirectToAction("Users");
            }

            if (role == "Admin" || role == "Employee" || role == "Customer")
            {
                user.Role = role;
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã chuyển vai trò tài khoản {user.FullName} thành: {role}";
            }

            return RedirectToAction("Users");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(User user, string password)
        {
            if (await _context.Users.AnyAsync(u => u.Email == user.Email))
            {
                TempData["Error"] = "Email đã tồn tại trên hệ thống!";
                return RedirectToAction("Users");
            }

            if (string.IsNullOrEmpty(password) || password.Length < 6)
            {
                TempData["Error"] = "Mật khẩu phải chứa ít nhất 6 ký tự.";
                return RedirectToAction("Users");
            }

            if (ModelState.IsValid)
            {
                user.PasswordHash = HashPassword(password);
                user.CreatedDate = DateTime.Now;
                user.IsLocked = false;
                
                if (string.IsNullOrEmpty(user.Role)) user.Role = "Customer";

                _context.Users.Add(user);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã tạo tài khoản thành công cho {user.Email}";
            }
            else
            {
                TempData["Error"] = "Thông tin không hợp lệ.";
            }

            return RedirectToAction("Users");
        }

        [HttpGet]
        public async Task<IActionResult> SearchUsers(string q)
        {
            if (string.IsNullOrEmpty(q))
            {
                return Json(new System.Collections.Generic.List<object>());
            }

            var term = q.Trim().ToLower();
            var users = await _context.Users
                .Where(u => u.Role == "Customer" && !u.IsLocked)
                .Where(u => u.FullName.ToLower().Contains(term) || u.Phone.Contains(term) || u.Email.ToLower().Contains(term))
                .Select(u => new {
                    userId = u.UserId,
                    fullName = u.FullName,
                    phoneNumber = u.Phone,
                    email = u.Email
                })
                .Take(10)
                .ToListAsync();

            return Json(users);
        }

        private string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(password);
                var hash = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hash);
            }
        }
    }
}

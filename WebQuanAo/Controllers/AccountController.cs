using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Models;

namespace WebQuanAo.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AccountController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper to hash password to MD5 (to match seed data hash 'e10adc3949ba59abbe56e057f20f883e' which is '123456')
        private string GetMd5Hash(string input)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] data = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder sBuilder = new StringBuilder();
                for (int i = 0; i < data.Length; i++)
                {
                    sBuilder.Append(data[i].ToString("x2"));
                }
                return sBuilder.ToString();
            }
        }

        // GET: /Account/Login
        public IActionResult Login()
        {
            if (HttpContext.Session.GetInt32("UserId") != null)
            {
                return RedirectToAction("Index", "Home");
            }
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                ViewBag.Error = "Vui lòng nhập đầy đủ Email và Mật khẩu!";
                return View();
            }

            string passwordHash = GetMd5Hash(password);
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email && u.PasswordHash == passwordHash);

            if (user != null)
            {
                HttpContext.Session.SetInt32("UserId", user.UserId);
                HttpContext.Session.SetString("UserEmail", user.Email);
                HttpContext.Session.SetString("UserName", user.FullName);
                HttpContext.Session.SetString("UserRole", user.Role);
                HttpContext.Session.SetInt32("UserPoints", user.LoyaltyPoints);
                HttpContext.Session.SetString("UserVip", user.VipLevel);

                return RedirectToAction("Index", "Home");
            }

            ViewBag.Error = "Email hoặc Mật khẩu không chính xác! (Thử: hungnv@gmail.com / MK: 123456)";
            return View();
        }

        // GET: /Account/Register
        public IActionResult Register()
        {
            return View();
        }

        // POST: /Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(User user, string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                ModelState.AddModelError("PasswordHash", "Mật khẩu không được để trống");
                return View(user);
            }

            if (await _context.Users.AnyAsync(u => u.Email == user.Email))
            {
                ModelState.AddModelError("Email", "Email này đã được sử dụng!");
                return View(user);
            }

            if (!string.IsNullOrEmpty(user.Phone) && await _context.Users.AnyAsync(u => u.Phone == user.Phone))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng!");
                return View(user);
            }

            user.PasswordHash = GetMd5Hash(password);
            user.Role = "Customer";
            user.CreatedDate = DateTime.Now;

            if (ModelState.IsValid)
            {
                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                // Auto login after registration
                HttpContext.Session.SetInt32("UserId", user.UserId);
                HttpContext.Session.SetString("UserEmail", user.Email);
                HttpContext.Session.SetString("UserName", user.FullName);
                HttpContext.Session.SetString("UserRole", user.Role);
                HttpContext.Session.SetInt32("UserPoints", user.LoyaltyPoints);
                HttpContext.Session.SetString("UserVip", user.VipLevel);

                return RedirectToAction("Index", "Home");
            }

            return View(user);
        }

        // GET: /Account/Logout
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        // GET: /Account/AccessDenied
        public IActionResult AccessDenied()
        {
            return View();
        }

        // GET: /Account/OrdersHistory
        public async Task<IActionResult> OrdersHistory()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login");
            }

            var orders = await _context.Orders
                .Include(o => o.OrderDetails)
                .ThenInclude(d => d.Product)
                .Where(o => o.UserId == userId.Value)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // POST: /Account/CancelOrder
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login");
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId.Value);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != "Pending")
            {
                TempData["Error"] = "Chỉ có thể hủy đơn hàng đang ở trạng thái 'Chờ duyệt'!";
                return RedirectToAction("OrdersHistory");
            }

            // Tiến hành hủy đơn hàng và hoàn lại tồn kho
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    order.Status = "Cancelled";

                    foreach (var detail in order.OrderDetails)
                    {
                        if (detail.VariantId.HasValue)
                        {
                            var variant = await _context.ProductVariants.FindAsync(detail.VariantId.Value);
                            if (variant != null)
                            {
                                variant.StockQuantity += detail.Quantity;
                            }
                        }
                    }

                    // Hoàn lại số lượng voucher nếu đơn hàng có áp dụng voucher
                    if (order.VoucherId.HasValue)
                    {
                        var voucher = await _context.Vouchers.FindAsync(order.VoucherId.Value);
                        if (voucher != null)
                        {
                            voucher.Stock += 1;
                        }
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    TempData["Success"] = $"Đã hủy thành công đơn hàng #{id} và hoàn lại số lượng sản phẩm cùng voucher vào kho!";
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = "Đã xảy ra lỗi hệ thống khi hủy đơn hàng. Vui lòng thử lại!";
                }
            }

            return RedirectToAction("OrdersHistory");
        }
    }
}

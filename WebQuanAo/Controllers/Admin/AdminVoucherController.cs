using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Filters;
using WebQuanAo.Models;

namespace WebQuanAo.Controllers.Admin
{
    [CustomAuthorize("Admin", "Employee")]
    [Route("Admin/[action]")]
    public class AdminVoucherController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminVoucherController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Vouchers()
        {
            var vouchers = await _context.Vouchers
                .OrderByDescending(v => v.ExpiryDate)
                .ToListAsync();
            return View("~/Views/Admin/Vouchers.cshtml", vouchers);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateVoucher(Voucher voucher)
        {
            if (await _context.Vouchers.AnyAsync(v => v.Code == voucher.Code))
            {
                TempData["Error"] = "Mã Voucher này đã tồn tại trên hệ thống!";
                return RedirectToAction("Vouchers");
            }

            if (ModelState.IsValid)
            {
                voucher.IsActive = true;
                _context.Vouchers.Add(voucher);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã phát hành Voucher mới: {voucher.Code}";
            }
            else
            {
                TempData["Error"] = "Thông tin nhập Voucher không hợp lệ! Vui lòng thử lại.";
            }

            return RedirectToAction("Vouchers");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleVoucher(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);
            if (voucher == null)
            {
                return NotFound();
            }

            voucher.IsActive = !voucher.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Đã {(voucher.IsActive ? "Kích hoạt" : "Hủy kích hoạt")} thành công Voucher: {voucher.Code}";
            return RedirectToAction("Vouchers");
        }
    }
}

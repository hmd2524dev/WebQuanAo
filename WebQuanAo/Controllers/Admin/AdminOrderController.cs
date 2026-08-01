using System;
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
    public class AdminOrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly Services.GhnService _ghnService;

        public AdminOrderController(ApplicationDbContext context, Services.GhnService ghnService)
        {
            _context = context;
            _ghnService = ghnService;
        }

        [HttpGet]
        public async Task<IActionResult> Orders(string? statusFilter, string? searchQuery)
        {
            var ordersQuery = _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .OrderByDescending(o => o.OrderDate)
                .AsQueryable();

            if (!string.IsNullOrEmpty(statusFilter))
            {
                ordersQuery = ordersQuery.Where(o => o.Status == statusFilter);
            }

            if (!string.IsNullOrEmpty(searchQuery))
            {
                var term = searchQuery.Trim();
                ordersQuery = ordersQuery.Where(o => 
                    o.OrderId.ToString() == term || 
                    o.ReceiverPhone.Contains(term) || 
                    o.ReceiverName.Contains(term) ||
                    (o.User != null && o.User.Email.Contains(term)));
            }

            var orders = await ordersQuery.ToListAsync();
            ViewBag.StatusFilter = statusFilter;
            ViewBag.SearchQuery = searchQuery;

            ViewBag.PendingCount = await _context.Orders.CountAsync(o => o.Status == "Pending");
            ViewBag.ProcessingCount = await _context.Orders.CountAsync(o => o.Status == "Processing");
            ViewBag.ShippingCount = await _context.Orders.CountAsync(o => o.Status == "Shipping");
            ViewBag.CompletedCount = await _context.Orders.CountAsync(o => o.Status == "Completed");
            ViewBag.CancelledCount = await _context.Orders.CountAsync(o => o.Status == "Cancelled");

            return View("~/Views/Admin/Orders.cshtml", orders);
        }

        [HttpGet]
        public async Task<IActionResult> GetOrderSuggestions(string q)
        {
            if (string.IsNullOrEmpty(q))
            {
                return Json(new System.Collections.Generic.List<object>());
            }

            var term = q.Trim();
            var suggestions = await _context.Orders
                .Include(o => o.User)
                .Where(o => o.OrderId.ToString() == term
                         || o.ReceiverPhone.Contains(term)
                         || o.ReceiverName.Contains(term)
                         || (o.User != null && o.User.Email.Contains(term)))
                .Select(o => new {
                    orderId = o.OrderId,
                    receiverName = o.ReceiverName,
                    receiverPhone = o.ReceiverPhone,
                    status = o.Status,
                    finalAmount = o.FinalAmount
                })
                .Take(8)
                .ToListAsync();

            return Json(suggestions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int id, string status, string? statusFilter, string? searchQuery)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            string oldStatus = order.Status;
            if (oldStatus != status)
            {
                string? ghnOrderCode = order.GhnOrderCode;
                if ((status == "Processing" || status == "Shipping") && oldStatus != "Processing" && oldStatus != "Shipping")
                {
                    if (order.GhnDistrictId.HasValue && !string.IsNullOrEmpty(order.GhnWardCode))
                    {
                        if (string.IsNullOrEmpty(order.GhnOrderCode))
                        {
                            ghnOrderCode = await _ghnService.CreateShippingOrderAsync(order);
                            if (string.IsNullOrEmpty(ghnOrderCode))
                            {
                                TempData["Error"] = "Thất bại khi đăng ký đơn hàng với Giao Hàng Nhanh (GHN). Vui lòng kiểm tra lại thông tin địa chỉ hoặc thử lại!";
                                return RedirectToAction("Orders", new { statusFilter = statusFilter, searchQuery = searchQuery });
                            }
                        }
                    }
                }

                if (status == "Cancelled" && oldStatus != "Cancelled" && !string.IsNullOrEmpty(order.GhnOrderCode))
                {
                    await _ghnService.CancelOrderAsync(order.GhnOrderCode);
                }

                using (var transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        order.Status = status;
                        if ((status == "Processing" || status == "Shipping") && !string.IsNullOrEmpty(ghnOrderCode))
                        {
                            order.GhnOrderCode = ghnOrderCode;
                        }

                        if (status == "Cancelled" && oldStatus != "Cancelled")
                        {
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
                            if (order.VoucherId.HasValue)
                            {
                                var voucher = await _context.Vouchers.FindAsync(order.VoucherId.Value);
                                if (voucher != null)
                                {
                                    voucher.Stock += 1;
                                }
                            }
                        }
                        else if (oldStatus == "Cancelled" && status != "Cancelled")
                        {
                            foreach (var detail in order.OrderDetails)
                            {
                                if (detail.VariantId.HasValue)
                                {
                                    var variant = await _context.ProductVariants.FindAsync(detail.VariantId.Value);
                                    if (variant != null)
                                    {
                                        variant.StockQuantity -= detail.Quantity;
                                        if (variant.StockQuantity < 0) variant.StockQuantity = 0;
                                    }
                                }
                            }
                            if (order.VoucherId.HasValue)
                            {
                                var voucher = await _context.Vouchers.FindAsync(order.VoucherId.Value);
                                if (voucher != null && voucher.Stock > 0)
                                {
                                    voucher.Stock -= 1;
                                }
                            }
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        TempData["Success"] = $"Đã cập nhật trạng thái đơn hàng #{id}!";
                    }
                    catch (Exception)
                    {
                        await transaction.RollbackAsync();
                        TempData["Error"] = "Lỗi hệ thống khi cập nhật trạng thái đơn hàng và hoàn kho!";
                    }
                }
            }

            return RedirectToAction("Orders", new { statusFilter = statusFilter, searchQuery = searchQuery });
        }
    }
}

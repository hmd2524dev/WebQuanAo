using System;
using System.Collections.Generic;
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
    public class AdminPOSController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminPOSController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> CreateCounterSale()
        {
            var products = await _context.Products
                .Include(p => p.ProductVariants)
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Where(p => p.IsActive)
                .ToListAsync();

            ViewBag.ActiveVouchers = await _context.Vouchers
                .Where(v => v.IsActive && v.ExpiryDate > DateTime.Now && v.Stock > 0)
                .ToListAsync();

            return View("~/Views/Admin/CreateCounterSale.cshtml", products);
        }

        [HttpPost]
        public async Task<IActionResult> CreateCounterSale([FromBody] CounterSaleModel model)
        {
            if (model == null || model.Items == null || !model.Items.Any())
            {
                return Json(new { success = false, message = "Đơn hàng rỗng hoặc dữ liệu không hợp lệ!" });
            }

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    decimal totalAmount = 0;
                    var orderDetails = new List<OrderDetail>();

                    foreach (var item in model.Items)
                    {
                        var variant = await _context.ProductVariants
                            .Include(pv => pv.Product)
                            .FirstOrDefaultAsync(pv => pv.VariantId == item.VariantId);

                        if (variant == null)
                        {
                            return Json(new { success = false, message = $"Sản phẩm biến thể ID {item.VariantId} không tồn tại!" });
                        }

                        if (variant.StockQuantity < item.Quantity)
                        {
                            return Json(new { success = false, message = $"Sản phẩm {variant.Product.Name} (Size: {variant.Size} - Màu: {variant.Color}) không đủ tồn kho! Hiện tại chỉ còn {variant.StockQuantity} chiếc." });
                        }

                        decimal price = variant.Product.DiscountPrice ?? variant.Product.Price;
                        decimal itemTotal = price * item.Quantity;
                        totalAmount += itemTotal;

                        orderDetails.Add(new OrderDetail
                        {
                            ProductId = variant.ProductId,
                            VariantId = variant.VariantId,
                            Size = variant.Size,
                            Color = variant.Color,
                            Quantity = item.Quantity,
                            OriginalPrice = variant.Product.Price,
                            Price = price,
                            CostPrice = variant.Product.CostPrice
                        });

                        variant.StockQuantity -= item.Quantity;
                    }

                    decimal discountAmount = 0;
                    Voucher? voucher = null;
                    if (model.VoucherId.HasValue)
                    {
                        voucher = await _context.Vouchers.FindAsync(model.VoucherId.Value);
                        if (voucher != null && voucher.IsActive && voucher.ExpiryDate > DateTime.Now && voucher.Stock > 0)
                        {
                            if (totalAmount >= voucher.MinOrderAmount)
                            {
                                if (voucher.DiscountAmount.HasValue) discountAmount = voucher.DiscountAmount.Value;
                                else if (voucher.DiscountPercent.HasValue) discountAmount = totalAmount * voucher.DiscountPercent.Value / 100;
                                
                                if (discountAmount > totalAmount) discountAmount = totalAmount;
                                voucher.Stock -= 1;
                            }
                        }
                    }

                    decimal finalAmount = totalAmount - discountAmount;
                    int orderUserId = 1;
                    User? customer = null;
                    if (model.CustomerId.HasValue)
                    {
                        customer = await _context.Users.FindAsync(model.CustomerId.Value);
                        if (customer != null)
                        {
                            orderUserId = customer.UserId;
                            int earnedPoints = (int)(finalAmount / 10000);
                            customer.LoyaltyPoints += earnedPoints;

                            if (customer.LoyaltyPoints >= 2000) customer.VipLevel = "Kim Cương";
                            else if (customer.LoyaltyPoints >= 1000) customer.VipLevel = "Vàng";
                            else customer.VipLevel = "Thường";
                        }
                    }

                    var order = new Order
                    {
                        UserId = orderUserId,
                        VoucherId = model.VoucherId,
                        OrderDate = DateTime.Now,
                        TotalAmount = totalAmount,
                        DiscountAmount = discountAmount,
                        FinalAmount = finalAmount,
                        ReceiverName = model.CustomerName,
                        ReceiverPhone = model.CustomerPhone,
                        ShippingAddress = "Bán tại quầy (Counter POS)",
                        PaymentMethod = model.PaymentMethod,
                        Status = "Completed",
                        SalesChannel = "Counter"
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    foreach (var detail in orderDetails)
                    {
                        detail.OrderId = order.OrderId;
                        _context.OrderDetails.Add(detail);
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return Json(new { 
                        success = true, 
                        message = "Đã lập hóa đơn bán hàng tại quầy thành công!",
                        orderId = order.OrderId,
                        orderDate = order.OrderDate.ToString("dd/MM/yyyy HH:mm:ss"),
                        customerName = order.ReceiverName,
                        customerPhone = order.ReceiverPhone,
                        totalAmount = order.TotalAmount,
                        discountAmount = order.DiscountAmount,
                        finalAmount = order.FinalAmount,
                        paymentMethod = order.PaymentMethod,
                        items = orderDetails.Select(d => new {
                            name = _context.Products.Find(d.ProductId)?.Name ?? "Sản phẩm",
                            size = d.Size,
                            color = d.Color,
                            quantity = d.Quantity,
                            price = d.Price,
                            subtotal = d.Price * d.Quantity
                        })
                    });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    return Json(new { success = false, message = "Lỗi hệ thống khi lập hóa đơn tại quầy: " + ex.Message });
                }
            }
        }
    }

    public class CounterSaleModel
    {
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = "Khách tại quầy";
        public string CustomerPhone { get; set; } = "0000000000";
        public string PaymentMethod { get; set; } = "Tiền mặt";
        public int? VoucherId { get; set; }
        public List<CounterSaleItemModel> Items { get; set; } = new List<CounterSaleItemModel>();
    }

    public class CounterSaleItemModel
    {
        public int VariantId { get; set; }
        public int Quantity { get; set; }
    }
}

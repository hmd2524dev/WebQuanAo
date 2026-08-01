using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using WebQuanAo.Data;
using WebQuanAo.Models;
using WebQuanAo.Hubs;

namespace WebQuanAo.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IHubContext<ChatHub> _hubContext;

        public CheckoutController(ApplicationDbContext context, IConfiguration configuration, IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _configuration = configuration;
            _hubContext = hubContext;
        }

        // Helper to get cart from Session & Cookie (Account-isolated & Merged)
        private List<CartItem> GetCartItems()
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (userRole == "Admin" || userRole == "Employee")
            {
                return new List<CartItem>();
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            string cookieName = userId.HasValue ? $"HommeCart_{userId.Value}" : "HommeCart_Guest";

            var cartJson = HttpContext.Session.GetString("Cart");
            if (!string.IsNullOrEmpty(cartJson))
            {
                return JsonSerializer.Deserialize<List<CartItem>>(cartJson) ?? new List<CartItem>();
            }

            if (userId.HasValue)
            {
                var guestCartJson = Request.Cookies["HommeCart_Guest"];
                if (!string.IsNullOrEmpty(guestCartJson))
                {
                    var guestCart = JsonSerializer.Deserialize<List<CartItem>>(guestCartJson) ?? new List<CartItem>();
                    var userCartJson = Request.Cookies[cookieName];
                    var userCart = !string.IsNullOrEmpty(userCartJson)
                        ? JsonSerializer.Deserialize<List<CartItem>>(userCartJson) ?? new List<CartItem>()
                        : new List<CartItem>();

                    foreach (var item in guestCart)
                    {
                        var exist = userCart.FirstOrDefault(x => x.ProductId == item.ProductId && x.Size == item.Size && x.Color == item.Color);
                        if (exist != null)
                        {
                            exist.Quantity += item.Quantity;
                        }
                        else
                        {
                            userCart.Add(item);
                        }
                    }

                    var option = new CookieOptions { Expires = DateTime.Now.AddDays(30), HttpOnly = true, IsEssential = true, Secure = true, SameSite = SameSiteMode.Lax };
                    Response.Cookies.Append(cookieName, JsonSerializer.Serialize(userCart), option);
                    HttpContext.Session.SetString("Cart", JsonSerializer.Serialize(userCart));
                    Response.Cookies.Delete("HommeCart_Guest");
                    return userCart;
                }
            }

            var currentCartJson = Request.Cookies[cookieName];
            if (!string.IsNullOrEmpty(currentCartJson))
            {
                HttpContext.Session.SetString("Cart", currentCartJson);
                return JsonSerializer.Deserialize<List<CartItem>>(currentCartJson) ?? new List<CartItem>();
            }

            return new List<CartItem>();
        }

        // GET: /Checkout
        public IActionResult Checkout()
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (userRole == "Admin" || userRole == "Employee")
            {
                TempData["Error"] = "Tài khoản quản trị viên / nhân viên không thể mua hàng!";
                return RedirectToAction("Index", "Home");
            }

            var cart = GetCartItems();
            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Cart");
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "Vui lòng đăng nhập tài khoản khách hàng trước khi tiến hành thanh toán!";
                return RedirectToAction("Login", "Account");
            }

            var defaultUser = _context.Users.Find(userId.Value);
            if (defaultUser == null)
            {
                TempData["Error"] = "Tài khoản không hợp lệ, vui lòng đăng nhập lại!";
                return RedirectToAction("Login", "Account");
            }

            decimal totalAmount = cart.Sum(i => i.TotalPrice);
            decimal vipDiscountPercent = defaultUser?.VipLevel == "Kim Cương" ? 10 : (defaultUser?.VipLevel == "Vàng" ? 5 : 0);
            decimal vipDiscountAmount = totalAmount * vipDiscountPercent / 100;
            decimal finalAmount = totalAmount - vipDiscountAmount;
            if (finalAmount < 0) finalAmount = 0;

            var order = new Order
            {
                TotalAmount = totalAmount,
                DiscountAmount = vipDiscountAmount,
                FinalAmount = finalAmount,
                ReceiverName = defaultUser?.FullName ?? "",
                ReceiverPhone = defaultUser?.Phone ?? "",
                ShippingAddress = defaultUser?.Address ?? ""
            };

            var activeVouchers = _context.Vouchers
                .Where(v => v.IsActive && v.ExpiryDate >= DateTime.Now && v.Stock > 0)
                .ToList();

            ViewBag.VipDiscountPercent = vipDiscountPercent;
            ViewBag.VipDiscountAmount = vipDiscountAmount;
            ViewBag.CartItems = cart;
            ViewBag.ActiveVouchers = activeVouchers;
            return View("~/Views/Cart/Checkout.cshtml", order);
        }

        // POST: /Checkout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(Order order)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (userRole == "Admin" || userRole == "Employee")
            {
                TempData["Error"] = "Tài khoản quản trị viên / nhân viên không thể mua hàng!";
                return RedirectToAction("Index", "Home");
            }

            var cart = GetCartItems();
            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Cart");
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "Vui lòng đăng nhập tài khoản khách hàng trước khi tiến hành thanh toán!";
                return RedirectToAction("Login", "Account");
            }

            var defaultUser = await _context.Users.FindAsync(userId.Value);
            if (defaultUser == null)
            {
                TempData["Error"] = "Tài khoản không hợp lệ, vui lòng đăng nhập lại!";
                return RedirectToAction("Login", "Account");
            }

            order.UserId = defaultUser.UserId;
            order.OrderDate = DateTime.Now;
            order.TotalAmount = cart.Sum(i => i.TotalPrice);

            // 1. Tính toán giảm giá VIP của tài khoản khách hàng
            decimal vipDiscountPercent = defaultUser.VipLevel == "Kim Cương" ? 10 : (defaultUser.VipLevel == "Vàng" ? 5 : 0);
            decimal vipDiscountAmount = order.TotalAmount * vipDiscountPercent / 100;

            // 2. Xử lý giảm giá từ Voucher nếu có
            decimal voucherDiscount = 0;
            if (order.VoucherId.HasValue)
            {
                var voucher = await _context.Vouchers.FindAsync(order.VoucherId.Value);
                if (voucher != null && voucher.IsActive && voucher.ExpiryDate >= DateTime.Now && voucher.Stock > 0)
                {
                    if (voucher.DiscountAmount.HasValue)
                    {
                        voucherDiscount = voucher.DiscountAmount.Value;
                    }
                    else if (voucher.DiscountPercent.HasValue)
                    {
                        voucherDiscount = order.TotalAmount * voucher.DiscountPercent.Value / 100;
                    }

                    voucher.Stock -= 1; // Giảm số lượng voucher còn lại
                }
            }

            order.DiscountAmount = vipDiscountAmount + voucherDiscount;
            order.FinalAmount = order.TotalAmount - order.DiscountAmount;
            if (order.FinalAmount < 0) order.FinalAmount = 0;

            order.Status = "Pending";

            // Bắt đầu transaction để lưu dữ liệu an toàn
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    foreach (var item in cart)
                    {
                        // Tìm biến thể sản phẩm cụ thể
                        var variant = await _context.ProductVariants
                            .FirstOrDefaultAsync(v => v.ProductId == item.ProductId && v.Size == item.Size && v.Color == item.Color);

                        var product = await _context.Products.FindAsync(item.ProductId);
                        decimal originalPrice = product?.Price ?? item.Price;

                        var orderDetail = new OrderDetail
                        {
                            OrderId = order.OrderId,
                            ProductId = item.ProductId,
                            VariantId = variant?.VariantId,
                            Size = item.Size,
                            Color = item.Color,
                            Quantity = item.Quantity,
                            OriginalPrice = originalPrice,
                            Price = item.Price,
                            CostPrice = product?.CostPrice ?? 0
                        };
                        _context.OrderDetails.Add(orderDetail);

                        // Giảm số lượng tồn kho của BIẾN THỂ sản phẩm thay vì sản phẩm chung
                        if (variant != null)
                        {
                            variant.StockQuantity -= item.Quantity;
                            if (variant.StockQuantity < 0) variant.StockQuantity = 0;
                        }
                    }

                    // Tích điểm VIP cho người dùng (nếu có tài khoản thật)
                    if (userId.HasValue && defaultUser != null)
                    {
                        // 1 điểm cho mỗi 10,000 VNĐ đã chi tiêu
                        int earnedPoints = (int)(order.FinalAmount / 10000);
                        defaultUser.LoyaltyPoints += earnedPoints;

                        // Cập nhật Cấp độ VIP
                        if (defaultUser.LoyaltyPoints >= 2000)
                        {
                            defaultUser.VipLevel = "Kim Cương";
                        }
                        else if (defaultUser.LoyaltyPoints >= 1000)
                        {
                            defaultUser.VipLevel = "Vàng";
                        }
                        else
                        {
                            defaultUser.VipLevel = "Thường";
                        }

                        // Cập nhật Session hiển thị trên client
                        HttpContext.Session.SetInt32("UserPoints", defaultUser.LoyaltyPoints);
                        HttpContext.Session.SetString("UserVip", defaultUser.VipLevel);
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    if (order.PaymentMethod == "VNPay")
                    {
                        var tmnCode = _configuration["VnPay:TmnCode"];
                        var hashSecret = _configuration["VnPay:HashSecret"];
                        var baseUrl = _configuration["VnPay:BaseUrl"];
                        var returnUrl = $"{Request.Scheme}://{Request.Host}{Url.Action("VnPayCallback", "Checkout")}";

                        var vnpay = new Helpers.VnPayLibrary();
                        vnpay.AddRequestData("vnp_Version", "2.1.0");
                        vnpay.AddRequestData("vnp_Command", "pay");
                        vnpay.AddRequestData("vnp_TmnCode", tmnCode);
                        vnpay.AddRequestData("vnp_Amount", ((long)(order.FinalAmount * 100)).ToString());
                        vnpay.AddRequestData("vnp_CreateDate", DateTime.Now.ToString("yyyyMMddHHmmss"));
                        vnpay.AddRequestData("vnp_CurrCode", "VND");
                        
                        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
                        if (ipAddress.Contains("::1")) ipAddress = "127.0.0.1";
                        if (ipAddress.StartsWith("::ffff:")) ipAddress = ipAddress.Substring(7);
                        
                        vnpay.AddRequestData("vnp_IpAddr", ipAddress);
                        vnpay.AddRequestData("vnp_Locale", "vn");
                        vnpay.AddRequestData("vnp_OrderInfo", $"Thanh toan don hang {order.OrderId} tai HOMME");
                        vnpay.AddRequestData("vnp_OrderType", "other");
                        vnpay.AddRequestData("vnp_ReturnUrl", returnUrl);
                        vnpay.AddRequestData("vnp_TxnRef", order.OrderId.ToString());

                        var paymentUrl = vnpay.CreateRequestUrl(baseUrl, hashSecret);

                        return Redirect(paymentUrl);
                    }

                    // Xóa giỏ hàng trong session & cookie cho COD/Bank Transfer
                    string deleteCookieName = order.UserId > 0 ? $"HommeCart_{order.UserId}" : "HommeCart_Guest";
                    Response.Cookies.Delete(deleteCookieName);
                    HttpContext.Session.Remove("Cart");

                    // Gửi thông báo đơn hàng mới tới Admins
                    try
                    {
                        await _hubContext.Clients.Group("Admins").SendAsync("ReceiveNewOrderNotification", order.OrderId, order.ReceiverName, order.FinalAmount.ToString("N0") + " VNĐ");
                    }
                    catch (Exception) { /* Bỏ qua nếu SignalR lỗi */ }

                    return RedirectToAction("CheckoutSuccess", new { id = order.OrderId });
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError("", "Đã xảy ra lỗi khi đặt hàng. Vui lòng thử lại!");
                }
            }

            ViewBag.CartItems = cart;
            return View("~/Views/Cart/Checkout.cshtml", order);
        }

        // GET: /Checkout/CheckoutSuccess/5
        public async Task<IActionResult> CheckoutSuccess(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            return View("~/Views/Cart/CheckoutSuccess.cshtml", order);
        }

        // GET: /Checkout/VnPayCallback
        public async Task<IActionResult> VnPayCallback()
        {
            var hashSecret = _configuration["VnPay:HashSecret"];
            var vnpayData = HttpContext.Request.Query;
            var vnpay = new Helpers.VnPayLibrary();

            foreach (var (key, value) in vnpayData)
            {
                if (!string.IsNullOrEmpty(key) && key.StartsWith("vnp_"))
                {
                    vnpay.AddResponseData(key, value);
                }
            }

            if (string.IsNullOrEmpty(vnpay.GetResponseData("vnp_TxnRef")))
            {
                TempData["Error"] = "Không tìm thấy mã đơn hàng giao dịch!";
                return RedirectToAction("Index", "Cart");
            }

            int orderId = Convert.ToInt32(vnpay.GetResponseData("vnp_TxnRef"));
            string vnp_ResponseCode = vnpay.GetResponseData("vnp_ResponseCode");
            string vnp_TransactionStatus = vnpay.GetResponseData("vnp_TransactionStatus");
            string vnp_SecureHash = vnpayData["vnp_SecureHash"];

            bool isValidSignature = vnpay.ValidateSignature(vnp_SecureHash, hashSecret);

            if (isValidSignature)
            {
                var order = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .FirstOrDefaultAsync(o => o.OrderId == orderId);

                if (order != null)
                {
                    if (vnp_ResponseCode == "00" && vnp_TransactionStatus == "00")
                    {
                        order.Status = "Processing"; 
                        await _context.SaveChangesAsync();
                        TempData["Success"] = "Thanh toán qua VNPay thành công!";

                        // Xóa giỏ hàng trong session & cookie sau khi thanh toán thành công
                        string deleteCookieName = order.UserId > 0 ? $"HommeCart_{order.UserId}" : "HommeCart_Guest";
                        Response.Cookies.Delete(deleteCookieName);
                        HttpContext.Session.Remove("Cart");

                        // Gửi thông báo đơn hàng mới tới Admins
                        try
                        {
                            await _hubContext.Clients.Group("Admins").SendAsync("ReceiveNewOrderNotification", order.OrderId, order.ReceiverName, order.FinalAmount.ToString("N0") + " VNĐ");
                        }
                        catch (Exception) { /* Bỏ qua nếu SignalR lỗi */ }

                        return RedirectToAction("CheckoutSuccess", new { id = orderId });
                    }
                    else
                    {
                        using (var transaction = await _context.Database.BeginTransactionAsync())
                        {
                            try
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

                                var defaultUser = await _context.Users.FindAsync(order.UserId);
                                if (defaultUser != null)
                                {
                                    int earnedPoints = (int)(order.FinalAmount / 10000);
                                    defaultUser.LoyaltyPoints -= earnedPoints;
                                    if (defaultUser.LoyaltyPoints < 0) defaultUser.LoyaltyPoints = 0;
                                    
                                    if (defaultUser.LoyaltyPoints >= 2000)
                                    {
                                        defaultUser.VipLevel = "Kim Cương";
                                    }
                                    else if (defaultUser.LoyaltyPoints >= 1000)
                                    {
                                        defaultUser.VipLevel = "Vàng";
                                    }
                                    else
                                    {
                                        defaultUser.VipLevel = "Thường";
                                    }

                                    HttpContext.Session.SetInt32("UserPoints", defaultUser.LoyaltyPoints);
                                    HttpContext.Session.SetString("UserVip", defaultUser.VipLevel);
                                }

                                order.Status = "Cancelled"; 
                                await _context.SaveChangesAsync();
                                await transaction.CommitAsync();
                            }
                            catch (Exception)
                            {
                                await transaction.RollbackAsync();
                            }
                        }

                        TempData["Error"] = $"Giao dịch VNPay thất bại hoặc bị hủy bỏ! Mã lỗi: {vnp_ResponseCode}";
                        return RedirectToAction("PaymentFailed", new { id = orderId });
                    }
                }
            }

            TempData["Error"] = "Chữ ký giao dịch VNPay không hợp lệ!";
            return RedirectToAction("Index", "Cart");
        }

        // GET: /Checkout/PaymentFailed/5
        public async Task<IActionResult> PaymentFailed(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            return View("~/Views/Cart/PaymentFailed.cshtml", order);
        }
    }
}

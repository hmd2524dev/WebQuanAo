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
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IHubContext<ChatHub> _hubContext;

        public CartController(ApplicationDbContext context, IConfiguration configuration, IHubContext<ChatHub> hubContext)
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

            // Gộp giỏ hàng khách sang giỏ tài khoản nếu người dùng vừa mới đăng nhập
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

                    SaveCartItems(userCart);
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

        // Helper to save cart to Session & Cookie
        private void SaveCartItems(List<CartItem> cart)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (userRole == "Admin" || userRole == "Employee")
            {
                return;
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            string cookieName = userId.HasValue ? $"HommeCart_{userId.Value}" : "HommeCart_Guest";

            var cartJson = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString("Cart", cartJson);

            var option = new CookieOptions
            {
                Expires = DateTime.Now.AddDays(30),
                HttpOnly = true,
                IsEssential = true,
                Secure = true,
                SameSite = SameSiteMode.Lax
            };
            Response.Cookies.Append(cookieName, cartJson, option);
        }

        // GET: /Cart
        public IActionResult Index()
        {
            var cart = GetCartItems();
            return View(cart);
        }

        // POST: /Cart/AddToCart
        [HttpPost]
        public async Task<IActionResult> AddToCart(int productId, string size, string color, int quantity = 1)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (userRole == "Admin" || userRole == "Employee")
            {
                TempData["Error"] = "Tài khoản quản trị viên / nhân viên không thể mua hàng!";
                return RedirectToAction("Index", "Home");
            }

            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                return NotFound();
            }

            var cart = GetCartItems();
            var existingItem = cart.FirstOrDefault(i => i.ProductId == productId && i.Size == size && i.Color == color);

            // Kiểm tra tồn kho của biến thể cụ thể
            var variant = await _context.ProductVariants
                .FirstOrDefaultAsync(v => v.ProductId == productId && v.Size == size && v.Color == color);

            if (variant == null)
            {
                TempData["Error"] = "Biến thể sản phẩm này không tồn tại!";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            int requestedQty = quantity;
            if (existingItem != null)
            {
                requestedQty += existingItem.Quantity;
            }

            if (variant.StockQuantity < requestedQty)
            {
                TempData["Error"] = $"Không thể thêm! Tồn kho biến thể (Size: {size} - Màu: {color}) chỉ còn {variant.StockQuantity} chiếc.";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            if (existingItem != null)
            {
                existingItem.Quantity += quantity;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductId = product.ProductId,
                    Name = product.Name,
                    Price = product.DiscountPrice ?? product.Price,
                    ImageUrl = product.ImageUrl,
                    Size = size,
                    Color = color,
                    Quantity = quantity
                });
            }

            SaveCartItems(cart);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { 
                    success = true, 
                    message = "Thêm vào giỏ hàng thành công!", 
                    cartCount = cart.Sum(i => i.Quantity),
                    cartItems = cart
                });
            }
            return RedirectToAction("Index");
        }

        // POST: /Cart/RemoveFromCart
        [HttpPost]
        public IActionResult RemoveFromCart(int productId, string size, string color)
        {
            var cart = GetCartItems();
            var item = cart.FirstOrDefault(i => i.ProductId == productId && i.Size == size && i.Color == color);
            if (item != null)
            {
                cart.Remove(item);
                SaveCartItems(cart);
            }
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { 
                    success = true, 
                    message = "Đã xóa sản phẩm khỏi giỏ hàng!", 
                    cartCount = cart.Sum(i => i.Quantity),
                    cartItems = cart
                });
            }
            return RedirectToAction("Index");
        }

        // POST: /Cart/UpdateQuantity
        [HttpPost]
        public async Task<IActionResult> UpdateQuantity(int productId, string size, string color, int quantity)
        {
            var variant = await _context.ProductVariants
                .FirstOrDefaultAsync(v => v.ProductId == productId && v.Size == size && v.Color == color);
            
            if (variant == null)
            {
                return Json(new { success = false, message = "Biến thể sản phẩm này không tồn tại!" });
            }

            if (variant.StockQuantity < quantity)
            {
                return Json(new { 
                    success = false, 
                    message = $"Không thể tăng số lượng! Tồn kho biến thể (Size: {size} - Màu: {color}) chỉ còn {variant.StockQuantity} chiếc." 
                });
            }

            var cart = GetCartItems();
            var item = cart.FirstOrDefault(i => i.ProductId == productId && i.Size == size && i.Color == color);
            if (item != null && quantity > 0)
            {
                item.Quantity = quantity;
                SaveCartItems(cart);
            }
            return Json(new { 
                success = true,
                cartCount = cart.Sum(i => i.Quantity),
                cartItems = cart
            });
        }

        // GET: /Cart/GetCartJson
        [HttpGet]
        public IActionResult GetCartJson()
        {
            var cart = GetCartItems();
            return Json(new {
                success = true,
                cartCount = cart.Sum(i => i.Quantity),
                cartItems = cart
            });
        }

        // POST: /Cart/ApplyVoucher
        [HttpPost]
        public async Task<IActionResult> ApplyVoucher(string code, decimal orderTotal)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return Json(new { success = false, message = "Vui lòng nhập mã giảm giá!" });
            }

            var voucher = await _context.Vouchers
                .FirstOrDefaultAsync(v => v.Code.ToUpper() == code.Trim().ToUpper() && v.IsActive);

            if (voucher == null)
            {
                return Json(new { success = false, message = "Mã giảm giá không tồn tại hoặc đã bị khóa!" });
            }

            if (voucher.ExpiryDate < DateTime.Now)
            {
                return Json(new { success = false, message = "Mã giảm giá này đã hết hạn sử dụng!" });
            }

            if (voucher.Stock <= 0)
            {
                return Json(new { success = false, message = "Mã giảm giá này đã hết lượt sử dụng!" });
            }

            if (orderTotal < voucher.MinOrderAmount)
            {
                return Json(new { 
                    success = false, 
                    message = $"Mã giảm giá này chỉ áp dụng cho đơn hàng từ {voucher.MinOrderAmount:N0} VNĐ trở lên!" 
                });
            }

            decimal discount = 0;
            if (voucher.DiscountAmount.HasValue)
            {
                discount = voucher.DiscountAmount.Value;
            }
            else if (voucher.DiscountPercent.HasValue)
            {
                discount = orderTotal * voucher.DiscountPercent.Value / 100;
            }

            if (discount > orderTotal)
            {
                discount = orderTotal;
            }

            return Json(new {
                success = true,
                message = $"Áp dụng mã {voucher.Code} thành công! Bạn được giảm {discount:N0} VNĐ.",
                voucherId = voucher.VoucherId,
                discount = discount
            });
        }
    }
}

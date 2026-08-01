using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Models;

namespace WebQuanAo.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ProductController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Product/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.ProductVariants)
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
            {
                return NotFound();
            }

            // Lấy các sản phẩm liên quan cùng danh mục
            ViewBag.RelatedProducts = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Where(p => p.CategoryId == product.CategoryId && p.ProductId != id && p.IsActive)
                .Take(4)
                .ToListAsync();

            // Lấy danh sách đánh giá
            var reviews = await _context.ProductReviews
                .Include(r => r.User)
                .Where(r => r.ProductId == id)
                .OrderByDescending(r => r.CreatedDate)
                .ToListAsync();

            ViewBag.Reviews = reviews;

            // Lấy danh sách Vouchers đang hoạt động để gợi ý cho khách hàng
            ViewBag.ActiveVouchers = await _context.Vouchers
                .Where(v => v.IsActive && v.ExpiryDate >= DateTime.Now && v.Stock > 0)
                .ToListAsync();

            return View(product);
        }

        // POST: /Product/SubmitReview
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(int productId, int rating, string comment)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                // Chưa đăng nhập thì chuyển hướng đăng nhập
                return RedirectToAction("Login", "Account");
            }

            if (rating < 1 || rating > 5)
            {
                ModelState.AddModelError("", "Đánh giá số sao không hợp lệ");
                return RedirectToAction("Details", new { id = productId });
            }

            var review = new ProductReview
            {
                ProductId = productId,
                UserId = userId.Value,
                Rating = rating,
                Comment = comment,
                CreatedDate = DateTime.Now
            };

            _context.ProductReviews.Add(review);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", new { id = productId });
        }

        // GET: /Product/GetSearchSuggestions?q=...
        [HttpGet]
        public async Task<IActionResult> GetSearchSuggestions(string q)
        {
            if (string.IsNullOrEmpty(q) || q.Trim().Length < 1)
            {
                return Json(new List<object>());
            }

            var query = q.Trim().ToLower();

            var suggestions = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Where(p => p.IsActive && (p.Name.ToLower().Contains(query) || (p.Description != null && p.Description.ToLower().Contains(query)) || p.Category.Name.ToLower().Contains(query) || p.Brand.Name.ToLower().Contains(query)))
                .Take(6)
                .Select(p => new
                {
                    productId = p.ProductId,
                    name = p.Name,
                    price = p.Price,
                    discountPrice = p.DiscountPrice,
                    imageUrl = p.ImageUrl
                })
                .ToListAsync();

            return Json(suggestions);
        }

        // GET: /Product/CheckStock?productId=5&size=M&color=Trang
        [HttpGet]
        public async Task<IActionResult> CheckStock(int productId, string size, string color)
        {
            var variant = await _context.ProductVariants
                .FirstOrDefaultAsync(v => v.ProductId == productId && v.Size == size && v.Color == color);

            return Json(new { stock = variant?.StockQuantity ?? 0 });
        }
    }
}

using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Models;

namespace WebQuanAo.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index(
            int? categoryId, 
            int? brandId, 
            decimal? minPrice, 
            decimal? maxPrice, 
            string? size, 
            string? color, 
            string? searchString, 
            string? sortBy,
            int page = 1)
        {
            // Lấy danh sách danh mục và thương hiệu để hiển thị bộ lọc
            var categories = await _context.Categories.ToListAsync();
            var brands = await _context.Brands.ToListAsync();
            var activeVouchers = await _context.Vouchers
                .Where(v => v.IsActive && v.ExpiryDate >= DateTime.Now && v.Stock > 0)
                .ToListAsync();

            ViewBag.Categories = categories;
            ViewBag.Brands = brands;
            ViewBag.ActiveVouchers = activeVouchers;

            ViewBag.SelectedCategoryId = categoryId;
            ViewBag.SelectedBrandId = brandId;
            ViewBag.MinPrice = minPrice;
            ViewBag.MaxPrice = maxPrice;
            ViewBag.SelectedSize = size;
            ViewBag.SelectedColor = color;
            ViewBag.SearchString = searchString;
            ViewBag.SortBy = sortBy;

            // Truy vấn gốc
            var productsQuery = _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.ProductVariants)
                .Where(p => p.IsActive);

            // Áp dụng bộ lọc danh mục
            if (categoryId.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.CategoryId == categoryId.Value);
            }

            // Áp dụng bộ lọc thương hiệu
            if (brandId.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.BrandId == brandId.Value);
            }

            // Áp dụng lọc giá
            if (minPrice.HasValue)
            {
                productsQuery = productsQuery.Where(p => (p.DiscountPrice ?? p.Price) >= minPrice.Value);
            }
            if (maxPrice.HasValue)
            {
                productsQuery = productsQuery.Where(p => (p.DiscountPrice ?? p.Price) <= maxPrice.Value);
            }

            // Áp dụng lọc kích thước (lọc qua bảng ProductVariants)
            if (!string.IsNullOrEmpty(size))
            {
                var productIdsWithSize = _context.ProductVariants
                    .Where(v => v.Size == size)
                    .Select(v => v.ProductId);
                productsQuery = productsQuery.Where(p => productIdsWithSize.Contains(p.ProductId));
            }

            // Áp dụng lọc màu sắc (lọc qua bảng ProductVariants)
            if (!string.IsNullOrEmpty(color))
            {
                var productIdsWithColor = _context.ProductVariants
                    .Where(v => v.Color == color)
                    .Select(v => v.ProductId);
                productsQuery = productsQuery.Where(p => productIdsWithColor.Contains(p.ProductId));
            }

            // Tìm kiếm văn bản
            if (!string.IsNullOrEmpty(searchString))
            {
                productsQuery = productsQuery.Where(p => 
                    p.Name.Contains(searchString) || 
                    (p.Description != null && p.Description.Contains(searchString)) ||
                    p.Category.Name.Contains(searchString) ||
                    p.Brand.Name.Contains(searchString)
                );
            }

            List<Product> products;

            if (sortBy == "bestseller")
            {
                // Lấy danh sách ProductId sắp xếp theo tổng số lượng bán được
                var bestsellerIds = await _context.OrderDetails
                    .GroupBy(od => od.ProductId)
                    .OrderByDescending(g => g.Sum(od => od.Quantity))
                    .Select(g => g.Key)
                    .ToListAsync();

                var allProducts = await productsQuery.OrderByDescending(p => p.ProductId).ToListAsync();
                products = allProducts
                    .OrderByDescending(p => {
                        var idx = bestsellerIds.IndexOf(p.ProductId);
                        return idx >= 0 ? bestsellerIds.Count - idx : -1;
                    })
                    .ToList();
            }
            else if (sortBy == "featured")
            {
                // Sắp xếp theo số lượng đánh giá (sản phẩm được đánh giá nhiều = nổi bật)
                var featuredIds = await _context.ProductReviews
                    .GroupBy(r => r.ProductId)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .ToListAsync();

                var allProducts = await productsQuery.OrderByDescending(p => p.ProductId).ToListAsync();
                products = allProducts
                    .OrderByDescending(p => {
                        var idx = featuredIds.IndexOf(p.ProductId);
                        return idx >= 0 ? featuredIds.Count - idx : -1;
                    })
                    .ToList();
            }
            else
            {
                switch (sortBy)
                {
                    case "sale":
                        // Chỉ hiển thị sản phẩm đang có khuyến mãi, sắp xếp theo mức giảm cao nhất
                        productsQuery = productsQuery
                            .Where(p => p.DiscountPrice.HasValue)
                            .OrderByDescending(p => p.Price - p.DiscountPrice!.Value);
                        break;
                    case "price_asc":
                        productsQuery = productsQuery.OrderBy(p => p.DiscountPrice ?? p.Price);
                        break;
                    case "price_desc":
                        productsQuery = productsQuery.OrderByDescending(p => p.DiscountPrice ?? p.Price);
                        break;
                    case "newest":
                    default:
                        productsQuery = productsQuery.OrderByDescending(p => p.ProductId);
                        break;
                }
                products = await productsQuery.ToListAsync();
            }

            // Lấy 4 sản phẩm nổi bật làm Banner
            ViewBag.FeaturedProducts = products.Take(4).ToList();

            // Phân trang (9 sản phẩm mỗi trang)
            int pageSize = 9;
            int totalProducts = products.Count;
            int totalPages = (int)Math.Ceiling((double)totalProducts / pageSize);

            if (page < 1) page = 1;
            if (page > totalPages && totalPages > 0) page = totalPages;

            var pagedProducts = products.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalProducts = totalProducts;
            ViewBag.PageSize = pageSize;

            return View(pagedProducts);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

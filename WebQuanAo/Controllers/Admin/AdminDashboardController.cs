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
    public class AdminDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        [Route("/Admin")]
        [Route("/Admin/Index")]
        public async Task<IActionResult> Index()
        {
            var currentYear = DateTime.Now.Year;
            var currentMonth = DateTime.Now.Month;

            ViewBag.TotalProducts = await _context.Products.CountAsync();
            ViewBag.TotalOrders = await _context.Orders.CountAsync();
            
            var today = DateTime.Today;
            ViewBag.TodayRevenue = await _context.Orders
                .Where(o => o.OrderDate.Date == today && o.Status != "Cancelled")
                .SumAsync(o => (decimal?)o.FinalAmount) ?? 0;

            var monthRevenue = await _context.Orders
                .Where(o => o.OrderDate.Year == currentYear && o.OrderDate.Month == currentMonth && o.Status != "Cancelled")
                .SumAsync(o => (decimal?)o.FinalAmount) ?? 0;
            ViewBag.CurrentMonthRevenue = monthRevenue;

            var recentOrders = await _context.Orders
                .Include(o => o.User)
                .OrderByDescending(o => o.OrderDate)
                .Take(5)
                .ToListAsync();

            ViewBag.TotalCustomers = await _context.Users.CountAsync();
            
            var topProducts = await _context.OrderDetails
                .Include(od => od.Product)
                .Where(od => od.Product != null)
                .GroupBy(od => new { od.ProductId, ProductName = od.Product!.Name })
                .Select(g => new { 
                    ProductName = g.Key.ProductName, 
                    QtySold = g.Sum(od => od.Quantity), 
                    TotalRevenue = g.Sum(od => od.Price * od.Quantity) 
                })
                .OrderByDescending(x => x.QtySold)
                .Take(5)
                .ToListAsync();
            ViewBag.TopProducts = topProducts;

            var monthlyRevenues = new decimal[12];
            decimal bestRev = -1, worstRev = decimal.MaxValue;
            int bestMonth = 1, worstMonth = 1;

            for (int i = 1; i <= 12; i++)
            {
                decimal rev = await _context.Orders
                    .Where(o => o.OrderDate.Year == currentYear && o.OrderDate.Month == i && o.Status != "Cancelled")
                    .SumAsync(o => (decimal?)o.FinalAmount) ?? 0;
                monthlyRevenues[i - 1] = rev;
                
                if (rev > bestRev) { bestRev = rev; bestMonth = i; }
                if (rev < worstRev) { worstRev = rev; worstMonth = i; }
            }

            ViewBag.MonthlyRevenues = monthlyRevenues;
            ViewBag.BestMonth = bestMonth;
            ViewBag.BestMonthRevenue = bestRev == -1 ? 0 : bestRev;
            ViewBag.WorstMonth = worstMonth;
            ViewBag.WorstMonthRevenue = worstRev == decimal.MaxValue ? 0 : worstRev;
            
            return View("~/Views/Admin/Index.cshtml", recentOrders);
        }

        [HttpGet]
        public async Task<IActionResult> SeedData()
        {
            try
            {
                // Xóa toàn bộ dữ liệu (trừ Users và Roles nếu có)
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM OrderDetails");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM Orders");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM ProductPriceHistories");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM ProductVariants");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM CustomerBehaviors");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM Products");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM Brands");
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM Categories");

                // Tạo Categories
                var categories = new[]
                {
                    new Category { Name = "Áo thun", Description = "Áo thun nam nữ" },
                    new Category { Name = "Áo sơ mi", Description = "Áo sơ mi thanh lịch" },
                    new Category { Name = "Quần Jean", Description = "Quần jean thời trang" },
                    new Category { Name = "Áo khoác", Description = "Áo khoác mùa đông" },
                    new Category { Name = "Váy đầm", Description = "Váy đầm dạo phố" }
                };
                await _context.Categories.AddRangeAsync(categories);
                await _context.SaveChangesAsync();

                // Tạo Brands
                var brands = new[]
                {
                    new Brand { Name = "Zara" },
                    new Brand { Name = "H&M" },
                    new Brand { Name = "Uniqlo" },
                    new Brand { Name = "Mango" },
                    new Brand { Name = "Antigravity Local" }
                };
                await _context.Brands.AddRangeAsync(brands);
                await _context.SaveChangesAsync();

                // Tạo 100 Products
                var rand = new Random();
                var imageList = new[]
                {
                    "https://images.unsplash.com/photo-1521572163474-6864f9cf17ab?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1576566588028-4147f3842f27?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1583743814966-8936f5b7be1a?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1620799140408-edc6dcb6d633?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1512436991641-6745cdb1723f?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1489987707023-af619e71ec26?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1591047139829-d91aecb6caea?auto=format&fit=crop&w=800&q=80",
                    "https://images.unsplash.com/photo-1618932260643-eee4a2f652a6?auto=format&fit=crop&w=800&q=80"
                };

                var adjectives = new[] { "Premium", "Classic", "Modern", "Vintage", "Basic", "Oversize", "Slim-fit", "Regular" };
                
                for (int i = 1; i <= 100; i++)
                {
                    var cat = categories[rand.Next(categories.Length)];
                    var brand = brands[rand.Next(brands.Length)];
                    var adj = adjectives[rand.Next(adjectives.Length)];
                    var image = imageList[rand.Next(imageList.Length)];
                    
                    decimal costPrice = rand.Next(10, 30) * 10000;
                    decimal price = costPrice + rand.Next(5, 20) * 10000;
                    
                    var product = new Product
                    {
                        Name = $"{adj} {cat.Name} {brand.Name} Model {i}",
                        Description = $"Sản phẩm {cat.Name} mang thương hiệu {brand.Name} thiết kế theo phong cách {adj}. Rất thoải mái và thời trang.",
                        Price = price,
                        CostPrice = costPrice,
                        DiscountPrice = rand.Next(0, 3) == 0 ? price - 50000 : (decimal?)null,
                        ImageUrl = image,
                        CategoryId = cat.CategoryId,
                        BrandId = brand.BrandId,
                        CreatedDate = DateTime.Now.AddDays(-rand.Next(1, 100)),
                        IsActive = true
                    };
                    await _context.Products.AddAsync(product);
                    await _context.SaveChangesAsync();

                    // Thêm variants
                    var sizes = new[] { "S", "M", "L", "XL" };
                    var colors = new[] { "Trắng", "Đen", "Xám", "Xanh Navy", "Be" };
                    int varCount = rand.Next(2, 6);
                    for (int v = 0; v < varCount; v++)
                    {
                        var variant = new ProductVariant
                        {
                            ProductId = product.ProductId,
                            Size = sizes[rand.Next(sizes.Length)],
                            Color = colors[rand.Next(colors.Length)],
                            StockQuantity = rand.Next(10, 100)
                        };
                        await _context.ProductVariants.AddAsync(variant);
                    }
                }
                await _context.SaveChangesAsync();

                return Content("Data Seeding Success! Created 100 random products with realistic images.");
            }
            catch (Exception ex)
            {
                return Content($"Error: {ex.Message}");
            }
        }

        [HttpGet]
        public IActionResult Chat()
        {
            return View("~/Views/Admin/Chat.cshtml");
        }
    }
}

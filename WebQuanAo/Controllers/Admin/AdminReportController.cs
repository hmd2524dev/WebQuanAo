using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Filters;

namespace WebQuanAo.Controllers.Admin
{
    [CustomAuthorize("Admin")]
    [Route("Admin/[action]")]
    public class AdminReportController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminReportController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> RevenueReport(int? month, int? year)
        {
            var selectedMonth = month ?? DateTime.Now.Month;
            var selectedYear = year ?? DateTime.Now.Year;

            ViewBag.SelectedMonth = selectedMonth;
            ViewBag.SelectedYear = selectedYear;

            var orders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                        .ThenInclude(p => p.Category)
                .Where(o => o.Status != "Cancelled" && o.OrderDate.Year == selectedYear && o.OrderDate.Month == selectedMonth)
                .ToListAsync();

            var productSales = orders
                .SelectMany(o => o.OrderDetails)
                .GroupBy(od => new { od.ProductId, ProductName = od.Product != null ? od.Product.Name : "Sản phẩm đã xóa" })
                .Select(g => new {
                    ProductId = g.Key.ProductId,
                    ProductName = g.Key.ProductName,
                    QuantitySold = g.Sum(od => od.Quantity),
                    Revenue = g.Sum(od => od.Quantity * od.Price)
                })
                .OrderByDescending(x => x.QuantitySold)
                .ToList();
            ViewBag.ProductSales = productSales;

            decimal onlineRevenue = orders.Where(o => o.SalesChannel == "Online").Sum(o => o.FinalAmount);
            decimal counterRevenue = orders.Where(o => o.SalesChannel == "Counter").Sum(o => o.FinalAmount);
            int onlineCount = orders.Count(o => o.SalesChannel == "Online");
            int counterCount = orders.Count(o => o.SalesChannel == "Counter");

            ViewBag.OnlineRevenue = onlineRevenue;
            ViewBag.CounterRevenue = counterRevenue;
            ViewBag.OnlineCount = onlineCount;
            ViewBag.CounterCount = counterCount;

            decimal totalRevenue = onlineRevenue + counterRevenue;
            decimal totalCost = orders.SelectMany(o => o.OrderDetails).Sum(od => od.CostPrice * od.Quantity);
            decimal totalProfit = totalRevenue - totalCost;

            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalCost = totalCost;
            ViewBag.TotalProfit = totalProfit;

            var yearOrders = await _context.Orders
                .Where(o => o.Status != "Cancelled" && o.OrderDate.Year == selectedYear)
                .GroupBy(o => o.OrderDate.Month)
                .Select(g => new {
                    Month = g.Key,
                    Revenue = g.Sum(o => o.FinalAmount)
                })
                .ToListAsync();

            decimal[] monthlyRevenues = new decimal[12];
            foreach (var item in yearOrders)
            {
                if (item.Month >= 1 && item.Month <= 12)
                {
                    monthlyRevenues[item.Month - 1] = item.Revenue;
                }
            }
            ViewBag.MonthlyRevenues = monthlyRevenues;

            var categorySales = orders
                .SelectMany(o => o.OrderDetails)
                .Where(od => od.Product != null && od.Product.Category != null)
                .GroupBy(od => od.Product.Category.Name)
                .Select(g => new {
                    CategoryName = g.Key,
                    Revenue = g.Sum(od => od.Quantity * od.Price),
                    QuantitySold = g.Sum(od => od.Quantity)
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();
            ViewBag.CategorySales = categorySales;

            var paymentMethodSales = orders
                .GroupBy(o => o.PaymentMethod ?? "Khác")
                .Select(g => new {
                    Method = g.Key,
                    Revenue = g.Sum(o => o.FinalAmount),
                    OrderCount = g.Count()
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();
            ViewBag.PaymentMethodSales = paymentMethodSales;

            ViewBag.MonthlyOrders = orders.OrderByDescending(o => o.OrderDate).ToList();

            return View("~/Views/Admin/RevenueReport.cshtml");
        }

        [HttpGet]
        public async Task<IActionResult> BehaviorReport()
        {
            var behaviors = await _context.CustomerBehaviors
                .Include(cb => cb.User)
                .Include(cb => cb.Product)
                .OrderByDescending(cb => cb.CreatedDate)
                .Take(100)
                .ToListAsync();

            var totalClicks = await _context.CustomerBehaviors.CountAsync(cb => cb.ActionType == "Click");
            var totalViewSeconds = await _context.CustomerBehaviors
                .Where(cb => cb.ActionType == "ViewTime")
                .SumAsync(cb => cb.ActionValue);
            var totalAddtoCarts = await _context.CustomerBehaviors.CountAsync(cb => cb.ActionType == "AddToCart");

            ViewBag.TotalClicks = totalClicks;
            ViewBag.TotalViewTime = totalViewSeconds;
            ViewBag.TotalAddtoCarts = totalAddtoCarts;

            var topClicked = await _context.CustomerBehaviors
                .Where(cb => cb.ActionType == "Click" && cb.Product != null)
                .GroupBy(cb => new { cb.ProductId, ProductName = cb.Product.Name })
                .Select(g => new { ProductName = g.Key.ProductName, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .Take(10).ToListAsync();
            ViewBag.TopClicked = topClicked;

            var topViewed = await _context.CustomerBehaviors
                .Where(cb => cb.ActionType == "ViewTime" && cb.Product != null)
                .GroupBy(cb => new { cb.ProductId, ProductName = cb.Product.Name })
                .Select(g => new { ProductName = g.Key.ProductName, TotalSeconds = g.Sum(x => x.ActionValue) })
                .OrderByDescending(g => g.TotalSeconds)
                .Take(10).ToListAsync();
            ViewBag.TopViewed = topViewed;

            var topAdded = await _context.CustomerBehaviors
                .Where(cb => cb.ActionType == "AddToCart" && cb.Product != null)
                .GroupBy(cb => new { cb.ProductId, ProductName = cb.Product.Name })
                .Select(g => new { ProductName = g.Key.ProductName, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .Take(10).ToListAsync();
            ViewBag.TopAdded = topAdded;

            return View("~/Views/Admin/BehaviorReport.cshtml", behaviors);
        }
    }
}

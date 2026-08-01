using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebQuanAo.Data;
using WebQuanAo.Filters;

namespace WebQuanAo.Controllers.Admin
{
    [CustomAuthorize("Admin", "Employee")]
    [Route("Admin/[action]")]
    public class AdminInventoryController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminInventoryController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Inventory()
        {
            var variants = await _context.ProductVariants
                .Include(pv => pv.Product)
                    .ThenInclude(p => p.Category)
                .Include(pv => pv.Product)
                    .ThenInclude(p => p.Brand)
                .OrderBy(pv => pv.StockQuantity)
                .ToListAsync();

            return View("~/Views/Admin/Inventory.cshtml", variants);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStock(int id, int newQuantity)
        {
            var variant = await _context.ProductVariants.FindAsync(id);
            if (variant == null)
            {
                return NotFound();
            }

            if (newQuantity >= 0)
            {
                variant.StockQuantity = newQuantity;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã cập nhật số lượng tồn kho thành công!";
            }

            return RedirectToAction("Inventory");
        }
    }
}

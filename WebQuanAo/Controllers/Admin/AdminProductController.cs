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
    public class AdminProductController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminProductController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> ProductsList(string? searchString)
        {
            var query = _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.ProductVariants)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                var term = searchString.Trim().ToLower();
                query = query.Where(p => p.Name.ToLower().Contains(term)
                                      || (p.Description != null && p.Description.ToLower().Contains(term))
                                      || (p.Category != null && p.Category.Name.ToLower().Contains(term))
                                      || (p.Brand != null && p.Brand.Name.ToLower().Contains(term)));
            }

            var products = await query.OrderByDescending(p => p.ProductId).ToListAsync();
            ViewBag.SearchString = searchString;
            return View("~/Views/Admin/ProductsList.cshtml", products);
        }

        [HttpGet]
        public async Task<IActionResult> GetProductSuggestions(string q)
        {
            if (string.IsNullOrEmpty(q))
            {
                return Json(new System.Collections.Generic.List<object>());
            }

            var term = q.Trim().ToLower();
            var suggestions = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Where(p => p.Name.ToLower().Contains(term)
                         || (p.Description != null && p.Description.ToLower().Contains(term))
                         || (p.Category != null && p.Category.Name.ToLower().Contains(term))
                         || (p.Brand != null && p.Brand.Name.ToLower().Contains(term)))
                .Select(p => new {
                    productId = p.ProductId,
                    name = p.Name,
                    category = p.Category != null ? p.Category.Name : "",
                    brand = p.Brand != null ? p.Brand.Name : "",
                    imageUrl = p.ImageUrl
                })
                .Take(8)
                .ToListAsync();

            return Json(suggestions);
        }

        [HttpGet]
        public async Task<IActionResult> CreateProduct()
        {
            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Brands = await _context.Brands.ToListAsync();
            return View("~/Views/Admin/CreateProduct.cshtml", new Product());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(Product product, string? NewCategoryName, string? NewBrandName)
        {
            if (!string.IsNullOrWhiteSpace(NewCategoryName))
            {
                ModelState.Remove("CategoryId");
                var newCat = new Category { Name = NewCategoryName.Trim() };
                _context.Categories.Add(newCat);
                await _context.SaveChangesAsync();
                product.CategoryId = newCat.CategoryId;
            }

            if (!string.IsNullOrWhiteSpace(NewBrandName))
            {
                ModelState.Remove("BrandId");
                var newBrand = new Brand { Name = NewBrandName.Trim() };
                _context.Brands.Add(newBrand);
                await _context.SaveChangesAsync();
                product.BrandId = newBrand.BrandId;
            }

            if (ModelState.IsValid)
            {
                product.CreatedDate = DateTime.Now;
                product.IsActive = true;

                var sizesList = string.IsNullOrEmpty(product.Sizes) 
                    ? new[] { "M" } 
                    : product.Sizes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
                
                var colorsList = string.IsNullOrEmpty(product.Colors) 
                    ? new[] { "Đen" } 
                    : product.Colors.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).ToArray();

                foreach (var size in sizesList)
                {
                    foreach (var color in colorsList)
                    {
                        product.ProductVariants.Add(new ProductVariant
                        {
                            Size = size,
                            Color = color,
                            StockQuantity = product.StockQuantity
                        });
                    }
                }

                _context.Products.Add(product);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã thêm thành công sản phẩm thời trang: {product.Name} cùng các biến thể màu sắc và kích cỡ!";
                return RedirectToAction("ProductsList");
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Brands = await _context.Brands.ToListAsync();
            return View("~/Views/Admin/CreateProduct.cshtml", product);
        }

        [HttpGet]
        public async Task<IActionResult> EditProduct(int id)
        {
            var product = await _context.Products
                .Include(p => p.ProductVariants)
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
            {
                return NotFound();
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Brands = await _context.Brands.ToListAsync();
            
            // Tải lịch sử giá để hiển thị ngay trong trang chỉnh sửa sản phẩm
            ViewBag.PriceHistories = await _context.ProductPriceHistories
                .Where(h => h.ProductId == id)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

            return View("~/Views/Admin/EditProduct.cshtml", product);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(int id, Product product, string? deletedVariantIds)
        {
            if (id != product.ProductId)
            {
                return NotFound();
            }

            ModelState.Remove("Category");
            ModelState.Remove("Brand");
            ModelState.Remove("ProductVariants");

            if (ModelState.IsValid)
            {
                try
                {
                    var existingProduct = await _context.Products
                        .Include(p => p.ProductVariants)
                        .FirstOrDefaultAsync(p => p.ProductId == id);

                    if (existingProduct == null)
                    {
                        return NotFound();
                    }

                    if (existingProduct.Price != product.Price || 
                        existingProduct.DiscountPrice != product.DiscountPrice ||
                        existingProduct.CostPrice != product.CostPrice)
                    {
                        var history = new ProductPriceHistory
                        {
                            ProductId = existingProduct.ProductId,
                            OldPrice = existingProduct.Price,
                            NewPrice = product.Price,
                            OldDiscountPrice = existingProduct.DiscountPrice,
                            NewDiscountPrice = product.DiscountPrice,
                            OldCostPrice = existingProduct.CostPrice,
                            NewCostPrice = product.CostPrice,
                            ChangedAt = DateTime.Now,
                            ChangedBy = HttpContext.Session.GetString("UserName") ?? "Admin"
                        };
                        _context.ProductPriceHistories.Add(history);
                    }

                    existingProduct.Name = product.Name;
                    existingProduct.Description = product.Description;
                    existingProduct.Price = product.Price;
                    existingProduct.DiscountPrice = product.DiscountPrice;
                    existingProduct.CostPrice = product.CostPrice;
                    existingProduct.ImageUrl = product.ImageUrl;
                    existingProduct.CategoryId = product.CategoryId;
                    existingProduct.BrandId = product.BrandId;
                    existingProduct.IsActive = product.IsActive;

                    var idsToDelete = !string.IsNullOrEmpty(deletedVariantIds)
                        ? deletedVariantIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList()
                        : new List<int>();

                    foreach (var varId in idsToDelete)
                    {
                        var variantToDelete = existingProduct.ProductVariants
                            .FirstOrDefault(pv => pv.VariantId == varId);
                        if (variantToDelete != null)
                        {
                            _context.ProductVariants.Remove(variantToDelete);
                        }
                    }

                    if (product.ProductVariants != null && product.ProductVariants.Any())
                    {
                        foreach (var submittedVariant in product.ProductVariants)
                        {
                            if (submittedVariant.VariantId > 0 && idsToDelete.Contains(submittedVariant.VariantId))
                            {
                                continue;
                            }

                            if (submittedVariant.VariantId > 0)
                            {
                                var existingVariant = existingProduct.ProductVariants
                                    .FirstOrDefault(pv => pv.VariantId == submittedVariant.VariantId);
                                if (existingVariant != null)
                                {
                                    existingVariant.StockQuantity = submittedVariant.StockQuantity;
                                    if (!string.IsNullOrWhiteSpace(submittedVariant.Size)) existingVariant.Size = submittedVariant.Size;
                                    if (!string.IsNullOrWhiteSpace(submittedVariant.Color)) existingVariant.Color = submittedVariant.Color;
                                }
                            }
                            else
                            {
                                var isDuplicate = existingProduct.ProductVariants
                                    .Any(pv => pv.Size.Equals(submittedVariant.Size, StringComparison.OrdinalIgnoreCase) 
                                            && pv.Color.Equals(submittedVariant.Color, StringComparison.OrdinalIgnoreCase));
                                
                                if (!isDuplicate)
                                {
                                    existingProduct.ProductVariants.Add(new ProductVariant
                                    {
                                        Size = submittedVariant.Size,
                                        Color = submittedVariant.Color,
                                        StockQuantity = submittedVariant.StockQuantity
                                    });
                                }
                            }
                        }
                    }

                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Đã cập nhật thành công sản phẩm: {product.Name} cùng các biến thể!";
                    return RedirectToAction("ProductsList");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Lỗi khi cập nhật sản phẩm: {ex.Message}";
                }
            }
            else
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                TempData["Error"] = $"Dữ liệu nhập không hợp lệ: {errors}";
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Brands = await _context.Brands.ToListAsync();
            ViewBag.PriceHistories = await _context.ProductPriceHistories
                .Where(h => h.ProductId == id)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

            return View("~/Views/Admin/EditProduct.cshtml", product);
        }

        [HttpGet]
        public async Task<IActionResult> ProductPriceHistory(int id)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductId == id);
            if (product == null)
            {
                return NotFound();
            }

            var histories = await _context.ProductPriceHistories
                .Where(h => h.ProductId == id)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

            ViewBag.ProductName = product.Name;
            return View("~/Views/Admin/ProductPriceHistory.cshtml", histories);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            try
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã xóa thành công sản phẩm: {product.Name}";
            }
            catch (Exception)
            {
                TempData["Error"] = "Không thể xóa sản phẩm này vì nó đang liên kết với các đơn đặt hàng cũ. Bạn có thể chuyển thuộc tính hoạt động (IsActive) thành False để ẩn sản phẩm đi!";
            }

            return RedirectToAction("ProductsList");
        }
    }
}

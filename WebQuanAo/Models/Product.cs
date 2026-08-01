using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebQuanAo.Models
{
    public class Product
    {
        [Key]
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Tên sản phẩm không được để trống")]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required(ErrorMessage = "Giá sản phẩm không được để trống")]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Giá phải lớn hơn 0")]
        public decimal Price { get; set; }

        [Required(ErrorMessage = "Giá vốn không được để trống")]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue, ErrorMessage = "Giá vốn không được âm")]
        public decimal CostPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountPrice { get; set; }

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [ForeignKey("CategoryId")]
        [ValidateNever]
        public Category? Category { get; set; }

        [Required]
        public int BrandId { get; set; }

        [ForeignKey("BrandId")]
        [ValidateNever]
        public Brand? Brand { get; set; }

        public DateTime CreatedDate { get; set; } = DateTime.Now;

        public bool IsActive { get; set; } = true;

        [ValidateNever]
        public virtual ICollection<ProductVariant> ProductVariants { get; set; } = new List<ProductVariant>();

        private string? _sizes;
        [NotMapped]
        public string Sizes
        {
            get => _sizes ?? string.Join(",", ProductVariants.Select(pv => pv.Size).Distinct());
            set => _sizes = value;
        }

        private string? _colors;
        [NotMapped]
        public string Colors
        {
            get => _colors ?? string.Join(",", ProductVariants.Select(pv => pv.Color).Distinct());
            set => _colors = value;
        }

        private int? _stockQuantity;
        [NotMapped]
        public int StockQuantity
        {
            get => _stockQuantity ?? ProductVariants.Sum(pv => pv.StockQuantity);
            set => _stockQuantity = value;
        }
    }
}

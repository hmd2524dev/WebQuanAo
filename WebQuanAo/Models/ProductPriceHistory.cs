using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebQuanAo.Models
{
    public class ProductPriceHistory
    {
        [Key]
        public int HistoryId { get; set; }

        [Required]
        public int ProductId { get; set; }

        [ForeignKey("ProductId")]
        public Product? Product { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OldPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal NewPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? OldDiscountPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? NewDiscountPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? OldCostPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? NewCostPrice { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.Now;
        
        public string? ChangedBy { get; set; }
    }
}

using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebQuanAo.Models
{
    public class Voucher
    {
        [Key]
        public int VoucherId { get; set; }

        [Required(ErrorMessage = "Mã voucher không được để trống")]
        [StringLength(50)]
        public string Code { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountAmount { get; set; } // Giảm theo số tiền cố định

        public int? DiscountPercent { get; set; } // Giảm theo %

        [Column(TypeName = "decimal(18,2)")]
        public decimal MinOrderAmount { get; set; } = 0; // Giá trị đơn hàng tối thiểu

        [Required(ErrorMessage = "Hạn sử dụng không được để trống")]
        public DateTime ExpiryDate { get; set; }

        public int Stock { get; set; } = 50;

        public bool IsActive { get; set; } = true;
    }
}

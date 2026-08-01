using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebQuanAo.Models
{
    public class Order
    {
        [Key]
        public int OrderId { get; set; }

        [Required]
        public int UserId { get; set; }

        [ForeignKey("UserId")]
        public User? User { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.Now;

        public int? VoucherId { get; set; }

        [ForeignKey("VoucherId")]
        public Voucher? Voucher { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal FinalAmount { get; set; }

        [Required(ErrorMessage = "Tên người nhận không được để trống")]
        [StringLength(100)]
        public string ReceiverName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số điện thoại nhận hàng không được để trống")]
        [StringLength(15)]
        public string ReceiverPhone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Địa chỉ nhận hàng không được để trống")]
        [StringLength(250)]
        public string ShippingAddress { get; set; } = string.Empty;

        [StringLength(50)]
        public string PaymentMethod { get; set; } = "COD"; // COD, Bank, etc.

        [StringLength(50)]
        public string Status { get; set; } = "Pending"; // Pending, Processing, Shipped, Cancelled, Completed

        [StringLength(50)]
        public string SalesChannel { get; set; } = "Online"; // Online, Counter

        public int? GhnDistrictId { get; set; }

        [StringLength(50)]
        public string? GhnWardCode { get; set; }

        [StringLength(100)]
        public string? GhnOrderCode { get; set; }

        public ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
    }
}

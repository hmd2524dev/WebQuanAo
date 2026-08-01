using System;
using System.ComponentModel.DataAnnotations;

namespace WebQuanAo.Models
{
    public class User
    {
        [Key]
        public int UserId { get; set; }

        [Required(ErrorMessage = "Họ tên không được để trống")]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email không được để trống")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu không được để trống")]
        [StringLength(255)]
        public string PasswordHash { get; set; } = string.Empty;

        [StringLength(15)]
        public string? Phone { get; set; }

        [StringLength(250)]
        public string? Address { get; set; }

        [StringLength(20)]
        public string Role { get; set; } = "Customer"; // Admin, Employee, Customer

        public int LoyaltyPoints { get; set; } = 0;

        [StringLength(50)]
        public string VipLevel { get; set; } = "Thường";

        public bool IsLocked { get; set; } = false;

        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}

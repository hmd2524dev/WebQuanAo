using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebQuanAo.Models
{
    public class CustomerBehavior
    {
        [Key]
        public int BehaviorId { get; set; }

        public int? UserId { get; set; }

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }

        [Required]
        [StringLength(100)]
        public string SessionId { get; set; } = string.Empty;

        [Required]
        public int ProductId { get; set; }

        [ForeignKey("ProductId")]
        public virtual Product? Product { get; set; }

        [Required]
        [StringLength(50)]
        public string ActionType { get; set; } = string.Empty; // 'Click', 'ViewTime', 'AddToCart'

        [Required]
        public int ActionValue { get; set; } // seconds for ViewTime, 1 for others

        [Required]
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}

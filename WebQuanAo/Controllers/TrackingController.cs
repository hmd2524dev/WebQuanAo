using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using WebQuanAo.Data;
using WebQuanAo.Models;

namespace WebQuanAo.Controllers
{
    public class TrackingController : Controller
    {
        private readonly ApplicationDbContext _context;

        public TrackingController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> LogBehavior([FromBody] BehaviorLogModel model)
        {
            if (model == null || model.ProductId <= 0 || string.IsNullOrEmpty(model.ActionType))
            {
                return BadRequest("Invalid telemetry data");
            }

            // Lấy UserId từ Session nếu người dùng đã đăng nhập
            var sessionUserId = HttpContext.Session.GetInt32("UserId");

            var behavior = new CustomerBehavior
            {
                UserId = sessionUserId,
                SessionId = model.VisitorId ?? HttpContext.Session.Id ?? "Unknown",
                ProductId = model.ProductId,
                ActionType = model.ActionType,
                ActionValue = model.ActionValue,
                CreatedDate = DateTime.Now
            };

            _context.CustomerBehaviors.Add(behavior);
            await _context.SaveChangesAsync();

            return Ok(new { success = true });
        }
    }

    public class BehaviorLogModel
    {
        public string? VisitorId { get; set; }
        public int ProductId { get; set; }
        public string ActionType { get; set; } = string.Empty;
        public int ActionValue { get; set; }
    }
}

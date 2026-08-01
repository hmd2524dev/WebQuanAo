using System;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using WebQuanAo.Services;

namespace WebQuanAo.Controllers
{
    public class GhnController : Controller
    {
        private readonly GhnService _ghnService;

        public GhnController(GhnService ghnService)
        {
            _ghnService = ghnService;
        }

        // GET: /Ghn/GetProvinces
        [HttpGet]
        public async Task<IActionResult> GetProvinces()
        {
            try
            {
                var data = await _ghnService.GetProvincesAsync();
                return Json(new { success = true, data = data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // GET: /Ghn/GetDistricts
        [HttpGet]
        public async Task<IActionResult> GetDistricts(int provinceId)
        {
            try
            {
                var data = await _ghnService.GetDistrictsAsync(provinceId);
                return Json(new { success = true, data = data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // GET: /Ghn/GetWards
        [HttpGet]
        public async Task<IActionResult> GetWards(int districtId)
        {
            try
            {
                var data = await _ghnService.GetWardsAsync(districtId);
                return Json(new { success = true, data = data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // GET: /Ghn/CalculateFee
        [HttpGet]
        public async Task<IActionResult> CalculateFee(int toDistrictId, string toWardCode)
        {
            try
            {
                var fee = await _ghnService.CalculateFeeAsync(toDistrictId, toWardCode);
                return Json(new { success = true, fee = fee });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, fee = 30000, message = ex.Message });
            }
        }

        // GET: /Ghn/PrintOrder
        [HttpGet]
        public async Task<IActionResult> PrintOrder(string orderCode)
        {
            if (string.IsNullOrEmpty(orderCode))
            {
                return BadRequest("Mã vận đơn không hợp lệ.");
            }

            var token = await _ghnService.GetPrintTokenAsync(orderCode);
            if (string.IsNullOrEmpty(token))
            {
                return BadRequest("Không thể tạo token in ấn từ GHN.");
            }

            // Chuyển hướng trình duyệt đến link in ấn của GHN Sandbox
            var printUrl = $"https://dev-online-gateway.ghn.vn/a5/public-api/printA5?token={token}";
            return Redirect(printUrl);
        }
    }
}

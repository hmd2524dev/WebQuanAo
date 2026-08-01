using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using WebQuanAo.Models;

namespace WebQuanAo.Services
{
    public class GhnService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly string _token;
        private readonly int _fromDistrictId;
        private readonly string _fromWardCode;
        private readonly string _fromPhone;
        private readonly string _fromName;
        private readonly string _fromAddress;
        private int? _cachedShopId;

        public GhnService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            
            var ghnSection = _configuration.GetSection("GHN");
            _token = ghnSection["Token"] ?? "";
            var baseUrl = ghnSection["BaseUrl"] ?? "https://dev-online-gateway.ghn.vn/shiip/public-api/";
            
            _httpClient.BaseAddress = new Uri(baseUrl);
            _httpClient.DefaultRequestHeaders.Accept.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _httpClient.DefaultRequestHeaders.Add("Token", _token);

            if (!int.TryParse(ghnSection["FromDistrictId"], out _fromDistrictId))
            {
                _fromDistrictId = 1444; // Default to Quận 3, TP.HCM
            }
            _fromWardCode = ghnSection["FromWardCode"] ?? "20314";
            _fromPhone = ghnSection["FromPhone"] ?? "0986345564";
            _fromName = ghnSection["FromName"] ?? "HOMME Store";
            _fromAddress = ghnSection["FromAddress"] ?? "Kênh Nhiêu Lộc, Phường 14, Quận 3, TP. Hồ Chí Minh";
        }

        // 1. Lấy danh sách Tỉnh/Thành
        public async Task<JsonElement> GetProvincesAsync()
        {
            var response = await _httpClient.GetAsync("master-data/province");
            response.EnsureSuccessStatusCode();
            var jsonString = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(jsonString);
            return doc.RootElement.GetProperty("data").Clone();
        }

        // 2. Lấy danh sách Quận/Huyện
        public async Task<JsonElement> GetDistrictsAsync(int provinceId)
        {
            var payload = new { province_id = provinceId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync("master-data/district", content);
            response.EnsureSuccessStatusCode();
            var jsonString = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(jsonString);
            return doc.RootElement.GetProperty("data").Clone();
        }

        // 3. Lấy danh sách Phường/Xã
        public async Task<JsonElement> GetWardsAsync(int districtId)
        {
            var payload = new { district_id = districtId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync("master-data/ward", content);
            response.EnsureSuccessStatusCode();
            var jsonString = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(jsonString);
            return doc.RootElement.GetProperty("data").Clone();
        }

        // 4. Tính toán phí vận chuyển (Service Type = 2: Giao hàng chuẩn)
        public async Task<decimal> CalculateFeeAsync(int toDistrictId, string toWardCode, int weightGrams = 500)
        {
            try
            {
                var payload = new
                {
                    from_district_id = _fromDistrictId,
                    to_district_id = toDistrictId,
                    to_ward_code = toWardCode,
                    service_type_id = 2, // Standard shipping service type
                    weight = weightGrams,
                    length = 20,
                    width = 15,
                    height = 10
                };

                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("v2/shipping-order/fee", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errString = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"GHN API Error: {errString}");
                    return 30000; // Fallback shipping cost if API fails
                }

                var jsonString = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonString);
                var data = doc.RootElement.GetProperty("data");
                
                if (data.TryGetProperty("total", out var totalProp))
                {
                    return totalProp.GetDecimal();
                }
                return 30000;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception in CalculateFeeAsync: {ex.Message}");
                return 30000; // Fallback shipping fee
            }
        }

        // 5. Lấy hoặc tự động truy vấn ShopId của tài khoản
        public async Task<int> GetShopIdAsync()
        {
            if (_cachedShopId.HasValue) return _cachedShopId.Value;

            var ghnSection = _configuration.GetSection("GHN");
            if (int.TryParse(ghnSection["ShopId"], out int shopIdConfig) && shopIdConfig > 0)
            {
                _cachedShopId = shopIdConfig;
                return shopIdConfig;
            }

            try
            {
                var payload = new { offset = 0, limit = 10, client_phone = "" };
                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("v2/shop/all", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var err = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Error fetching Shop ID from GHN: {err}");
                    return 0;
                }

                var jsonString = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonString);
                var data = doc.RootElement.GetProperty("data");
                var shops = data.GetProperty("shops");
                
                if (shops.ValueKind == JsonValueKind.Array && shops.GetArrayLength() > 0)
                {
                    var firstShop = shops[0];
                    if (firstShop.TryGetProperty("_id", out var idProp))
                    {
                        var id = idProp.GetInt32();
                        _cachedShopId = id;
                        return id;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception in GetShopIdAsync: {ex.Message}");
            }

            return 0;
        }

        // 6. Tạo đơn giao hàng sang GHN
        public async Task<string?> CreateShippingOrderAsync(Order order)
        {
            try
            {
                int shopId = await GetShopIdAsync();
                if (shopId == 0)
                {
                    Console.WriteLine("Cannot create shipping order: ShopId is 0.");
                    return null;
                }

                if (!order.GhnDistrictId.HasValue || string.IsNullOrEmpty(order.GhnWardCode))
                {
                    Console.WriteLine("Cannot create shipping order: missing GhnDistrictId or GhnWardCode.");
                    return null;
                }

                // Prepare request message with ShopId header
                var request = new HttpRequestMessage(HttpMethod.Post, "v2/shipping-order/create");
                request.Headers.Add("ShopId", shopId.ToString());

                // Construct items list from order details
                var items = new System.Collections.Generic.List<object>();
                foreach (var detail in order.OrderDetails)
                {
                    items.Add(new
                    {
                        name = detail.Product?.Name ?? "Sản phẩm thời trang",
                        code = detail.ProductId.ToString(),
                        quantity = detail.Quantity,
                        price = (int)detail.Price
                    });
                }

                if (items.Count == 0)
                {
                    items.Add(new
                    {
                        name = "Sản phẩm thời trang HOMME",
                        code = "HOMME",
                        quantity = 1,
                        price = (int)order.FinalAmount
                    });
                }

                // COD: thu hộ COD nếu khách chọn thanh toán COD
                int codAmount = (order.PaymentMethod == "COD") ? (int)order.FinalAmount : 0;

                var payload = new
                {
                    payment_type_id = 2, // Shop trả phí ship
                    note = "Giao hàng từ HOMME Store",
                    required_note = "KHONGCHOXEMHANG",
                    
                    // Sender info
                    from_name = _fromName,
                    from_phone = _fromPhone,
                    from_address = _fromAddress,
                    from_ward_code = _fromWardCode,
                    from_district_id = _fromDistrictId,

                    return_phone = _fromPhone,
                    return_address = _fromAddress,
                    
                    to_name = order.ReceiverName,
                    to_phone = order.ReceiverPhone,
                    to_address = order.ShippingAddress,
                    to_ward_code = order.GhnWardCode,
                    to_district_id = order.GhnDistrictId.Value,
                    cod_amount = codAmount,
                    weight = 500, // Cân nặng chuẩn 500g
                    length = 20,
                    width = 15,
                    height = 10,
                    service_type_id = 2, // Giao hàng chuẩn
                    items = items
                };

                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"GHN Order Creation failed: {responseString}");
                    return null;
                }

                using var doc = JsonDocument.Parse(responseString);
                var data = doc.RootElement.GetProperty("data");
                if (data.TryGetProperty("order_code", out var codeProp))
                {
                    return codeProp.GetString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception in CreateShippingOrderAsync: {ex.Message}");
            }

            return null;
        }

        // 7. Lấy Token in hóa đơn A5 từ GHN
        public async Task<string?> GetPrintTokenAsync(string orderCode)
        {
            try
            {
                var payload = new
                {
                    order_codes = new[] { orderCode }
                };

                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("v2/a5/gen-token", content);
                
                if (!response.IsSuccessStatusCode)
                {
                    var errString = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"GHN Print Token Error: {errString}");
                    return null;
                }

                var jsonString = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonString);
                var data = doc.RootElement.GetProperty("data");
                if (data.TryGetProperty("token", out var tokenProp))
                {
                    return tokenProp.GetString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception in GetPrintTokenAsync: {ex.Message}");
            }
            return null;
        }

        // 8. Hủy đơn giao hàng trên GHN
        public async Task<bool> CancelOrderAsync(string orderCode)
        {
            try
            {
                int shopId = await GetShopIdAsync();
                if (shopId == 0) return false;

                var request = new HttpRequestMessage(HttpMethod.Post, "v2/switch-status/cancel");
                request.Headers.Add("ShopId", shopId.ToString());

                var payload = new
                {
                    order_codes = new[] { orderCode }
                };

                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(responseString);
                    var code = doc.RootElement.GetProperty("code").GetInt32();
                    return code == 200;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception in CancelOrderAsync: {ex.Message}");
            }
            return false;
        }
    }
}

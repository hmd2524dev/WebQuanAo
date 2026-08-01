using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebQuanAo.Data;
using WebQuanAo.Models;
using WebQuanAo.Filters;

namespace WebQuanAo.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly WebQuanAo.Services.ChatAiService _chatAiService;
        private readonly IConfiguration _configuration;
        private readonly Microsoft.AspNetCore.SignalR.IHubContext<WebQuanAo.Hubs.ChatHub> _hubContext;

        public ChatController(
            ApplicationDbContext context, 
            WebQuanAo.Services.ChatAiService chatAiService, 
            IConfiguration configuration,
            Microsoft.AspNetCore.SignalR.IHubContext<WebQuanAo.Hubs.ChatHub> hubContext)
        {
            _context = context;
            _chatAiService = chatAiService;
            _configuration = configuration;
            _hubContext = hubContext;
        }

        // GET: api/Chat/History?sessionId=xxx
        [HttpGet("History")]
        public async Task<IActionResult> GetChatHistory([FromQuery] string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId))
            {
                return BadRequest("SessionId is required.");
            }

            var messages = await _context.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.Timestamp)
                .Select(m => new {
                    messageId = m.MessageId,
                    sessionId = m.SessionId,
                    senderName = m.SenderName,
                    messageContent = m.MessageContent,
                    timestamp = m.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
                    isFromAdmin = m.IsFromAdmin,
                    isBotReply = m.IsBotReply,
                    isWaitingForAgent = m.IsWaitingForAgent
                })
                .ToListAsync();

            return Ok(messages);
        }

        // GET: api/Chat/ActiveSessions
        [HttpGet("ActiveSessions")]
        [CustomAuthorize("Admin", "Employee")]
        public async Task<IActionResult> GetActiveSessions()
        {
            // Group messages by SessionId, get the latest message for each session,
            // and filter for sessions where the latest message has IsWaitingForAgent == true
            
            var activeSessions = await _context.ChatMessages
                .GroupBy(m => m.SessionId)
                .Select(g => g.OrderByDescending(m => m.Timestamp).FirstOrDefault())
                .Where(m => m != null && m.IsWaitingForAgent == true)
                .OrderByDescending(m => m.Timestamp)
                .Select(m => new {
                    sessionId = m.SessionId,
                    senderName = m.SenderName ?? "Khách hàng",
                    lastMessage = m.MessageContent,
                    timestamp = m.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")
                })
                .ToListAsync();

            return Ok(activeSessions);
        }

        private bool IsAiConfigured()
        {
            var apiKey = _configuration.GetValue<string>("ChatAi:ApiKey");
            return !string.IsNullOrWhiteSpace(apiKey);
        }

        // POST: api/Chat/BotAutoReply
        [HttpPost("BotAutoReply")]
        public async Task<IActionResult> BotAutoReply([FromBody] BotReplyRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.SessionId))
            {
                return BadRequest("Invalid request data.");
            }

            var sessionId = request.SessionId;
            var userMsg = request.MessageContent.Trim();

            // Check if the user has requested an agent already
            var lastMessage = await _context.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderByDescending(m => m.Timestamp)
                .FirstOrDefaultAsync();

            bool isWaitingForAgent = lastMessage != null && lastMessage.IsWaitingForAgent;

            // Save the user's message to the database
            var userChatMessage = new ChatMessage
            {
                SessionId = sessionId,
                SenderName = request.SenderName ?? "Khách hàng",
                MessageContent = userMsg,
                Timestamp = DateTime.Now,
                IsFromAdmin = false,
                IsBotReply = false,
                IsWaitingForAgent = isWaitingForAgent
            };

            _context.ChatMessages.Add(userChatMessage);
            await _context.SaveChangesAsync();

            // If the customer is already talking to an agent, do not auto-reply
            if (isWaitingForAgent)
            {
                return Ok(new { isBotActive = false, reply = "" });
            }

            // Otherwise, process auto-reply
            string replyContent = "";
            bool escalates = false;
            bool usedAi = false;

            // 1. Try calling the Gemini / OpenAI AI Service
            if (IsAiConfigured())
            {
                try
                {
                    // Lấy bối cảnh hội thoại (tối đa 8 tin nhắn gần nhất không bao gồm tin nhắn vừa tạo)
                    var history = await _context.ChatMessages
                        .Where(m => m.SessionId == sessionId && m.MessageId != userChatMessage.MessageId)
                        .OrderByDescending(m => m.Timestamp)
                        .Take(8)
                        .OrderBy(m => m.Timestamp)
                        .ToListAsync();

                    var aiResult = await _chatAiService.GetAiReplyAsync(history, userMsg);
                    replyContent = aiResult.Reply;
                    escalates = aiResult.Escalate;
                    usedAi = true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[AI Chat Error] Fallback to keyword matching: {ex.Message}");
                }
            }

            // 2. Fallback to keyword matching if AI is not configured or failed
            if (!usedAi)
            {
                string normalizedMsg = userMsg.ToLower();

                if (normalizedMsg.Contains("size") || normalizedMsg.Contains("kích cỡ") || normalizedMsg.Contains("kích thước") || normalizedMsg.Contains("chọn size") || userMsg == "OPT_SIZE")
                {
                    replyContent = "📏 <b>Hướng dẫn chọn size tại HOMME:</b><br/>" +
                                   "Để chọn size phù hợp, bạn vui lòng cung cấp chiều cao và cân nặng cho nhân viên tư vấn. Hoặc tham khảo bảng kích chuẩn sau:<br/>" +
                                   "- <b>Size M:</b> 50 - 60 kg (Cao 1m60 - 1m68)<br/>" +
                                   "- <b>Size L:</b> 60 - 70 kg (Cao 1m68 - 1m75)<br/>" +
                                   "- <b>Size XL:</b> 70 - 80 kg (Cao 1m75 - 1m80)<br/>" +
                                   "- <b>Size XXL:</b> Trên 80 kg (Cao trên 1m80)<br/><br/>" +
                                   "<i>Lưu ý: Tùy thuộc vào phom dáng sản phẩm mà kích thước thực tế có thể chênh lệch 1-2cm.</i>";
                }
                else if (normalizedMsg.Contains("đổi trả") || normalizedMsg.Contains("hoàn tiền") || normalizedMsg.Contains("trả hàng") || normalizedMsg.Contains("lỗi") || userMsg == "OPT_RETURN")
                {
                    replyContent = "🔄 <b>Chính sách đổi trả của HOMME:</b><br/>" +
                                   "- Hỗ trợ đổi size hoặc đổi mẫu khác trong vòng <b>7 ngày</b> kể từ khi nhận hàng.<br/>" +
                                   "- Sản phẩm đổi trả phải còn <b>nguyên nhãn mác (tag)</b>, chưa qua sử dụng, chưa qua giặt ủi và không có mùi lạ.<br/>" +
                                   "- Miễn phí đổi hàng trong trường hợp hàng bị lỗi sản xuất hoặc giao nhầm sản phẩm.<br/>" +
                                   "- Trường hợp đổi size/mẫu theo nhu cầu khách hàng, quý khách vui lòng thanh toán phí ship 2 chiều.";
                }
                else if (normalizedMsg.Contains("ship") || normalizedMsg.Contains("vận chuyển") || normalizedMsg.Contains("giao hàng") || normalizedMsg.Contains("phí giao hàng") || userMsg == "OPT_SHIPPING")
                {
                    replyContent = "🚚 <b>Phí ship & Thời gian giao hàng:</b><br/>" +
                                   "- <b>Miễn phí ship</b> cho mọi đơn hàng có giá trị từ <b>500.000đ</b> trở lên.<br/>" +
                                   "- Đơn hàng dưới 500.000đ: Phí ship đồng giá <b>30.000đ</b> toàn quốc.<br/>" +
                                   "- <b>Thời gian nhận hàng dự kiến:</b><br/>" +
                                   "  + Hà Nội & TP. Hồ Chí Minh: 1 - 2 ngày làm việc.<br/>" +
                                   "  + Các tỉnh thành khác: 3 - 5 ngày làm việc.";
                }
                else if (normalizedMsg.Contains("nhân viên") || normalizedMsg.Contains("tư vấn") || normalizedMsg.Contains("gặp nhân viên") || normalizedMsg.Contains("chat") || normalizedMsg.Contains("ad") || userMsg == "OPT_AGENT")
                {
                    replyContent = "💬 <b>Đang kết nối với nhân viên hỗ trợ...</b><br/>" +
                                   "Hệ thống đang chuyển phiên chat của bạn đến tư vấn viên. Vui lòng gửi tin nhắn tiếp theo, nhân viên sẽ trả lời bạn ngay lập tức!";
                    escalates = true;
                }
                else if (normalizedMsg.Contains("chào") || normalizedMsg.Contains("hello") || normalizedMsg.Contains("hi") || normalizedMsg.Contains("alo"))
                {
                    replyContent = "👋 <b>Xin chào! Tôi là Trợ lý ảo AI của HOMME.</b><br/>" +
                                   "Tôi có thể hỗ trợ bạn giải đáp nhanh các thông tin về:<br/>" +
                                   "- 📏 Chọn size quần áo phù hợp<br/>" +
                                   "- 🔄 Chính sách đổi trả hàng hóa<br/>" +
                                   "- 🚚 Phí vận chuyển & Giao nhận<br/>" +
                                   "- 📍 Địa chỉ showroom & Cửa hàng<br/>" +
                                   "- 🎁 Chương trình khuyến mãi & Voucher<br/><br/>" +
                                   "Bạn có thể gõ từ khóa câu hỏi của mình hoặc nhấn nút <b>[Gặp nhân viên]</b> ở góc trên cùng của khung chat bất kỳ lúc nào để chuyển sang chat trực tiếp với nhân viên.";
                }
                else if (normalizedMsg.Contains("địa chỉ") || normalizedMsg.Contains("cửa hàng") || normalizedMsg.Contains("showroom") || normalizedMsg.Contains("ở đâu") || normalizedMsg.Contains("chi nhánh") || normalizedMsg.Contains("địa điểm"))
                {
                    replyContent = "📍 <b>Hệ thống cửa hàng HOMME:</b><br/>" +
                                   "Cửa hàng mở cửa từ 9:00 - 22:00 hàng ngày (kể cả chủ nhật và ngày lễ):<br/><br/>" +
                                   "- <b>Showroom 1:</b> 123 Đường Ba Tháng Hai, Quận 10, TP. Hồ Chí Minh.<br/>" +
                                   "- <b>Showroom 2:</b> 456 Đường Nguyễn Trãi, Quận Thanh Xuân, Hà Nội.<br/>" +
                                   "- <b>Showroom 3:</b> 789 Đường Lê Duẩn, Quận Hải Châu, Đà Nẵng.<br/><br/>" +
                                   "<i>Rất hân hạnh được đón tiếp quý khách đến thử đồ trải nghiệm trực tiếp!</i>";
                }
                else if (normalizedMsg.Contains("khuyến mãi") || normalizedMsg.Contains("giảm giá") || normalizedMsg.Contains("voucher") || normalizedMsg.Contains("mã") || normalizedMsg.Contains("code"))
                {
                    replyContent = "🎁 <b>Chương trình ưu đãi hiện tại từ HOMME:</b><br/>" +
                                   "- <b>HOMME10:</b> Giảm ngay 10% cho đơn hàng đầu tiên của khách hàng mới.<br/>" +
                                   "- <b>FREE SHIP:</b> Miễn phí vận chuyển toàn quốc cho đơn hàng từ 500k trở lên.<br/>" +
                                   "- <b>TẶNG VOUCHER:</b> Với mỗi hóa đơn từ 1.000.000đ, quý khách nhận ngay voucher 100k cho lần mua sắm tiếp theo.<br/><br/>" +
                                   "<i>Bạn có thể áp dụng các mã giảm giá này trực tiếp tại bước thanh toán giỏ hàng.</i>";
                }
                else if (normalizedMsg.Contains("quần") || normalizedMsg.Contains("áo") || normalizedMsg.Contains("sản phẩm") || normalizedMsg.Contains("đẹp") || normalizedMsg.Contains("bán chạy") || normalizedMsg.Contains("mẫu mới"))
                {
                    replyContent = "👔 <b>Sản phẩm nổi bật tại HOMME:</b><br/>" +
                                   "HOMME chuyên cung cấp thời trang nam tối giản & thanh lịch. Các dòng sản phẩm hot nhất mùa này:<br/>" +
                                   "- <b>Áo Sơ Mi Nam Công Sở:</b> Chất liệu chống nhăn, phom dáng Slim Fit hiện đại.<br/>" +
                                   "- <b>Áo Polo/Thun Cotton:</b> Co giãn 4 chiều, thấm hút mồ hôi tốt, trẻ trung năng động.<br/>" +
                                   "- <b>Quần Tây Âu & Kaki Chino:</b> Đường may tỉ mỉ, tôn dáng lịch lãm.<br/>" +
                                   "- <b>Áo Khoác Blazer:</b> Sang trọng cho mọi dịp sự kiện.<br/><br/>" +
                                   "👉 Bạn vui lòng click chọn mục **SẢN PHẨM** trên thanh menu để xem hình ảnh chi tiết và đặt hàng nhé!";
                }
                else if (normalizedMsg.Contains("kiểm tra đơn") || normalizedMsg.Contains("đơn hàng") || normalizedMsg.Contains("check đơn") || normalizedMsg.Contains("tra cứu"))
                {
                    replyContent = "📦 <b>Tra cứu tình trạng đơn hàng:</b><br/>" +
                                   "- Để theo dõi đơn hàng của mình, bạn vui lòng đăng nhập vào tài khoản mua hàng.<br/>" +
                                   "- Sau đó truy cập vào mục <b>Đơn hàng đã mua</b> ở tài khoản cá nhân.<br/>" +
                                   "- Tại đó sẽ hiển thị đầy đủ trạng thái đơn hàng (Đang xử lý, Đang giao, Đã hoàn thành) và thông tin vận chuyển chi tiết.<br/><br/>" +
                                   "Nếu cần hỗ trợ gấp về đơn hàng, bạn có thể click nút <b>[Gặp nhân viên]</b> ở phía trên để chúng tôi hỗ trợ kiểm tra trực tiếp.";
                }
                else
                {
                    replyContent = "🤖 <b>Tôi là Trợ lý ảo AI của HOMME.</b><br/>" +
                                   "Tôi chưa hiểu rõ câu hỏi này của bạn. Tôi đang liên tục học hỏi để phục vụ tốt hơn.<br/><br/>" +
                                   "Hiện tại, tôi có thể trả lời các câu hỏi về:<br/>" +
                                   "- 📏 Chọn size phù hợp (chiều cao, cân nặng)<br/>" +
                                   "- 🔄 Chính sách đổi trả hàng hóa<br/>" +
                                   "- 🚚 Phí vận chuyển & Giao nhận<br/>" +
                                   "- 📍 Địa chỉ cửa hàng & Showroom<br/>" +
                                   "- 🎁 Ưu đãi & Mã giảm giá<br/><br/>" +
                                   "Bạn có thể gõ từ khóa liên quan, hoặc click nút <b>[Gặp nhân viên]</b> ở góc trên cùng bên phải thanh tiêu đề để trò chuyện trực tiếp với nhân viên tư vấn.";
                }
            }

            // Save bot's reply
            var botChatMessage = new ChatMessage
            {
                SessionId = sessionId,
                SenderName = "HOMME Bot",
                MessageContent = replyContent,
                Timestamp = DateTime.Now,
                IsFromAdmin = true,
                IsBotReply = true,
                IsWaitingForAgent = escalates
            };

            // If it escalates, we update the user's message in db to show IsWaitingForAgent = true
            if (escalates)
            {
                userChatMessage.IsWaitingForAgent = true;
                _context.Entry(userChatMessage).State = EntityState.Modified;
            }

            _context.ChatMessages.Add(botChatMessage);
            await _context.SaveChangesAsync();

            return Ok(new { isBotActive = !escalates, reply = replyContent });
        }

        // POST: api/Chat/ResolveSession?sessionId=xxx
        [HttpPost("ResolveSession")]
        [CustomAuthorize("Admin", "Employee")]
        public async Task<IActionResult> ResolveSession([FromQuery] string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId))
            {
                return BadRequest("SessionId is required.");
            }

            // Find the last message in the session
            var lastMessage = await _context.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderByDescending(m => m.Timestamp)
                .FirstOrDefaultAsync();

            if (lastMessage != null)
            {
                // Set IsWaitingForAgent to false for all recent messages in this session
                var messagesToUpdate = await _context.ChatMessages
                    .Where(m => m.SessionId == sessionId && m.IsWaitingForAgent == true)
                    .ToListAsync();

                foreach (var msg in messagesToUpdate)
                {
                    msg.IsWaitingForAgent = false;
                }

                // Add a system notification message from bot
                var systemMessage = new ChatMessage
                {
                    SessionId = sessionId,
                    SenderName = "HOMME Bot",
                    MessageContent = "🤖 <i>Phiên hỗ trợ trực tuyến đã kết thúc. Trợ lý ảo AI đã được kích hoạt lại để phục vụ bạn.</i>",
                    Timestamp = DateTime.Now,
                    IsFromAdmin = true,
                    IsBotReply = true,
                    IsWaitingForAgent = false
                };

                _context.ChatMessages.Add(systemMessage);
                await _context.SaveChangesAsync();

                // Send SignalR message to client
                await _hubContext.Clients.Group(sessionId).SendAsync("SessionResolved");

                return Ok(new { success = true });
            }

            return NotFound("Session not found.");
        }
    }

    public class BotReplyRequest
    {
        public string SessionId { get; set; } = string.Empty;
        public string MessageContent { get; set; } = string.Empty;
        public string? SenderName { get; set; }
    }
}

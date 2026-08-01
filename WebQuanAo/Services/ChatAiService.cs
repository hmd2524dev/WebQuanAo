using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using WebQuanAo.Models;

namespace WebQuanAo.Services
{
    public class ChatAiService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        public ChatAiService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
        }

        public async Task<(string Reply, bool Escalate)> GetAiReplyAsync(List<ChatMessage> history, string newUserMessage)
        {
            var section = _configuration.GetSection("ChatAi");
            var provider = section.GetValue<string>("Provider") ?? "Gemini";
            var apiKey = section.GetValue<string>("ApiKey") ?? "";
            var model = section.GetValue<string>("Model") ?? "gemini-1.5-flash";
            var systemPrompt = section.GetValue<string>("SystemPrompt") ?? "";

            if (string.IsNullOrEmpty(apiKey))
            {
                throw new InvalidOperationException("API Key for Chat AI is not configured.");
            }

            // Append the new message to history temporarily for context generation
            var fullHistory = new List<ChatMessage>(history);
            // Ensure the new user message is part of history if not already there
            if (!fullHistory.Any() || fullHistory.Last().MessageContent != newUserMessage)
            {
                fullHistory.Add(new ChatMessage
                {
                    MessageContent = newUserMessage,
                    IsFromAdmin = false,
                    IsBotReply = false
                });
            }

            if (provider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase))
            {
                return await GetOpenAiReplyAsync(apiKey, model, systemPrompt, fullHistory);
            }
            else
            {
                return await GetGeminiReplyAsync(apiKey, model, systemPrompt, fullHistory);
            }
        }

        private async Task<(string Reply, bool Escalate)> GetGeminiReplyAsync(string apiKey, string model, string systemPrompt, List<ChatMessage> history)
        {
            // Build URL
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";

            // Prepare system instruction
            object systemInstruction = null;
            if (!string.IsNullOrEmpty(systemPrompt))
            {
                systemInstruction = new
                {
                    parts = new[] { new { text = systemPrompt } }
                };
            }

            // Build alternating contents
            var contents = new List<object>();
            string currentRole = null;
            var currentParts = new List<string>();

            foreach (var msg in history)
            {
                // In Gemini, messages from admin or bot replies represent the model
                string msgRole = (msg.IsFromAdmin || msg.IsBotReply) ? "model" : "user";

                if (currentRole == null)
                {
                    currentRole = msgRole;
                    currentParts.Add(msg.MessageContent);
                }
                else if (currentRole == msgRole)
                {
                    currentParts.Add(msg.MessageContent);
                }
                else
                {
                    contents.Add(new
                    {
                        role = currentRole,
                        parts = currentParts.Select(p => new { text = p }).ToList()
                    });

                    currentRole = msgRole;
                    currentParts = new List<string> { msg.MessageContent };
                }
            }

            if (currentRole != null)
            {
                contents.Add(new
                {
                    role = currentRole,
                    parts = currentParts.Select(p => new { text = p }).ToList()
                });
            }

            var requestBody = new
            {
                systemInstruction = systemInstruction,
                contents = contents,
                generationConfig = new
                {
                    temperature = 0.7,
                    maxOutputTokens = 800
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            if (!response.IsSuccessStatusCode)
            {
                var errContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Gemini API error: {response.StatusCode} - {errContent}");
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);
            
            var root = doc.RootElement;
            if (root.TryGetProperty("candidates", out var candidates) && 
                candidates.GetArrayLength() > 0 &&
                candidates[0].TryGetProperty("content", out var resContent) &&
                resContent.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textProp))
            {
                var reply = textProp.GetString() ?? "";
                
                reply = reply.Trim();
                
                // Detect escalation request
                bool escalate = reply.Contains("[TRANSFER]") || 
                               reply.Contains("kết nối đến nhân viên") || 
                               reply.Contains("chuyển kết nối") ||
                               reply.Contains("nhân viên hỗ trợ sẽ");
                
                reply = reply.Replace("[TRANSFER]", "").Trim();

                return (reply, escalate);
            }

            throw new Exception("Invalid response structure from Gemini API.");
        }

        private async Task<(string Reply, bool Escalate)> GetOpenAiReplyAsync(string apiKey, string model, string systemPrompt, List<ChatMessage> history)
        {
            var url = "https://api.openai.com/v1/chat/completions";

            var messages = new List<object>();

            // Add system prompt
            if (!string.IsNullOrEmpty(systemPrompt))
            {
                messages.Add(new { role = "system", content = systemPrompt });
            }

            // Add history
            foreach (var msg in history)
            {
                string role = (msg.IsFromAdmin || msg.IsBotReply) ? "assistant" : "user";
                messages.Add(new { role = role, content = msg.MessageContent });
            }

            var requestBody = new
            {
                model = model,
                messages = messages,
                temperature = 0.7,
                max_tokens = 800
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = content;
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var response = await _httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var errContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"OpenAI API error: {response.StatusCode} - {errContent}");
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);
            
            var root = doc.RootElement;
            if (root.TryGetProperty("choices", out var choices) && 
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("message", out var messageProp) &&
                messageProp.TryGetProperty("content", out var contentProp))
            {
                var reply = contentProp.GetString() ?? "";
                
                reply = reply.Trim();
                
                // Detect escalation request
                bool escalate = reply.Contains("[TRANSFER]") || 
                               reply.Contains("kết nối đến nhân viên") || 
                               reply.Contains("chuyển kết nối") ||
                               reply.Contains("nhân viên hỗ trợ sẽ");
                
                reply = reply.Replace("[TRANSFER]", "").Trim();

                return (reply, escalate);
            }

            throw new Exception("Invalid response structure from OpenAI API.");
        }
    }
}

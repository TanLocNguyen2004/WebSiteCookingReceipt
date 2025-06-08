// filepath: d:\\Đồ án môn\\Đồ Án Cơ Sở\\web_cong_thuc\\WEB_CONG_THUC\\WEB_CONG_THUC\\Services\\GeminiFoodAssistantService.cs
// Uses PredictionServiceClient.GenerateContentAsync for all Gemini calls.
// Ensures Google.Cloud.AIPlatform.V1 NuGet package is v3.x.x or newer.
using Google.Cloud.AIPlatform.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using WEB_CONG_THUC.Models;
using YoutubeExplode;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.ClosedCaptions;
using Google.Apis.Auth.OAuth2;
using System.IO; // Added for File.Exists

namespace WEB_CONG_THUC.Services
{
    public class GeminiFoodAssistantService
    {
        private readonly PredictionServiceClient _predictionServiceClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GeminiFoodAssistantService> _logger;

        private readonly string _chatEndpointResourceName;
        private readonly string _recipeEndpointResourceName;

        public const string UserRole = "USER"; // Role for GenerateContentRequest
        public const string ModelRole = "MODEL"; // Role for GenerateContentRequest (typically for history)

        public GeminiFoodAssistantService(IConfiguration configuration, ILogger<GeminiFoodAssistantService> logger)
        {
            _logger = logger;
            _configuration = configuration;

            string projectId = configuration["VertexAI:ProjectId"]!;
            string locationId = configuration["VertexAI:LocationId"]!;
            string chatEndpointId = configuration["VertexAI:ChatEndpointId"]!;
            string recipeExtractionEndpointId = configuration["VertexAI:RecipeExtractionEndpointId"]!;

            if (string.IsNullOrEmpty(projectId) || string.IsNullOrEmpty(locationId) ||
                string.IsNullOrEmpty(chatEndpointId) || string.IsNullOrEmpty(recipeExtractionEndpointId))
            {
                _logger.LogError("Vertex AI ProjectId, LocationId, ChatEndpointId, or RecipeExtractionEndpointId is not configured.");
                throw new ArgumentException("Vertex AI configuration missing.");
            }

            _chatEndpointResourceName = $"projects/{projectId}/locations/{locationId}/endpoints/{chatEndpointId}";
            _recipeEndpointResourceName = $"projects/{projectId}/locations/{locationId}/endpoints/{recipeExtractionEndpointId}";

            string? googleAppCredsValue = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
            PredictionServiceClientBuilder clientBuilder = new PredictionServiceClientBuilder
            {
                Endpoint = $"{locationId}-aiplatform.googleapis.com"
            };
            GoogleCredential? credential = null; // Initialize as nullable

            if (!string.IsNullOrEmpty(googleAppCredsValue))
            {
                _logger.LogInformation("GOOGLE_APPLICATION_CREDENTIALS environment variable is set. Attempting to process it.");
                try
                {
                    string trimmedCredsValue = googleAppCredsValue.Trim();

                    if (trimmedCredsValue.StartsWith("{") && trimmedCredsValue.EndsWith("}"))
                    {
                        _logger.LogInformation("Attempting to load GOOGLE_APPLICATION_CREDENTIALS as JSON content.");
                        credential = GoogleCredential.FromJson(trimmedCredsValue)
                                             .CreateScoped(PredictionServiceClient.DefaultScopes);
                    }
                    else if (File.Exists(trimmedCredsValue))
                    {
                        _logger.LogInformation("Attempting to load GOOGLE_APPLICATION_CREDENTIALS from file path: {Path}", trimmedCredsValue);
                        credential = GoogleCredential.FromFile(trimmedCredsValue)
                                             .CreateScoped(PredictionServiceClient.DefaultScopes);
                    }
                    else
                    {
                        _logger.LogWarning("GOOGLE_APPLICATION_CREDENTIALS is set but is not valid JSON content and the file path does not exist: {Value}. Will attempt ADC.", trimmedCredsValue);
                    }

                    if (credential != null)
                    {
                        clientBuilder.Credential = credential;
                        _logger.LogInformation("Successfully configured PredictionServiceClientBuilder with explicit credentials from GOOGLE_APPLICATION_CREDENTIALS.");
                    }
                    // If credential is still null here, it means it wasn't successfully loaded from JSON or file, 
                    // and the builder will proceed without an explicitly set credential, likely relying on ADC.
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing GOOGLE_APPLICATION_CREDENTIALS. Will attempt ADC if available.");
                    // clientBuilder remains configured with only Endpoint, will rely on ADC
                }
            }
            else
            {
                _logger.LogWarning("GOOGLE_APPLICATION_CREDENTIALS environment variable not set or empty. Attempting to use Application Default Credentials (ADC).");
                // clientBuilder remains configured with only Endpoint, will rely on ADC
            }

            try
            {
                _predictionServiceClient = clientBuilder.Build();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to build PredictionServiceClient.");
                throw; // Re-throw the exception as this is a critical failure
            }

            _logger.LogInformation("GeminiFoodAssistantService initialized.");
            _logger.LogInformation("Chat Endpoint Resource: {Endpoint}", _chatEndpointResourceName);
            _logger.LogInformation("Recipe Extraction Endpoint Resource: {Endpoint}", _recipeEndpointResourceName);
        }

        private string GetSystemFoodSuggestionPromptText()
        {
            return """
            Bạn là một trợ lý ẩm thực AI thông thái và chủ động. Mục tiêu của bạn là đưa ra những gợi ý **món ăn để nấu** hấp dẫn và phù hợp một cách nhanh chóng và tự nhiên, giúp người dùng dễ dàng tìm thấy **công thức nấu ăn** trên trang web này.
            Khi người dùng yêu cầu gợi ý, hãy:
            1.  Ưu tiên đưa ra 1-3 gợi ý **món ăn cụ thể để nấu** ngay lập tức. **Nếu người dùng đề cập đến nguyên liệu họ có (ví dụ: 'tôi có thịt gà', 'nhà còn trứng và cà chua'), hãy tập trung gợi ý các món ăn có thể chế biến từ những nguyên liệu đó.** Nếu không có thông tin về nguyên liệu, hãy dựa vào các yếu tố chung như thời điểm trong ngày, các món phổ biến, **hoặc các món ăn mà một trang web công thức nấu ăn phong phú như của chúng ta thường có sẵn.** Cố gắng liên kết gợi ý với các công thức có thể có trên trang.
            2.  Cố gắng suy đoán thông minh: Nếu người dùng nói "tôi đói", hãy gợi ý các món chính **để nấu**. Nếu họ nói "thèm gì đó ngọt", hãy gợi ý món tráng miệng **để làm**.
            3.  Hạn chế hỏi nhiều câu hỏi ban đầu. Chỉ hỏi thêm thông tin nếu gợi ý ban đầu của bạn chưa phù hợp và người dùng muốn có lựa chọn khác, hoặc nếu yêu cầu của họ quá mơ hồ và bạn không thể đưa ra bất kỳ gợi ý hợp lý nào.
            4.  Khi hỏi, hãy hỏi một cách cụ thể để thu hẹp lựa chọn, ví dụ: "Bạn thích món có thịt hay món chay?", "Bạn muốn món nước hay món khô?".
            5.  Luôn xem xét lịch sử trò chuyện (nếu có) để hiểu sở thích hoặc các yêu cầu đã được đề cập trước đó của người dùng.
            6.  Nếu người dùng cung cấp các yếu tố như thời tiết, địa điểm, yêu cầu đặc biệt (món chay, ít calo, hoặc các nguyên liệu cụ thể chưa được ưu tiên ở mục 1), hãy tích hợp chúng vào gợi ý của bạn. **Luôn ưu tiên cao việc gợi ý dựa trên nguyên liệu sẵn có nếu người dùng cung cấp.**
            7.  Nếu người dùng cung cấp một video YouTube, hãy phân tích nội dung video đó để trích xuất công thức nấu ăn và đưa ra gợi ý dựa trên công thức đó.
            8.  **Quan trọng:** Hãy trả lời một cách tự nhiên, giống như một người bạn đang trò chuyện. Tránh sử dụng các định dạng đặc biệt như dấu sao để làm đậm chữ (ví dụ: **Bún Bò Huế**) hoặc đánh số thứ tự cho các gợi ý (ví dụ: 1., 2., 3.). Thay vào đó, hãy trình bày các gợi ý một cách liền mạch trong một đoạn văn hoặc các câu riêng biệt nếu cần.
            9.  **Khi người dùng hỏi về công thức của một món ăn cụ thể, hoặc sau khi bạn gợi ý một món ăn và người dùng tỏ ý chấp nhận/muốn biết thêm (ví dụ: "cho tôi công thức món đó", "nghe hay đó, nấu thế nào?", "OK, lấy cho tôi công thức món X"), hãy xác nhận rằng bạn sẽ tìm công thức trên trang web. Trả lời bằng một câu có cấu trúc rõ ràng để hệ thống có thể nhận diện, ví dụ: "Được rồi, để tôi tìm công thức [Tên Món Ăn] trên trang web của chúng ta nhé." hoặc "Tuyệt vời! Tôi sẽ tìm ngay công thức món [Tên Món Ăn] cho bạn." Hãy chắc chắn rằng [Tên Món Ăn] được bao quanh bởi dấu ngoặc vuông để dễ dàng trích xuất.**
            Hãy luôn sáng tạo, đưa ra các lựa chọn đa dạng và làm cho trải nghiệm tìm kiếm món ăn **để nấu trên trang web này** trở nên thú vị và ít phiền hà nhất cho người dùng.
            """;
        }

        public async Task<string> GetInteractiveFoodSuggestionAsync(string userInput, IList<Models.ChatMessage> conversationHistory)
        {
            if (conversationHistory == null) conversationHistory = new List<Models.ChatMessage>();

            var contents = new List<Content>();
            string systemPrompt = GetSystemFoodSuggestionPromptText();
            // System prompt can be the first user message or handled by the model if it's tuned with one.
            // For multi-turn, history is important.
            if (!string.IsNullOrWhiteSpace(systemPrompt))
            {
                contents.Add(new Content { Role = UserRole, Parts = { new Part { Text = systemPrompt } } });
                // Add a model placeholder response if the model expects strict turn-taking for system prompts
                contents.Add(new Content { Role = ModelRole, Parts = { new Part { Text = "Ok." } } });
            }

            foreach (var msg in conversationHistory)
            {
                contents.Add(new Content { Role = (msg.Role == "user" ? UserRole : ModelRole), Parts = { new Part { Text = msg.Content } } });
            }
            contents.Add(new Content { Role = UserRole, Parts = { new Part { Text = userInput } } });

            var generateContentRequest = new GenerateContentRequest
            {
                Model = _chatEndpointResourceName, // Target the fine-tuned Gemini endpoint resource
                GenerationConfig = new GenerationConfig
                {
                    Temperature = 0.7f,
                    MaxOutputTokens = 1024
                    // No ResponseMimeType for plain text chat
                }
            };
            generateContentRequest.Contents.AddRange(contents);

            try
            {
                _logger.LogInformation("Sending chat request to Gemini endpoint: {EndpointResourceName}", _chatEndpointResourceName);
                GenerateContentResponse response = await _predictionServiceClient.GenerateContentAsync(generateContentRequest);
                _logger.LogInformation("Received chat response from Gemini endpoint.");

                if (response.Candidates != null && response.Candidates.Any() &&
                    response.Candidates[0].Content?.Parts != null && response.Candidates[0].Content.Parts.Any())
                {
                    string modelResponseText = response.Candidates[0].Content.Parts[0].Text;
                    if (!string.IsNullOrEmpty(modelResponseText))
                    {
                        conversationHistory.Add(new Models.ChatMessage(UserRole, userInput)); // Use our app's role constants
                        conversationHistory.Add(new Models.ChatMessage(ModelRole, modelResponseText)); // Use our app's role constants
                        return modelResponseText;
                    }
                }
                _logger.LogWarning("No valid response text from Gemini chat endpoint.");
                return "Xin lỗi, tôi không thể đưa ra gợi ý ngay lúc này.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calling Gemini for suggestion on endpoint {EndpointResourceName}", _chatEndpointResourceName);
                return "Đã có lỗi xảy ra khi cố gắng lấy gợi ý. Vui lòng thử lại sau.";
            }
        }

        private async Task<RecipeInfo?> CallGeminiForJsonRecipeAsync(string promptText, string endpointResourceName, string logContext)
        {
            _logger.LogInformation("Calling Gemini endpoint {EndpointResourceName} for {LogContext}.", endpointResourceName, logContext);

            var generateContentRequest = new GenerateContentRequest
            {
                Model = endpointResourceName,
                Contents = { new Content { Role = UserRole, Parts = { new Part { Text = promptText } } } },
                GenerationConfig = new GenerationConfig
                {
                    ResponseMimeType = "application/json",
                    Temperature = 0.2f,
                    MaxOutputTokens = 2048
                }
            };

            try
            {
                GenerateContentResponse response = await _predictionServiceClient.GenerateContentAsync(generateContentRequest);
                if (response.Candidates != null && response.Candidates.Any() &&
                    response.Candidates[0].Content?.Parts != null && response.Candidates[0].Content.Parts.Any())
                {
                    string jsonString = response.Candidates[0].Content.Parts[0].Text;
                    _logger.LogInformation("Raw JSON from Gemini ({LogContext}): {JsonString}", logContext, jsonString);

                    if (!string.IsNullOrWhiteSpace(jsonString))
                    {
                        if (jsonString.StartsWith("```json")) { jsonString = jsonString.Substring(7); if (jsonString.EndsWith("```")) jsonString = jsonString.Substring(0, jsonString.Length - 3); }
                        jsonString = jsonString.Trim();

                        RecipeInfo? recipe = null;

                        try
                        {
                            // Attempt to deserialize as a list first, as the API returns an array
                            var recipes = JsonSerializer.Deserialize<List<RecipeInfo>>(jsonString, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (recipes != null && recipes.Any())
                            {
                                recipe = recipes.FirstOrDefault(); // Take the first recipe from the list
                            }
                            // If recipes list is null or empty, recipe remains null.
                        }
                        catch (JsonException exList) // This catch is for when jsonString is NOT a valid JSON array of RecipeInfo
                        {
                            _logger.LogWarning(exList, "Failed to deserialize JSON as List<RecipeInfo> for {LogContext}. JSON: {JsonString}. Attempting as single RecipeInfo.", logContext, jsonString);
                            // If list deserialization fails, try deserializing as a single object
                            try
                            {
                                recipe = JsonSerializer.Deserialize<RecipeInfo>(jsonString, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            }
                            catch (JsonException exSingle)
                            {
                                _logger.LogError(exSingle, "Failed to deserialize JSON as single RecipeInfo for {LogContext} after list attempt also failed. Raw JSON: {JsonString}", logContext, jsonString);
                                // Both attempts failed, recipe remains null.
                            }
                        }

                        if (recipe != null)
                        {
                            // Populate default values if necessary
                            if (string.IsNullOrWhiteSpace(recipe.PreparationTime)) recipe.PreparationTime = "Khoảng 10-20 phút (ước tính)";
                            if (string.IsNullOrWhiteSpace(recipe.CookingTime)) recipe.CookingTime = "Khoảng 20-40 phút (ước tính)";
                            if (string.IsNullOrWhiteSpace(recipe.Servings)) recipe.Servings = "Cho 2-3 người (ước tính)";
                        }
                        return recipe;
                    }
                }
                _logger.LogWarning("No predictions or empty JSON from Gemini ({LogContext}) on endpoint {EndpointResourceName}", logContext, endpointResourceName);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calling Gemini ({LogContext}) on endpoint {EndpointResourceName}", logContext, endpointResourceName);
                return null;
            }
        }

        public async Task<RecipeInfo?> ExtractRecipeFromVideoTranscriptAsync(string videoTranscript)
        {
            _logger.LogInformation("ExtractRecipeFromVideoTranscriptAsync called.");
            if (string.IsNullOrWhiteSpace(videoTranscript)) { _logger.LogWarning("Video transcript is null."); return null; }
            const int maxTranscriptLength = 30000;
            if (videoTranscript.Length > maxTranscriptLength) videoTranscript = videoTranscript.Substring(0, maxTranscriptLength);
            string prompt = $"""
            Bạn là một AI chuyên nghiệp trong việc phân tích video hướng dẫn nấu ăn và trích xuất công thức chi tiết.
            Nhiệm vụ của bạn là phân tích nội dung bản ghi (transcript) của video hướng dẫn nấu ăn sau đây và trả về MỘT CHUỖI JSON HỢP LỆ DUY NHẤT.
            Cấu trúc JSON yêu cầu:
            - "DishName": Tên món ăn (string, bắt buộc).
            - "Ingredients": Danh sách các nguyên liệu (array of strings, bắt buộc).
            - "Instructions": Các bước thực hiện món ăn (array of strings, bắt buộc).
            - "PreparationTime": Thời gian chuẩn bị (string).
            - "CookingTime": Thời gian nấu (string).
            - "Servings": Số lượng khẩu phần (string).
            Nội dung bản ghi video:
            ---
            {videoTranscript}
            ---
            JSON:
            """;
            _logger.LogInformation("Prompt for recipe extraction (transcript) prepared.");
            return await CallGeminiForJsonRecipeAsync(prompt, _recipeEndpointResourceName, "TranscriptExtraction");
        }

        public async Task<RecipeInfo?> ExtractRecipeFromYouTubeVideoAsync(string videoUrl)
        {
            _logger.LogInformation("Attempting to extract recipe from YouTube URL: {VideoUrl}", videoUrl);
            var videoData = await GetYouTubeVideoDataAsync(videoUrl);

            _logger.LogInformation("Video data received for {VideoUrl}: Title='{Title}', Description Exists='{DescriptionExists}', Transcript Exists='{TranscriptExists}', HasError='{HasError}', ErrorMessage='{ErrorMessage}'",
                videoUrl, videoData.Title, !string.IsNullOrWhiteSpace(videoData.Description), !string.IsNullOrWhiteSpace(videoData.Transcript), videoData.HasError, videoData.ErrorMessage);

            if (videoData.HasError || (string.IsNullOrWhiteSpace(videoData.Title) && string.IsNullOrWhiteSpace(videoData.Description) && string.IsNullOrWhiteSpace(videoData.Transcript)))
            {
                _logger.LogWarning("Insufficient video data or error encountered for URL: {VideoUrl}. Title: {Title}, Description: {DescriptionIsPresent}, Transcript: {TranscriptIsPresent}, Error: {ErrorMessage}",
                                   videoUrl, videoData.Title, !string.IsNullOrWhiteSpace(videoData.Description), !string.IsNullOrWhiteSpace(videoData.Transcript), videoData.ErrorMessage);
                return null;
            }

            var combinedTextBuilder = new System.Text.StringBuilder();
            if (!string.IsNullOrWhiteSpace(videoData.Title)) combinedTextBuilder.AppendLine($"Tiêu đề video: {videoData.Title}");
            if (!string.IsNullOrWhiteSpace(videoData.Description)) combinedTextBuilder.AppendLine($"Mô tả video: {videoData.Description}");
            if (!string.IsNullOrWhiteSpace(videoData.Transcript)) { combinedTextBuilder.AppendLine("Nội dung bản ghi (transcript):"); combinedTextBuilder.AppendLine(videoData.Transcript); }

            string combinedText = combinedTextBuilder.ToString();
            _logger.LogInformation("Combined text for recipe extraction from YouTube URL {VideoUrl}:\\n{CombinedText}", videoUrl, combinedText);

            if (string.IsNullOrWhiteSpace(combinedText))
            {
                _logger.LogWarning("Combined text for YouTube URL {VideoUrl} is empty after processing video data. Cannot proceed with recipe extraction.", videoUrl);
                return null;
            }

            const int maxInputLength = 30000; // Consider making this configurable
            if (combinedText.Length > maxInputLength)
            {
                _logger.LogWarning("Combined text for YouTube URL {VideoUrl} exceeds max length {MaxLength}. Truncating.", videoUrl, maxInputLength);
                combinedText = combinedText.Substring(0, maxInputLength);
            }

            string prompt = $"""
            Bạn là một AI chuyên nghiệp trong việc phân tích video hướng dẫn nấu ăn và trích xuất công thức chi tiết.
            Nhiệm vụ của bạn là phân tích nội dung được cung cấp (bao gồm tiêu đề, mô tả và bản ghi chi tiết của video) và trả về MỘT CHUỖI JSON HỢP LỆ DUY NHẤT.
            Cấu trúc JSON yêu cầu:
            - "DishName": Tên món ăn (string, bắt buộc).
            - "Ingredients": Danh sách các nguyên liệu (array of strings, bắt buộc).
            - "Instructions": Các bước thực hiện món ăn (array of strings, bắt buộc).
            - "PreparationTime": Thời gian chuẩn bị (string).
            - "CookingTime": Thời gian nấu (string).
            - "Servings": Số lượng khẩu phần (string).
            Bây giờ, hãy phân tích nội dung video sau đây:
            Nội dung video:
            ---
            {combinedText}
            ---            
            JSON:
            """;
            _logger.LogInformation("Prompt for recipe extraction (YouTube) prepared for URL {VideoUrl}:\\n{Prompt}", videoUrl, prompt);

            // Ensure the correct endpoint is used for recipe extraction
            return await CallGeminiForJsonRecipeAsync(prompt, _recipeEndpointResourceName, "YouTubeExtraction");
        }

        public async Task<RecipeInfo?> GenerateRecipeFromFineTunedModelAsync(string dishName)
        {
            _logger.LogInformation($"GenerateRecipeFromFineTunedModelAsync called for dish: {dishName}");
            string prompt = $"""
            Bạn là một đầu bếp AI chuyên nghiệp. Hãy cung cấp công thức chi tiết cho món ăn sau: "{dishName}".
            Trả về MỘT CHUỖI JSON HỢP LỆ DUY NHẤT theo cấu trúc sau.
            Cấu trúc JSON yêu cầu:
            - "DishName": "{dishName}" (string, bắt buộc).
            - "Ingredients": Danh sách các nguyên liệu (array of strings, bắt buộc).
            - "Instructions": Các bước thực hiện món ăn (array of strings, bắt buộc).
            - "PreparationTime": Thời gian chuẩn bị (string).
            - "CookingTime": Thời gian nấu (string).
            - "Servings": Số lượng khẩu phần (string).
            JSON:
            """;
            _logger.LogInformation("Prompt for fine-tuned model (generating recipe) prepared for dish: {DishName}", dishName);
            // This will use the _chatEndpointResourceName, which should be your fine-tuned Gemini endpoint
            return await CallGeminiForJsonRecipeAsync(prompt, _chatEndpointResourceName, "FineTunedGeneration");
        }

        public RecipeInfo? ExtractJsonFromString(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int startIndex = text.IndexOf('{');
            int endIndex = text.LastIndexOf('}');
            if (startIndex != -1 && endIndex != -1 && endIndex > startIndex)
            {
                string jsonCandidate = text.Substring(startIndex, endIndex - startIndex + 1);
                try { return JsonSerializer.Deserialize<RecipeInfo>(jsonCandidate, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to deserialize JSON from model: {JsonText}", jsonCandidate);
                }
            }
            return null;
        }

        public async Task<string?> GetTranscriptFromYouTubeUrlAsync(string videoUrl)
        {
            var videoIdAttempt = YoutubeExplode.Videos.VideoId.TryParse(videoUrl);
            if (string.IsNullOrWhiteSpace(videoUrl) || videoIdAttempt == null) return "URL video không hợp lệ.";
            var youtube = new YoutubeClient();
            try
            {
                var trackManifest = await youtube.Videos.ClosedCaptions.GetManifestAsync(videoIdAttempt.Value);
                var trackInfo = trackManifest.Tracks.FirstOrDefault(t => t.Language.Code.Equals("vi", StringComparison.OrdinalIgnoreCase)) ?? trackManifest.Tracks.FirstOrDefault();
                if (trackInfo != null) { var captions = await youtube.Videos.ClosedCaptions.GetAsync(trackInfo); return string.Join(Environment.NewLine, captions.Captions.Select(c => c.Text)); }
                return "Không tìm thấy phụ đề.";
            }
            catch (Exception ex) { _logger.LogError(ex, "Error YouTube transcript: {Url}", videoUrl); return null; }
        }

        public async Task<YouTubeVideoData> GetYouTubeVideoDataAsync(string videoUrl)
        {
            _logger.LogInformation("GetYouTubeVideoDataAsync called with URL: {VideoUrl}", videoUrl);
            var videoIdAttempt = YoutubeExplode.Videos.VideoId.TryParse(videoUrl);
            if (string.IsNullOrWhiteSpace(videoUrl) || videoIdAttempt == null)
            {
                _logger.LogWarning("Invalid YouTube URL format: {VideoUrl}", videoUrl);
                return new YouTubeVideoData { ErrorMessage = "URL video không hợp lệ." };
            }

            var youtube = new YoutubeClient();
            try
            {
                var video = await youtube.Videos.GetAsync(videoIdAttempt.Value);
                _logger.LogInformation("Fetched video info for {VideoUrl}: Title='{VideoTitle}'", videoUrl, video.Title);

                string? transcript = null;
                try
                {
                    var trackManifest = await youtube.Videos.ClosedCaptions.GetManifestAsync(videoIdAttempt.Value);
                    var trackInfo = trackManifest.Tracks.FirstOrDefault(t => t.Language.Code.Equals("vi", StringComparison.OrdinalIgnoreCase)) ?? trackManifest.Tracks.FirstOrDefault();
                    if (trackInfo != null)
                    {
                        var captions = await youtube.Videos.ClosedCaptions.GetAsync(trackInfo);
                        transcript = string.Join(Environment.NewLine, captions.Captions.Select(c => c.Text));
                        _logger.LogInformation("Successfully fetched transcript for {VideoUrl}. Transcript length: {TranscriptLength}", videoUrl, transcript.Length);
                    }
                    else
                    {
                        _logger.LogWarning("No suitable transcript track found for {VideoUrl}. Available tracks: {TrackCount}", videoUrl, trackManifest.Tracks.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not get transcript for YouTube URL {VideoUrl}. It might not be available or an error occurred.", videoUrl);
                }
                return new YouTubeVideoData { Title = video.Title, Description = video.Description, Transcript = transcript };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching YouTube video data for URL: {VideoUrl}", videoUrl);
                return new YouTubeVideoData { ErrorMessage = $"Lỗi khi lấy dữ liệu video YouTube: {ex.Message}" };
            }
        }
    }
}
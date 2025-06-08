using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using WEB_CONG_THUC.Models;
using WEB_CONG_THUC.Services;
using WEB_CONG_THUC.Repositories;
using System.Text.RegularExpressions;
using System.Linq;
using Microsoft.Extensions.Logging; // Added for ILogger

namespace WEB_CONG_THUC.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FoodAssistantController : ControllerBase
    {
        private readonly GeminiFoodAssistantService _foodAssistantService;
        private readonly IRecipeRepository _recipeRepository;
        private readonly ILogger<FoodAssistantController> _logger; // Added logger field
        private static readonly Dictionary<string, List<ChatMessage>> _conversationHistories = new Dictionary<string, List<ChatMessage>>();

        // Modified constructor to inject ILogger
        public FoodAssistantController(GeminiFoodAssistantService foodAssistantService, IRecipeRepository recipeRepository, ILogger<FoodAssistantController> logger)
        {
            _foodAssistantService = foodAssistantService;
            _recipeRepository = recipeRepository;
            _logger = logger; // Assign logger
        }

        [HttpPost("process-message")]
        public async Task<IActionResult> ProcessMessage([FromBody] ChatMessageRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.UserInput))
            {
                return BadRequest("User input is required.");
            }

            var sessionId = string.IsNullOrWhiteSpace(request.SessionId) ? System.Guid.NewGuid().ToString() : request.SessionId;
            if (!_conversationHistories.TryGetValue(sessionId, out var history))
            {
                history = new List<ChatMessage>();
                _conversationHistories[sessionId] = history;
            }

            string action = request.ActionType ?? DetermineActionFromInput(request.UserInput);

            object responseData;
            string responseType;

            switch (action)
            {
                case "extractRecipeViaUrl":
                    if (!IsValidYouTubeUrl(request.UserInput))
                    {
                        responseData = "Vui lòng cung cấp một URL YouTube hợp lệ để trích xuất công thức.";
                        responseType = "error";
                        // Sửa lỗi chính tả: dResponseType -> ResponseType
                        return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                    }
                    var recipeInfoFromUrl = await _foodAssistantService.ExtractRecipeFromYouTubeVideoAsync(request.UserInput);
                    if (recipeInfoFromUrl != null)
                    {
                        responseData = recipeInfoFromUrl;
                        responseType = "recipeInfo";
                    }
                    else
                    {
                        responseData = "Không thể trích xuất công thức từ URL được cung cấp. Video có thể không chứa công thức rõ ràng, hoặc transcript không có sẵn/không phù hợp.";
                        responseType = "error";
                    }
                    return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });

                case "getSuggestion":
                default:
                    var suggestion = await _foodAssistantService.GetInteractiveFoodSuggestionAsync(request.UserInput, history);
                    var recipeSearchMatch = Regex.Match(suggestion, @"(?:tìm công thức|công thức món|tìm ngay công thức món)\s*\[([^]]+)\]");

                    if (recipeSearchMatch.Success)
                    {
                        string dishNameUsedForSearch = recipeSearchMatch.Groups[1].Value.Trim();

                        // If the extracted "dish name" appears to be a general question,
                        // then the primary AI likely misinterpreted the user's intent.
                        // In this scenario, return the AI's full suggestion as a normal chat message.
                        if (IsLikelyGeneralQuery(dishNameUsedForSearch))
                        {
                            responseData = suggestion; // Use the full suggestion from the first AI
                            responseType = "suggestion";
                            return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                        }
                        else
                        {
                            // Proceed with the original logic to find the recipe in the DB or generate it via AI
                            string dishNameLower = dishNameUsedForSearch.ToLower();

                            var allRecipes = await _recipeRepository.GetAllAsync();
                            var recipesInDb = allRecipes
                                            .Where(r => r.Title != null && r.Title.ToLower().Contains(dishNameLower))
                                            .Take(10)
                                            .ToList();

                            if (recipesInDb.Any())
                            {
                                var recipeDtos = recipesInDb.Select(r => new RecipeCardDto
                                {
                                    Id = r.Id,
                                    Title = r.Title,
                                    Description = r.Description,
                                    ImageUrl = r.ImageUrl,
                                    PrepTime = r.PrepTime > 0 ? $"{r.PrepTime} phút" : "Không rõ",
                                    CookTime = r.CookTime > 0 ? $"{r.CookTime} phút" : "Không rõ",
                                    Servings = r.Servings > 0 ? $"{r.Servings} người" : "Không rõ",
                                    Ingredients = r.Ingredients,
                                    Instructions = r.Instructions
                                }).ToList();
                                return Ok(new { SessionId = sessionId, ResponseType = "recipeList", Data = recipeDtos, SearchedDishName = dishNameUsedForSearch });
                            }
                            else
                            {
                                var generatedRecipe = await _foodAssistantService.GenerateRecipeFromFineTunedModelAsync(dishNameUsedForSearch);
                                if (generatedRecipe != null)
                                {
                                    responseData = generatedRecipe;
                                    responseType = "recipeInfo";
                                }
                                else
                                {
                                    responseData = suggestion;
                                    responseType = "suggestion";
                                }
                                return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData, SearchedDishName = dishNameUsedForSearch });
                            }
                        }
                    }
                    else
                    {
                        // Đây là cuộc trò chuyện bình thường, AI không xác nhận tìm công thức cụ thể.
                        responseData = suggestion;
                        responseType = "suggestion";
                        return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                    }
            }
        }

        private string DetermineActionFromInput(string userInput)
        {
            _logger.LogInformation("DetermineActionFromInput called with: {UserInput}", userInput);
            bool isValid = IsValidYouTubeUrl(userInput);
            _logger.LogInformation("IsValidYouTubeUrl returned: {IsValid} for input: {UserInput}", isValid, userInput);
            if (isValid)
            {
                return "extractRecipeViaUrl";
            }
            return "getSuggestion";
        }

        private bool IsValidYouTubeUrl(string url)
        {
            _logger.LogInformation("IsValidYouTubeUrl received original URL: '{Url}'", url);
            if (string.IsNullOrWhiteSpace(url))
            {
                _logger.LogInformation("IsValidYouTubeUrl: URL is null or whitespace. Returning false.");
                return false;
            }
            string trimmedUrl = url.Trim();
            _logger.LogInformation("IsValidYouTubeUrl: Trimmed URL is '{TrimmedUrl}'", trimmedUrl);

            bool isMatch = Regex.IsMatch(trimmedUrl, @"^(?:https?://)?(?:www\.)?(?:youtube\.com\/(?:watch\?v=|embed\/|v\/)|youtu\.be\/)([a-zA-Z0-9_-]{11})(?:\S+)?$");
            _logger.LogInformation("IsValidYouTubeUrl: Regex.IsMatch result for '{TrimmedUrl}' is {IsMatch}", trimmedUrl, isMatch);
            return isMatch;
        }

        // New helper method to check if a string is likely a general query
        private bool IsLikelyGeneralQuery(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            string lowerText = text.ToLowerInvariant();
            // Common Vietnamese question phrases/particles
            if (lowerText.Contains("?") ||
                lowerText.Contains("là gì") ||    // what is
                lowerText.Contains("thế nào") ||  // how
                lowerText.Contains("làm sao") ||   // how
                lowerText.Contains("tại sao") ||  // why
                lowerText.Contains("ở đâu") ||   // where
                lowerText.Contains("khi nào") ||  // when
                lowerText.Contains("bao nhiêu") || // how much/many
                lowerText.EndsWith(" vậy") ||     // question particle (added space for more accuracy)
                lowerText.EndsWith(" không") ||   // yes/no question particle (added space)
                lowerText.StartsWith("có phải"))  // is it that...
            {
                return true;
            }
            return false;
        }
    }

    public class ChatMessageRequest // New DTO for combined requests
    {
        public string? SessionId { get; set; }
        public string UserInput { get; set; } = string.Empty;
        public string? ActionType { get; set; } // e.g., "getSuggestion", "extractRecipeViaUrl"
    }

    // Add DTO here to prevent circular dependency issues with JSON serialization
    public class RecipeCardDto
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? ImageUrl { get; set; }
        public string? PrepTime { get; set; }
        public string? CookTime { get; set; }
        public string? Servings { get; set; }
        public string? Ingredients { get; set; }
        public string? Instructions { get; set; }
    }
}
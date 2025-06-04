using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using WEB_CONG_THUC.Models;
using WEB_CONG_THUC.Services;
using WEB_CONG_THUC.Repositories; // Corrected for IRecipeRepository
using System.Text.RegularExpressions; // Already exists, but ensure it's there
using System.Linq; // Added for LINQ operations if needed

namespace WEB_CONG_THUC.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FoodAssistantController : ControllerBase
    {
        private readonly GeminiFoodAssistantService _foodAssistantService;
        private readonly IRecipeRepository _recipeRepository; // Added
        private static readonly Dictionary<string, List<ChatMessage>> _conversationHistories = new Dictionary<string, List<ChatMessage>>();

        public FoodAssistantController(GeminiFoodAssistantService foodAssistantService, IRecipeRepository recipeRepository) // Modified
        {
            _foodAssistantService = foodAssistantService;
            _recipeRepository = recipeRepository; // Added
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

            // Determine action based on ActionType or UserInput content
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
                        return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                    }
                    var recipeInfo = await _foodAssistantService.ExtractRecipeFromYouTubeVideoAsync(request.UserInput);
                    if (recipeInfo != null)
                    {
                        responseData = recipeInfo;
                        responseType = "recipeInfo";
                    }
                    else
                    {
                        responseData = "Không thể trích xuất công thức từ URL được cung cấp. Video có thể không chứa công thức rõ ràng, hoặc transcript không có sẵn/không phù hợp.";
                        responseType = "error";
                    }
                    return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });

                case "getSuggestion":
                default: // Default to suggestion if action is unknown or not provided
                    var suggestion = await _foodAssistantService.GetInteractiveFoodSuggestionAsync(request.UserInput, history);

                    // Check if the suggestion is a request to find a recipe
                    // Corrected Regex
                    var recipeSearchMatch = Regex.Match(suggestion, @"(?:tìm công thức|công thức món|tìm ngay công thức món)\s*\[([^]]+)\]");

                    if (recipeSearchMatch.Success)
                    {
                        string dishNameUsedForSearch = recipeSearchMatch.Groups[1].Value.Trim();
                        string dishNameLower = dishNameUsedForSearch.ToLower();

                        var allRecipes = await _recipeRepository.GetAllAsync();
                        var recipes = allRecipes
                                        .Where(r => r.Title != null && r.Title.ToLower().Contains(dishNameLower))
                                        .Take(10) // Vẫn giới hạn số lượng trả về ban đầu
                                        .ToList();

                        if (recipes.Any())
                        {
                            var recipeDtos = recipes.Select(r => new RecipeCardDto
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
                            // Include SearchedDishName in the response
                            return Ok(new { SessionId = sessionId, ResponseType = "recipeList", Data = recipeDtos, SearchedDishName = dishNameUsedForSearch });
                        }
                        else
                        {
                            responseData = $"Xin lỗi, tôi không tìm thấy công thức nào cho món '{dishNameUsedForSearch}' trên trang web của chúng ta. Bạn có muốn thử tìm món khác không?";
                            responseType = "suggestion";
                            // Include SearchedDishName here as well if you want to display it with the suggestion
                            return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData, SearchedDishName = dishNameUsedForSearch });
                        }
                    }
                    else
                    {
                        responseData = suggestion;
                        responseType = "suggestion";
                        // No specific SearchedDishName here if it wasn't a direct recipe search
                        return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                    }
            }
            // Fallback return, should ideally be unreachable if all paths in switch return
            // However, to satisfy compiler, ensure all paths return a value or have a default return.
            // If action is not 'extractRecipeViaUrl' or 'getSuggestion', this might be hit.
            // Consider adding a default case to the switch for unknown actions.
            return Ok(new { SessionId = sessionId, ResponseType = "error", Data = "Hành động không xác định." });
        }

        private string DetermineActionFromInput(string userInput)
        {
            if (IsValidYouTubeUrl(userInput))
            {
                return "extractRecipeViaUrl";
            }
            return "getSuggestion";
        }

        private bool IsValidYouTubeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            // Corrected Regex for YouTube URLs
            return Regex.IsMatch(url, @"^(https?:\/\/)?(www\.)?(youtube\.com\/watch\?v=|youtu\.be\/)([\w-]+)");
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
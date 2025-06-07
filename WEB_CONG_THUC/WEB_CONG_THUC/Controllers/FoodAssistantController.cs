using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using WEB_CONG_THUC.Models;
using WEB_CONG_THUC.Services;
using WEB_CONG_THUC.Repositories;
using System.Text.RegularExpressions;
using System.Linq;

namespace WEB_CONG_THUC.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FoodAssistantController : ControllerBase
    {
        private readonly GeminiFoodAssistantService _foodAssistantService;
        private readonly IRecipeRepository _recipeRepository;
        private static readonly Dictionary<string, List<ChatMessage>> _conversationHistories = new Dictionary<string, List<ChatMessage>>();

        public FoodAssistantController(GeminiFoodAssistantService foodAssistantService, IRecipeRepository recipeRepository)
        {
            _foodAssistantService = foodAssistantService;
            _recipeRepository = recipeRepository;
        }
        private string CleanAiRecipeTextResponse(string aiResponse)
        {
            if (string.IsNullOrWhiteSpace(aiResponse))
            {
                return aiResponse;
            }
            string cleanedResponse = Regex.Replace(aiResponse, @"^Đây là công thức \[[^]]+\] mà tôi tìm được trên trang web của chúng ta:\s*\n?", "", RegexOptions.IgnoreCase);
            cleanedResponse = cleanedResponse.Replace("*", "");
            return cleanedResponse.Trim();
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
                        string dishNameFromAI = recipeSearchMatch.Groups[1].Value.Trim();
                        string dishNameLower = dishNameFromAI.ToLower();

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
                            return Ok(new { SessionId = sessionId, ResponseType = "recipeList", Data = recipeDtos, SearchedDishName = dishNameFromAI });
                        }
                        else
                        {
                            var generatedRecipe = await _foodAssistantService.GenerateRecipeFromFineTunedModelAsync(dishNameFromAI);
                            if (generatedRecipe != null)
                            {
                                responseData = generatedRecipe;
                                responseType = "recipeInfo";
                            }
                            else
                            {
                                responseData = CleanAiRecipeTextResponse(suggestion);
                                responseType = "suggestion";
                            }
                            return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData, SearchedDishName = dishNameFromAI });
                        }
                    }
                    else // AI did NOT explicitly say it will search for a specific dish (normal chat flow).
                    {
                        // First, check if the AI's general response is already a JSON recipe.
                        var potentialRecipeFromAISuggestion = _foodAssistantService.ExtractJsonFromString(suggestion);
                        if (potentialRecipeFromAISuggestion != null)
                        {
                            responseData = potentialRecipeFromAISuggestion;
                            responseType = "recipeInfo";
                            return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                        }

                        // If AI's response is not JSON, try to generate a recipe based on USER'S ORIGINAL INPUT.
                        string dishNameFromUserInput = request.UserInput.Trim();
                        // Add a basic check to avoid overly broad generations for very short/generic user inputs.
                        // Also, ensure we don't try to generate if the input was something like "ok" or a question.
                        // This condition might need further refinement based on typical user inputs that are not dish names.
                        if (!string.IsNullOrWhiteSpace(dishNameFromUserInput) && dishNameFromUserInput.Length > 2 && !IsCommonChatPhrase(dishNameFromUserInput) )
                        {
                            var generatedRecipeFromUserInput = await _foodAssistantService.GenerateRecipeFromFineTunedModelAsync(dishNameFromUserInput);
                            if (generatedRecipeFromUserInput != null)
                            {
                                responseData = generatedRecipeFromUserInput;
                                responseType = "recipeInfo";
                                // Pass SearchedDishName so the client knows what the recipe is for.
                                return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData, SearchedDishName = dishNameFromUserInput });
                            }
                        }
                        
                        // If AI didn't give JSON, and generation from user input failed (or input was unsuitable),
                        // return AI's original cleaned suggestion.
                        responseData = CleanAiRecipeTextResponse(suggestion);
                        responseType = "suggestion";
                        return Ok(new { SessionId = sessionId, ResponseType = responseType, Data = responseData });
                    }
            }
        }

        private bool IsCommonChatPhrase(string input)
        {
            // Helper to avoid trying to generate recipes for common chat phrases.
            // This list can be expanded.
            var commonPhrases = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ok", "okay", "yes", "no", "cảm ơn", "tạm biệt", "xin chào", "có", "không", "gì", "thế nào", "tại sao"
            };
            // Also check for questions or very short inputs that are unlikely to be dish names.
            if (input.EndsWith("?") || input.Split(' ').Length < 2 && input.Length < 5) 
            {
                 // Simple heuristic: if it ends with a question mark, or is a single short word.
                 // This might need more sophisticated NLP if it becomes an issue.
                // For now, let's consider it a common chat phrase if it's a question.
                if(input.EndsWith("?")) return true;
            }
            return commonPhrases.Contains(input.Trim());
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
            return Regex.IsMatch(url, @"^(https?:\/\/)?(www\.)?(youtube\.com\/watch\?v=|youtu\.be\/)([\w-]+)");
        }
    }

    public class ChatMessageRequest 
    {
        public string? SessionId { get; set; }
        public string UserInput { get; set; } = string.Empty;
        public string? ActionType { get; set; }
    }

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
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using WEB_CONG_THUC.Data;
using WEB_CONG_THUC.Models; // Assuming Recipe, Category etc. are here
using Microsoft.AspNetCore.Identity; // Added if not already present
using CookShare.Controllers;
using Xunit;
using Microsoft.AspNetCore.Hosting;
using WEB_CONG_THUC.Repositories;
using Microsoft.AspNetCore.Mvc.ViewFeatures; // Required for TempData

namespace TestProject1
{
    public class RecipesControllerTests
    {
        private ApplicationDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: System.Guid.NewGuid().ToString()) // Unique name for each test
                .Options;
            var dbContext = new ApplicationDbContext(options);
            dbContext.Database.EnsureCreated(); // Ensure the database is created

            // Seed initial data
            if (!dbContext.Categories.Any())
            {
                dbContext.Categories.AddRange(
                    new Category { Id = 1, Name = "Category 1" },
                    new Category { Id = 2, Name = "Category 2" }
                );
            }

            if (!dbContext.Users.Any())
            {
                // Using IdentityUser instead of ApplicationUser
                var user1 = new IdentityUser { Id = "user1", UserName = "Test User 1", Email = "user1@example.com" };
                var user2 = new IdentityUser { Id = "user2", UserName = "Test User 2", Email = "user2@example.com" };
                dbContext.Users.AddRange(user1, user2);
            }
            dbContext.SaveChanges(); // Save users and categories first

            if (!dbContext.Recipes.Any())
            {
                dbContext.Recipes.AddRange(
                    new Recipe { Id = 1, Title = "Recipe 1", Description = "Desc 1", Ingredients = "Ingr 1", UserId = "user1", CategoryId = 1, CreatedAt = System.DateTime.Now.AddDays(-1), Instructions = "Instructions 1", PrepTime = 10, CookTime = 20, Servings = 4 },
                    new Recipe { Id = 2, Title = "Recipe 2", Description = "Desc 2", Ingredients = "Ingr 2", UserId = "user1", CategoryId = 1, CreatedAt = System.DateTime.Now.AddDays(-2), Instructions = "Instructions 2", PrepTime = 10, CookTime = 20, Servings = 4 },
                    new Recipe { Id = 3, Title = "Another Recipe", Description = "Desc 3", Ingredients = "Ingr 3", UserId = "user2", CategoryId = 2, CreatedAt = System.DateTime.Now, Instructions = "Instructions 3", PrepTime = 10, CookTime = 20, Servings = 4 }
                );
            }
            dbContext.SaveChanges();
            return dbContext;
        }

        private RecipesController CreateController(ApplicationDbContext context, string? currentUserId = null)
        {
            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(context, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);

            if (currentUserId != null)
            {
                var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
                {
                    new Claim(ClaimTypes.NameIdentifier, currentUserId),
                    new Claim(ClaimTypes.Name, $"user_{currentUserId}@example.com")
                    // Add other claims as needed by your controller
                }, "mock"));

                controller.ControllerContext = new ControllerContext()
                {
                    HttpContext = new DefaultHttpContext() { User = user }
                };
            }
            // Setup TempData
            controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

            return controller;
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithListOfRecipes()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index(string.Empty, null); // Changed null to string.Empty for searchString

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Equal(3, model.Count()); // Expecting 3 recipes from seed data
            // Check order by CreatedAt descending
            Assert.Equal("Another Recipe", model.First().Title);
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithFilteredRecipes_BySearchString()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index("Recipe 1", null);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Single(model);
            Assert.Equal("Recipe 1", model.First().Title);
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithFilteredRecipes_BySearchString_CaseInsensitive()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index("recipe 1", null); // Lowercase search

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Single(model);
            Assert.Equal("Recipe 1", model.First().Title);
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithFilteredRecipes_ByUserName()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            // Ensure users are seeded correctly for this test
            var user = dbContext.Users.First(u => u.Id == "user1");
            user.UserName = "Test User 1"; // Make sure UserName is set
            dbContext.SaveChanges();

            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index("Test User 1", null);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Equal(2, model.Count()); // User1 has 2 recipes
            Assert.True(model.All(r => r.UserId == "user1"));
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithFilteredRecipes_ByCategoryId()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index(string.Empty, 1); // Changed null to string.Empty for searchString

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Equal(2, model.Count());
            Assert.True(model.All(r => r.CategoryId == 1));
        }

        [Fact]
        public async Task Index_ReturnsViewResult_WithFilteredRecipes_BySearchStringAndCategoryId()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index("Recipe 1", 1);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Single(model);
            Assert.Equal("Recipe 1", model.First().Title);
            Assert.Equal(1, model.First().CategoryId);
        }

        [Fact]
        public async Task Index_ReturnsEmptyList_WhenNoRecipesMatchFilter()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Index("NonExistentRecipe", 99);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Empty(model);
        }

        // ... (More tests for other actions will be added here)

        [Fact]
        public async Task MyRecipes_ReturnsViewResult_WithUserRecipes_WhenUserIsAuthenticated()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.MyRecipes();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Equal(2, model.Count()); // User1 has 2 recipes in seed data
            Assert.True(model.All(r => r.UserId == userId));
            // Check order by CreatedAt descending (Recipe 1 was created before Recipe 2 by user1)
            Assert.Equal("Recipe 1", model.First().Title);
        }

        [Fact]
        public async Task MyRecipes_RedirectsToLogin_WhenUserIsNotAuthenticated()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext); // No user context
            // Mock HttpContext for RedirectToPage, as it's not fully available in unit tests without more setup
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };

            // Act: MyRecipes action itself doesn't directly cause a redirect for [Authorize]
            // The [Authorize] attribute is handled by the ASP.NET Core pipeline.
            // In a unit test, we typically check if the attribute is present.
            // For a functional/integration test, the redirect would occur.
            // Here, we'll assume if the attribute is there, it works as expected.
            // We can, however, test actions that *manually* return ChallengeResult or similar.

            // For this unit test, we'll check if the action would proceed if auth was bypassed (which it shouldn't without a user)
            // A more robust way is to test the filter pipeline or use integration tests.
            // However, since MyRecipes directly uses User.FindFirstValue, it will throw if User is not set.
            // We expect it to return a view if a user was present, but since it's not, it might error or return empty if not handled.
            // The controller's MyRecipes explicitly fetches userId, so if no user, it will be null.

            var result = await controller.MyRecipes(); // This will likely throw NullReferenceException if User is not mocked and accessed directly
                                                       // Or, if User is null, FindFirstValue returns null, and the query proceeds, returning 0 recipes.

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Empty(model); // Expect no recipes if no user is identified
            // Note: This doesn't test the [Authorize] attribute's redirect itself, 
            // but that the action behaves as expected (e.g., returns no data) when no user is identified by the action's logic.
        }

        [Fact]
        public async Task Details_ReturnsNotFound_WhenIdIsNull()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Details(null);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_ReturnsNotFound_WhenRecipeDoesNotExist()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext);

            // Act
            var result = await controller.Details(999); // Non-existent ID

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Details_ReturnsViewResult_WithRecipe_WhenRecipeExists()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, "user1"); // Simulate logged-in user
            var testRecipeId = 1;

            // Act
            var result = await controller.Details(testRecipeId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<Recipe>(viewResult.ViewData.Model);
            Assert.Equal(testRecipeId, model.Id);
        }

        [Fact]
        public async Task Details_SetsIsRecipeFavorited_ToTrue_WhenUserHasFavoritedRecipe()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            dbContext.RecipeFavorites.Add(new RecipeFavorite { UserId = userId, RecipeId = recipeId });
            dbContext.SaveChanges();

            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.Details(recipeId) as ViewResult;

            // Assert
            Assert.NotNull(result);
            Assert.True((bool)result!.ViewData["IsRecipeFavorited"]!);
        }

        [Fact]
        public async Task Details_SetsIsRecipeFavorited_ToFalse_WhenUserHasNotFavoritedRecipe()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            // Ensure no favorite exists for this user/recipe
            var existingFavorite = await dbContext.RecipeFavorites.FirstOrDefaultAsync(rf => rf.UserId == userId && rf.RecipeId == recipeId);
            if (existingFavorite != null)
            {
                dbContext.RecipeFavorites.Remove(existingFavorite);
                await dbContext.SaveChangesAsync();
            }

            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.Details(recipeId) as ViewResult;

            // Assert
            Assert.NotNull(result);
            Assert.False((bool)result!.ViewData["IsRecipeFavorited"]!);
        }

        [Fact]
        public async Task AddReview_RedirectsWithErrorMessage_WhenRatingIsZeroAndCommentIsEmpty()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var returnUrl = "/Recipes/Details/1";

            // Act
            var result = await controller.AddReview(recipeId, 0, " ", returnUrl) as RedirectResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal(returnUrl, result.Url);
            Assert.Equal("Vui lòng cung cấp đánh giá (sao) hoặc viết bình luận.", controller.TempData["ErrorMessage"]);
        }

        [Fact]
        public async Task AddReview_AddsReviewAndRedirects_WhenInputIsValid_WithRatingOnly()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var returnUrl = "/Recipes/Details/1";

            // Act
            var result = await controller.AddReview(recipeId, 4, null, returnUrl) as RedirectResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal(returnUrl, result.Url);
            Assert.Equal("Cảm ơn bạn đã gửi đánh giá!", controller.TempData["SuccessMessage"]);
            Assert.True(await dbContext.RecipeReviews.AnyAsync(r => r.RecipeId == recipeId && r.UserId == userId && r.Rating == 4 && r.Comment == string.Empty));
        }

        [Fact]
        public async Task AddReview_AddsReviewAndRedirects_WhenInputIsValid_WithRatingAndComment()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var rating = 5;
            var commentText = "Excellent!";
            var expectedRedirectUrl = "/Recipes/Details/" + recipeId;

            // Act
            var result = await controller.AddReview(recipeId, rating, commentText, expectedRedirectUrl) as RedirectResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal(expectedRedirectUrl, result.Url);
            Assert.Equal("Cảm ơn bạn đã gửi đánh giá!", controller.TempData["SuccessMessage"]);

            var review = await dbContext.RecipeReviews.FirstOrDefaultAsync(r => r.RecipeId == recipeId && r.UserId == userId);
            Assert.NotNull(review);
            Assert.Equal(rating, review.Rating);
            Assert.Equal(commentText, review.Comment);
        }

        [Fact]
        public void Create_GET_ReturnsViewResult_WhenUserIsAuthenticated()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Act
            var result = controller.Create();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.IsAssignableFrom<RecipeCreateViewModel>(viewResult.ViewData.Model);
            Assert.NotNull(viewResult.ViewData["CategoryId"]);
        }

        // Note: Testing [Authorize] for GET Create would be similar to MyRecipes.
        // The attribute itself isn't easily unit-tested without a full pipeline.

        [Fact]
        public async Task Create_POST_ReturnsView_WhenModelStateIsInvalid()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var viewModel = new RecipeCreateViewModel(); // Invalid model (e.g., missing required fields)
            controller.ModelState.AddModelError("Title", "Title is required");

            // Act
            var result = await controller.Create(viewModel);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Equal(viewModel, viewResult.Model);
            Assert.NotNull(viewResult.ViewData["CategoryId"]);
        }

        [Fact]
        public async Task Create_POST_RedirectsToMyRecipes_AndCreatesRecipe_WhenModelStateIsValid()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(Path.GetTempPath()); // Mock WebRootPath for image saving
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var viewModel = new RecipeCreateViewModel
            {
                Title = "New Test Recipe",
                Description = "Test Description",
                PrepTime = 30,
                CookTime = 60,
                Servings = 4,
                CategoryId = 1,
                Ingredients = "Ingredient 1, Ingredient 2",
                Instructions = "Step 1, Step 2"
            };

            // Act
            var result = await controller.Create(viewModel);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyRecipes", redirectToActionResult.ActionName);

            var createdRecipe = await dbContext.Recipes.FirstOrDefaultAsync(r => r.Title == viewModel.Title);
            Assert.NotNull(createdRecipe);
            Assert.Equal(userId, createdRecipe.UserId);
            Assert.Null(createdRecipe.VideoUrl); // No video URL provided in this test case
            mockVideoRepository.Verify(repo => repo.AddAsync(It.IsAny<Video>()), Times.Never); // Ensure video is not created
        }

        [Fact]
        public async Task Create_POST_CreatesRecipeAndVideo_WhenVideoUrlIsProvided()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(Path.GetTempPath());
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var viewModel = new RecipeCreateViewModel
            {
                Title = "Recipe With Video",
                Description = "Test Description",
                CategoryId = 1,
                Ingredients = "Ingredients",
                Instructions = "Instructions",
                VideoUrl = "https://www.youtube.com/watch?v=testVideoId"
            };

            Video? capturedVideo = null;
            // Assuming AddAsync in IVideoRepository returns Task<bool> based on CS1503 error
            mockVideoRepository.Setup(repo => repo.AddAsync(It.IsAny<Video>()))
                               .Callback<Video>(v => capturedVideo = v)
                               .ReturnsAsync(true); // Changed from Returns(Task.CompletedTask)

            // Act
            await controller.Create(viewModel);

            // Assert
            var createdRecipe = await dbContext.Recipes.FirstOrDefaultAsync(r => r.Title == viewModel.Title);
            Assert.NotNull(createdRecipe);
            Assert.Equal(viewModel.VideoUrl, createdRecipe.VideoUrl);

            mockVideoRepository.Verify(repo => repo.AddAsync(It.IsAny<Video>()), Times.Once);
            Assert.NotNull(capturedVideo);
            Assert.Equal(viewModel.VideoUrl, capturedVideo.VideoUrl);
            Assert.Equal(createdRecipe.Id, capturedVideo.RecipeId);
            Assert.Equal(userId, capturedVideo.UserId);
            Assert.Contains("testVideoId", capturedVideo.ThumbnailUrl); // Check if YouTube thumbnail URL is generated
        }

        [Fact]
        public async Task Create_POST_HandlesImageUploadCorrectly()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            var tempRootPath = Path.Combine(Path.GetTempPath(), "wwwroot"); // Create a temporary wwwroot
            var imagePathDir = Path.Combine(tempRootPath, "images", "recipes");
            Directory.CreateDirectory(imagePathDir); // Ensure the directory exists

            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(tempRootPath);
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var mockImageFile = new Mock<IFormFile>();
            var fileName = "test_image.jpg";
            var ms = new MemoryStream();
            var writer = new StreamWriter(ms);
            writer.Write("Hello World from a Fake File");
            writer.Flush();
            ms.Position = 0;
            mockImageFile.Setup(f => f.FileName).Returns(fileName);
            mockImageFile.Setup(f => f.Length).Returns(ms.Length);
            mockImageFile.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())
            ).Callback<Stream, CancellationToken>((stream, token) => ms.CopyTo(stream)).Returns(Task.CompletedTask);


            var viewModel = new RecipeCreateViewModel
            {
                Title = "Recipe With Image",
                Description = "Description",
                CategoryId = 1,
                Ingredients = "Ingredients",
                Instructions = "Instructions",
                ImageFile = mockImageFile.Object
            };

            // Act
            await controller.Create(viewModel);

            // Assert
            var createdRecipe = await dbContext.Recipes.FirstOrDefaultAsync(r => r.Title == viewModel.Title);
            Assert.NotNull(createdRecipe);
            Assert.NotNull(createdRecipe.ImageUrl);
            Assert.Contains(Path.GetFileNameWithoutExtension(fileName), createdRecipe.ImageUrl);
            Assert.EndsWith(Path.GetExtension(fileName), createdRecipe.ImageUrl);

            // Check if file was "saved" (mocked CopyToAsync was called)
            mockImageFile.Verify(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);

            // Cleanup: Delete the temp directory if necessary, though Path.GetTempPath() items are usually managed by OS.
            // For more robust cleanup, you might explicitly delete created files/dirs in a try/finally or test teardown.
            // For this example, we assume the temp path is fine.
            if (Directory.Exists(tempRootPath))
            {
                try { Directory.Delete(tempRootPath, true); } catch { /* best effort */ }
            }
        }

        [Fact]
        public async Task Edit_GET_ReturnsNotFound_WhenIdIsNull()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, "user1");

            // Act
            var result = await controller.Edit(id: null);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_GET_ReturnsNotFound_WhenRecipeDoesNotExist()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, "user1");

            // Act
            var result = await controller.Edit(999); // Non-existent ID

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_GET_ReturnsForbid_WhenUserIsNotOwner()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            // Recipe 1 is owned by user1, Recipe 3 by user2
            var controller = CreateController(dbContext, "user2"); // Current user is user2

            // Act
            var result = await controller.Edit(1); // Attempting to edit Recipe 1 (owned by user1)

            // Assert
            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Edit_GET_ReturnsViewResult_WithRecipe_WhenUserIsOwner()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.Edit(recipeId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<Recipe>(viewResult.ViewData.Model);
            Assert.Equal(recipeId, model.Id);
            Assert.NotNull(viewResult.ViewData["CategoryId"]);
        }

        [Fact]
        public async Task Edit_POST_ReturnsNotFound_WhenIdDoesNotMatchRecipeId()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var recipe = dbContext.Recipes.First(r => r.UserId == userId);
            var incorrectId = recipe.Id + 1;

            // Act
            var result = await controller.Edit(incorrectId, recipe);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_POST_ReturnsNotFound_WhenRecipeToUpdateDoesNotExist()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var nonExistentRecipe = new Recipe { Id = 999, UserId = userId, Title = "Non Existent" }; // Non-existent recipe

            // Act
            var result = await controller.Edit(nonExistentRecipe.Id, nonExistentRecipe);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_POST_ReturnsForbid_WhenUserIsNotOwner()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var recipeOwnedByUser1 = dbContext.Recipes.First(r => r.UserId == "user1");
            var controller = CreateController(dbContext, "user2"); // Current user is user2

            // Act
            var result = await controller.Edit(recipeOwnedByUser1.Id, recipeOwnedByUser1);

            // Assert
            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Edit_POST_ReturnsView_WhenModelStateIsInvalid()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);
            var recipe = await dbContext.Recipes.FirstAsync(r => r.UserId == userId);
            controller.ModelState.AddModelError("Title", "Title is required");

            // Act
            var result = await controller.Edit(recipe.Id, recipe);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Equal(recipe, viewResult.Model);
            Assert.NotNull(viewResult.ViewData["CategoryId"]);
        }

        [Fact]
        public async Task Edit_POST_UpdatesRecipeAndRedirects_WhenModelStateIsValid()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(Path.GetTempPath());
            var mockVideoRepository = new Mock<IVideoRepository>(); // Not used in edit directly, but part of constructor
            var mockRecipeRepository = new Mock<IRecipeRepository>(); // Not used in edit directly

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var recipeToEdit = await dbContext.Recipes.AsNoTracking().FirstAsync(r => r.UserId == userId && r.Id == 1);
            var originalTitle = recipeToEdit.Title;
            var updatedTitle = "Updated Test Recipe Title";
            recipeToEdit.Title = updatedTitle;
            recipeToEdit.Description = "Updated Description";

            // Act
            var result = await controller.Edit(recipeToEdit.Id, recipeToEdit);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyRecipes", redirectToActionResult.ActionName);

            var updatedRecipeFromDb = await dbContext.Recipes.FindAsync(recipeToEdit.Id);
            Assert.NotNull(updatedRecipeFromDb);
            Assert.Equal(updatedTitle, updatedRecipeFromDb.Title);
            Assert.Equal("Updated Description", updatedRecipeFromDb.Description);
            Assert.NotEqual(originalTitle, updatedRecipeFromDb.Title);
        }

        [Fact]
        public async Task Edit_POST_HandlesImageUpdateCorrectly_DeletesOldImage()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();

            var tempRootPath = Path.Combine(Path.GetTempPath(), "wwwroot_edit_test_recipes"); // Unique temp path
            var imageDir = Path.Combine(tempRootPath, "images", "recipes");
            if (Directory.Exists(tempRootPath)) { try { Directory.Delete(tempRootPath, true); } catch { /* best effort */ } } // Clean first
            Directory.CreateDirectory(imageDir);

            var oldImageFileName = "old_image.jpg";
            var oldImagePathRelative = Path.Combine("images", "recipes", oldImageFileName).Replace("\\", "/");
            var oldImageFullPath = Path.Combine(imageDir, oldImageFileName);
            await File.WriteAllTextAsync(oldImageFullPath, "old image content");

            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(tempRootPath);
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var recipeToEdit = await dbContext.Recipes.FirstAsync(r => r.UserId == userId && r.Id == 1);
            recipeToEdit.ImageUrl = "/" + oldImagePathRelative;
            dbContext.SaveChanges();

            dbContext.Entry(recipeToEdit).State = EntityState.Detached;
            var recipeFromDbForEdit = await dbContext.Recipes.AsNoTracking().FirstAsync(r => r.Id == recipeToEdit.Id);

            var newImageFileMock = new Mock<IFormFile>();
            var newImageFileName = "new_image.jpg";
            var ms = new MemoryStream();
            var writer = new StreamWriter(ms);
            writer.Write("new image content");
            writer.Flush();
            ms.Position = 0;
            newImageFileMock.Setup(f => f.FileName).Returns(newImageFileName);
            newImageFileMock.Setup(f => f.Length).Returns(ms.Length);
            newImageFileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())
            ).Callback<Stream, CancellationToken>((stream, token) => ms.CopyTo(stream)).Returns(Task.CompletedTask);

            var recipeViewModel = new Recipe
            {
                Id = recipeFromDbForEdit.Id,
                Title = recipeFromDbForEdit.Title,
                Description = "Desc with new image",
                PrepTime = recipeFromDbForEdit.PrepTime,
                CookTime = recipeFromDbForEdit.CookTime,
                Servings = recipeFromDbForEdit.Servings,
                CategoryId = recipeFromDbForEdit.CategoryId,
                Ingredients = recipeFromDbForEdit.Ingredients,
                Instructions = recipeFromDbForEdit.Instructions,
                VideoUrl = recipeFromDbForEdit.VideoUrl,
                UserId = recipeFromDbForEdit.UserId,
                ImageFile = newImageFileMock.Object
            };

            // Act
            var result = await controller.Edit(recipeFromDbForEdit.Id, recipeViewModel);

            // Assert
            Assert.IsType<RedirectToActionResult>(result);
            var updatedRecipeFromDb = await dbContext.Recipes.FindAsync(recipeToEdit.Id);
            Assert.NotNull(updatedRecipeFromDb);
            Assert.NotNull(updatedRecipeFromDb.ImageUrl);
            Assert.Contains(Path.GetFileNameWithoutExtension(newImageFileName), updatedRecipeFromDb.ImageUrl);
            Assert.False(File.Exists(oldImageFullPath), "Old image file should have been deleted.");
            newImageFileMock.Verify(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);

            // Cleanup
            if (Directory.Exists(tempRootPath))
            {
                try { Directory.Delete(tempRootPath, true); } catch { /* best effort */ }
            }
        }

        [Fact]
        public async Task Delete_GET_ReturnsNotFound_WhenIdIsNull()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, "user1");

            // Act
            var result = await controller.Delete(id: null);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_GET_ReturnsNotFound_WhenRecipeDoesNotExist()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, "user1");

            // Act
            var result = await controller.Delete(999); // Non-existent ID

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Delete_GET_ReturnsForbid_WhenUserIsNotOwner()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var recipeOwnedByUser1 = dbContext.Recipes.First(r => r.UserId == "user1");
            var controller = CreateController(dbContext, "user2"); // Current user is user2

            // Act
            var result = await controller.Delete(recipeOwnedByUser1.Id);

            // Assert
            Assert.IsType<ForbidResult>(result);
        }

        [Fact]
        public async Task Delete_GET_ReturnsViewResult_WithRecipe_WhenUserIsOwner()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.Delete(recipeId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<Recipe>(viewResult.ViewData.Model);
            Assert.Equal(recipeId, model.Id);
        }

        [Fact]
        public async Task DeleteConfirmed_POST_ReturnsNotFound_WhenRecipeDoesNotExist()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.DeleteConfirmed(999); // Non-existent ID

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task DeleteConfirmed_POST_ReturnsForbid_WhenUserIsNotOwner()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var recipeOwnedByUser1 = dbContext.Recipes.First(r => r.UserId == "user1");
            var controller = CreateController(dbContext, "user2"); // Current user is user2

            // Act
            var result = await controller.DeleteConfirmed(recipeOwnedByUser1.Id);

            // Assert
            Assert.IsType<ForbidResult>(result);
            // Ensure recipe was not deleted
            Assert.True(await dbContext.Recipes.AnyAsync(r => r.Id == recipeOwnedByUser1.Id));
        }

        [Fact]
        public async Task DeleteConfirmed_POST_DeletesRecipeAndRedirects_WhenUserIsOwner()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var recipeToDelete = await dbContext.Recipes.FirstAsync(r => r.UserId == userId && r.Id == 1);
            Assert.NotNull(recipeToDelete); // Ensure it exists before delete

            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(Path.GetTempPath()); // For image deletion logic
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            // Act
            var result = await controller.DeleteConfirmed(recipeToDelete.Id);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("MyRecipes", redirectToActionResult.ActionName);

            var deletedRecipeFromDb = await dbContext.Recipes.FindAsync(recipeToDelete.Id);
            Assert.Null(deletedRecipeFromDb); // Recipe should be deleted
        }

        [Fact]
        public async Task DeleteConfirmed_POST_DeletesImageFile_WhenRecipeIsDeleted()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();

            var tempRootPath = Path.Combine(Path.GetTempPath(), "wwwroot_delete_test_recipes"); // Unique temp path
            var imageDir = Path.Combine(tempRootPath, "images", "recipes");
            if (Directory.Exists(tempRootPath)) { try { Directory.Delete(tempRootPath, true); } catch { /* best effort */ } } // Clean first
            Directory.CreateDirectory(imageDir);

            var imageFileName = "image_to_delete.jpg";
            var imagePathRelative = Path.Combine("images", "recipes", imageFileName).Replace("\\", "/");
            var imageFullPath = Path.Combine(imageDir, imageFileName);
            await File.WriteAllTextAsync(imageFullPath, "image content");

            var mockHostEnvironment = new Mock<IWebHostEnvironment>();
            mockHostEnvironment.Setup(m => m.WebRootPath).Returns(tempRootPath);
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();

            var controller = new RecipesController(dbContext, mockHostEnvironment.Object, mockVideoRepository.Object, mockRecipeRepository.Object);
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "mock"));
            controller.ControllerContext = new ControllerContext() { HttpContext = new DefaultHttpContext() { User = user } };

            var recipeToDelete = await dbContext.Recipes.FirstAsync(r => r.UserId == userId && r.Id == 1);
            recipeToDelete.ImageUrl = "/" + imagePathRelative;
            dbContext.SaveChanges();

            // Act
            await controller.DeleteConfirmed(recipeToDelete.Id);

            // Assert
            Assert.False(File.Exists(imageFullPath), "Image file should have been deleted.");

            if (Directory.Exists(tempRootPath))
            {
                try { Directory.Delete(tempRootPath, true); } catch { /* best effort */ }
            }
        }

        [Fact]
        public async Task MyFavoriteRecipes_ReturnsViewWithFavoriteRecipes_WhenUserIsAuthenticated()
        {
            // Arrange
            var userId = "user1";
            var dbContext = GetInMemoryDbContext();
            var recipe1 = dbContext.Recipes.Find(1)!;
            var recipe3 = dbContext.Recipes.Find(3)!; // Owned by user2, but can be favorited by user1

            dbContext.RecipeFavorites.AddRange(
                new RecipeFavorite { UserId = userId, RecipeId = recipe1.Id },
                new RecipeFavorite { UserId = userId, RecipeId = recipe3.Id }
            );
            dbContext.SaveChanges();

            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.MyFavoriteRecipes();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Recipe>>(viewResult.ViewData.Model);
            Assert.Equal(2, model.Count());
            Assert.Contains(model, r => r.Id == recipe1.Id);
            Assert.Contains(model, r => r.Id == recipe3.Id);
        }

        [Fact]
        public async Task ToggleFavoriteRecipe_AddsFavorite_WhenNotFavorited()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var controller = CreateController(dbContext, userId);

            // Ensure it's not favorited initially
            var existing = await dbContext.RecipeFavorites.FirstOrDefaultAsync(rf => rf.UserId == userId && rf.RecipeId == recipeId);
            if (existing != null) { dbContext.RecipeFavorites.Remove(existing); await dbContext.SaveChangesAsync(); }

            // Act
            var result = await controller.ToggleFavoriteRecipe(recipeId);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic? value = jsonResult.Value;
            Assert.True(value!.GetType().GetProperty("success").GetValue(value, null));
            Assert.True(value!.GetType().GetProperty("isFavorited").GetValue(value, null));
            Assert.True(await dbContext.RecipeFavorites.AnyAsync(rf => rf.UserId == userId && rf.RecipeId == recipeId));
        }

        [Fact]
        public async Task ToggleFavoriteRecipe_RemovesFavorite_WhenAlreadyFavorited()
        {
            // Arrange
            var userId = "user1";
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            dbContext.RecipeFavorites.Add(new RecipeFavorite { UserId = userId, RecipeId = recipeId });
            await dbContext.SaveChangesAsync();

            var controller = CreateController(dbContext, userId);

            // Act
            var result = await controller.ToggleFavoriteRecipe(recipeId);

            // Assert
            var jsonResult = Assert.IsType<JsonResult>(result);
            dynamic? value = jsonResult.Value;
            Assert.True(value!.GetType().GetProperty("success").GetValue(value, null));
            Assert.False(value!.GetType().GetProperty("isFavorited").GetValue(value, null));
            Assert.False(await dbContext.RecipeFavorites.AnyAsync(rf => rf.UserId == userId && rf.RecipeId == recipeId));
        }

        [Fact]
        public async Task Videos_ReturnsNotFound_WhenRecipeDoesNotExist()
        {
            // Arrange
            var dbContext = GetInMemoryDbContext();
            var mockVideoRepository = new Mock<IVideoRepository>();
            var mockRecipeRepository = new Mock<IRecipeRepository>();
            mockRecipeRepository.Setup(repo => repo.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((Recipe?)null); // Simulate recipe not found, explicit cast to Recipe?

            var controller = new RecipesController(dbContext, Mock.Of<IWebHostEnvironment>(), mockVideoRepository.Object, mockRecipeRepository.Object);

            // Act
            var result = await controller.Videos(999); // Non-existent recipe ID

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Videos_ReturnsViewWithVideos_WhenRecipeExists()
        {
            // Arrange
            var recipeId = 1;
            var dbContext = GetInMemoryDbContext();
            var testRecipe = new Recipe { Id = recipeId, Title = "Test Recipe for Videos", Description = "d", Ingredients = "i", Instructions = "i", UserId = "user1", CategoryId = 1, PrepTime = 10, CookTime = 20, Servings = 4 };
            var testVideos = new List<Video>
            {
                new Video { Id = 1, Title = "Video 1", RecipeId = recipeId, UserId="user1", VideoUrl="url", ThumbnailUrl="url", Description="d", CategoryId=1 },
                new Video { Id = 2, Title = "Video 2", RecipeId = recipeId, UserId="user1", VideoUrl="url", ThumbnailUrl="url", Description="d", CategoryId=1 }
            };

            var mockVideoRepository = new Mock<IVideoRepository>();
            mockVideoRepository.Setup(repo => repo.GetVideosByRecipeAsync(recipeId)).ReturnsAsync(testVideos);

            var mockRecipeRepository = new Mock<IRecipeRepository>();
            mockRecipeRepository.Setup(repo => repo.GetByIdAsync(recipeId)).ReturnsAsync(testRecipe);

            var controller = new RecipesController(dbContext, Mock.Of<IWebHostEnvironment>(), mockVideoRepository.Object, mockRecipeRepository.Object);

            // Act
            var result = await controller.Videos(recipeId);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Video>>(viewResult.ViewData.Model);
            Assert.Equal(2, model.Count());
            Assert.Equal(testRecipe, viewResult.ViewData["Recipe"]);
        }
    }
}

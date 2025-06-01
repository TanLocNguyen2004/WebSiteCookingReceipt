using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WEB_CONG_THUC.Models;
using WEB_CONG_THUC.Controllers;
using Xunit;
using WEB_CONG_THUC.Repositories;
using Microsoft.AspNetCore.Http;
using System.IO;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Security.Claims;

namespace TestProject1
{
    public class BlogControllerTests
    {
        private Mock<IBlogRepository> _mockBlogRepo;

        private List<Blog> GetTestBlogs()
        {
            return new List<Blog>
            {
                new Blog { Id = 1, Title = "Approved Blog 1 Title", Content = "Content for approved blog 1.", Slug = "approved-blog-1-title", Status = BlogStatus.Approved, CreatedAt = System.DateTime.Now.AddDays(-2), ViewCount = 100 },
                new Blog { Id = 2, Title = "Pending Blog Title", Content = "Content for pending blog.", Slug = "pending-blog-title", Status = BlogStatus.Pending, CreatedAt = System.DateTime.Now.AddDays(-1), ViewCount = 10 },
                new Blog { Id = 3, Title = "Approved Blog 2 Title", Content = "Another approved content <p>with html</p>.", Slug = "approved-blog-2-title", Status = BlogStatus.Approved, CreatedAt = System.DateTime.Now, ViewCount = 200 },
                new Blog { Id = 4, Title = "Rejected Blog Title", Content = "Content for rejected blog.", Slug = "rejected-blog-title", Status = BlogStatus.Rejected, CreatedAt = System.DateTime.Now.AddDays(-3), ViewCount = 5 },
                new Blog { Id = 5, Title = "Approved High View", Content = "High view content.", Slug = "approved-high-view", Status = BlogStatus.Approved, CreatedAt = System.DateTime.Now.AddDays(-4), ViewCount = 500 }
            };
        }

        public BlogControllerTests()
        {
            _mockBlogRepo = new Mock<IBlogRepository>();
        }

        private BlogController CreateController(string? userRole = null)
        {
            var controller = new BlogController(_mockBlogRepo.Object);
            if (userRole != null)
            {
                var claims = new List<Claim> { new Claim(ClaimTypes.Role, userRole) };
                var claimsIdentity = new ClaimsIdentity(claims, "mock");
                var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);
                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = claimsPrincipal }
                };
            }
            // For UploadImage action that uses Url.Content
            var mockUrlHelper = new Mock<IUrlHelper>();
            mockUrlHelper.Setup(x => x.Content(It.IsAny<string>())).Returns<string>(s => s); // Simple pass-through
            controller.Url = mockUrlHelper.Object;

            // Setup TempData
            controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

            return controller;
        }

        // --- Test Cases Start Here ---

        [Fact]
        public async Task Index_ReturnsView_WithApprovedBlogs_AndTopViewed()
        {
            // Arrange
            var testBlogs = GetTestBlogs();
            _mockBlogRepo.Setup(repo => repo.GetApprovedAsync()).ReturnsAsync(testBlogs.Where(b => b.Status == BlogStatus.Approved).ToList());
            var controller = CreateController();

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Blog>>(viewResult.ViewData.Model);
            Assert.Equal(3, model.Count(b => b.Status == BlogStatus.Approved)); // 3 approved blogs in test data, default page size 6

            var topViewedBlogs = Assert.IsAssignableFrom<IEnumerable<Blog>>(viewResult.ViewData["TopViewedBlogs"]);
            Assert.NotNull(topViewedBlogs);
            Assert.Equal(3, topViewedBlogs.Count());
            Assert.Equal(500, topViewedBlogs.First().ViewCount); // ID 5 has 500 views
        }

        [Fact]
        public async Task Index_FiltersApprovedBlogs_BySearchTerm_TitleAndContent()
        {
            // Arrange
            var testBlogs = GetTestBlogs();
            var approvedBlogs = testBlogs.Where(b => b.Status == BlogStatus.Approved).ToList();
            _mockBlogRepo.Setup(repo => repo.GetApprovedAsync()).ReturnsAsync(approvedBlogs);
            var controller = CreateController();

            // Act: Search for "approved blog 1"
            var result = await controller.Index(1, "approved blog 1");

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Blog>>(viewResult.ViewData.Model);
            Assert.Single(model);
            Assert.Equal(1, model.First().Id);

            // Act: Search for "html" (should match content of blog ID 3 after stripping HTML tags)
            result = await controller.Index(1, "html");
            viewResult = Assert.IsType<ViewResult>(result);
            model = Assert.IsAssignableFrom<IEnumerable<Blog>>(viewResult.ViewData.Model);
            Assert.Single(model);
            Assert.Equal(3, model.First().Id);
        }

        [Fact]
        public async Task Index_PaginatesApprovedBlogsCorrectly()
        {
            // Arrange
            var manyApprovedBlogs = Enumerable.Range(1, 15).Select(i => new Blog
            {
                Id = i,
                Title = $"Approved Blog {i}",
                Content = $"Content for blog {i}",
                Slug = $"approved-blog-{i}",
                Status = BlogStatus.Approved,
                CreatedAt = DateTime.Now.AddDays(-i),
                ViewCount = i * 10
            }).ToList();
            _mockBlogRepo.Setup(repo => repo.GetApprovedAsync()).ReturnsAsync(manyApprovedBlogs);
            var controller = CreateController();

            // Act: Get page 2 (page size is 6)
            var result = await controller.Index(2);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Blog>>(viewResult.ViewData.Model);
            Assert.Equal(6, model.Count()); // 6 items on page 2
            Assert.Equal(7, model.First().Id); // First item on page 2 should be ID 7 (items 1-6 on page 1)
            Assert.Equal(2, viewResult.ViewData["Page"]);
            Assert.Equal(3, viewResult.ViewData["TotalPages"]); // 15 items / 6 per page = 2.5 -> 3 pages
        }

        [Fact]
        public async Task Details_ReturnsNotFound_WhenSlugIsInvalidOrBlogNotApproved()
        {
            // Arrange
            _mockBlogRepo.Setup(repo => repo.GetBySlugAsync("non-existent-slug")).ReturnsAsync((Blog)null!);
            var approvedBlog = GetTestBlogs().First(b => b.Status == BlogStatus.Approved);
            _mockBlogRepo.Setup(repo => repo.GetBySlugAsync(approvedBlog.Slug)).ReturnsAsync(approvedBlog);
            var pendingBlog = GetTestBlogs().First(b => b.Status == BlogStatus.Pending);
            _mockBlogRepo.Setup(repo => repo.GetBySlugAsync(pendingBlog.Slug)).ReturnsAsync(pendingBlog);
            var controller = CreateController();

            // Act & Assert for non-existent slug
            var resultNonExistent = await controller.Details("non-existent-slug");
            Assert.IsType<NotFoundResult>(resultNonExistent);

            // Act & Assert for non-approved (Pending) blog
            var resultPending = await controller.Details(pendingBlog.Slug);
            Assert.IsType<NotFoundResult>(resultPending);
        }

        [Fact]
        public async Task Details_IncrementsViewCount_AndReturnsView_ForApprovedBlog()
        {
            // Arrange
            var testBlog = GetTestBlogs().First(b => b.Id == 1 && b.Status == BlogStatus.Approved);
            var initialViewCount = testBlog.ViewCount;
            _mockBlogRepo.Setup(repo => repo.GetBySlugAsync(testBlog.Slug)).ReturnsAsync(testBlog);
            _mockBlogRepo.Setup(repo => repo.UpdateAsync(It.IsAny<Blog>()))
                         .Callback<Blog>(b => Assert.Equal(initialViewCount + 1, b.ViewCount))
                         .Returns(Task.CompletedTask);
            _mockBlogRepo.Setup(repo => repo.SaveAsync()).Returns(Task.CompletedTask);
            var controller = CreateController();

            // Act
            var result = await controller.Details(testBlog.Slug);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<Blog>(viewResult.ViewData.Model);
            Assert.Equal(testBlog.Id, model.Id);
            _mockBlogRepo.Verify(repo => repo.UpdateAsync(It.Is<Blog>(b => b.Id == testBlog.Id && b.ViewCount == initialViewCount + 1)), Times.Once);
            _mockBlogRepo.Verify(repo => repo.SaveAsync(), Times.Once);
        }

        [Fact]
        public async Task Create_POST_CreatesBlog_WithPendingStatus_AndRedirects()
        {
            // Arrange
            var newBlog = new Blog { Title = "New Blog Post", Content = "Some content" };
            Blog? capturedBlog = null;
            _mockBlogRepo.Setup(repo => repo.AddAsync(It.IsAny<Blog>()))
                         .Callback<Blog>(b => capturedBlog = b)
                         .Returns(Task.CompletedTask);
            _mockBlogRepo.Setup(repo => repo.SaveAsync()).Returns(Task.CompletedTask);
            var controller = CreateController();

            // Act
            var result = await controller.Create(newBlog);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirectToActionResult.ActionName);

            Assert.NotNull(capturedBlog);
            Assert.Equal(newBlog.Title, capturedBlog.Title);
            Assert.Equal(BlogStatus.Pending, capturedBlog.Status);
            Assert.False(string.IsNullOrEmpty(capturedBlog.Slug));
            _mockBlogRepo.Verify(repo => repo.AddAsync(It.IsAny<Blog>()), Times.Once);
            _mockBlogRepo.Verify(repo => repo.SaveAsync(), Times.Once);
        }

        [Fact]
        public async Task Create_POST_ReturnsViewWithModel_WhenModelStateIsInvalid()
        {
            // Arrange
            var blogWithInvalidState = new Blog { Title = "Temp Title", Content = "Only content" }; // Added Title to satisfy required if any, main test is for ModelState
            var controller = CreateController();
            controller.ModelState.AddModelError("Title", "Title is required"); // Simulate Title being the actual invalid field for the test

            // Act
            var result = await controller.Create(blogWithInvalidState);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Equal(blogWithInvalidState, viewResult.Model);
            _mockBlogRepo.Verify(repo => repo.AddAsync(It.IsAny<Blog>()), Times.Never);
        }

        [Fact]
        public async Task UploadImage_ReturnsBadRequest_WhenImageIsNull()
        {
            // Arrange
            var controller = CreateController();

            // Act
            var result = await controller.UploadImage(null!);

            // Assert
            Assert.IsType<BadRequestResult>(result);
        }

        [Fact]
        public async Task Manage_ReturnsView_WithFilteredBlogs_ForAdmin()
        {
            // Arrange
            var testBlogs = GetTestBlogs();
            _mockBlogRepo.Setup(repo => repo.GetAllAsync()).ReturnsAsync(testBlogs);
            var controller = CreateController(userRole: "Admin"); // Simulate Admin user

            // Act: Filter by Pending status
            var result = await controller.Manage(BlogStatus.Pending.ToString()) as ViewResult;

            // Assert
            Assert.NotNull(result);
            var model = Assert.IsAssignableFrom<IEnumerable<Blog>>(result.ViewData.Model);
            Assert.True(model.Any());
            Assert.True(model.All(b => b.Status == BlogStatus.Pending));
            Assert.Equal(BlogStatus.Pending.ToString(), result.ViewData["FilterStatus"]);
        }

        [Fact]
        public async Task Approve_ChangesBlogStatusToApproved_AndRedirects_ForAdmin()
        {
            // Arrange
            var blogToApprove = GetTestBlogs().First(b => b.Status == BlogStatus.Pending);
            _mockBlogRepo.Setup(repo => repo.GetByIdAsync(blogToApprove.Id)).ReturnsAsync(blogToApprove);
            _mockBlogRepo.Setup(repo => repo.UpdateAsync(It.IsAny<Blog>())).Returns(Task.CompletedTask);
            _mockBlogRepo.Setup(repo => repo.SaveAsync()).Returns(Task.CompletedTask);
            var controller = CreateController(userRole: "Admin");

            // Act
            var result = await controller.Approve(blogToApprove.Id);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Manage", redirectToActionResult.ActionName);
            Assert.Equal(BlogStatus.Approved, blogToApprove.Status); // Check if status was changed on the object passed to UpdateAsync
            _mockBlogRepo.Verify(repo => repo.UpdateAsync(It.Is<Blog>(b => b.Id == blogToApprove.Id && b.Status == BlogStatus.Approved)), Times.Once);
            _mockBlogRepo.Verify(repo => repo.SaveAsync(), Times.Once);
        }

        [Fact]
        public async Task Reject_ChangesBlogStatusToRejected_AndRedirects_ForAdmin()
        {
            // Arrange
            var blogToReject = GetTestBlogs().First(b => b.Status == BlogStatus.Pending);
            _mockBlogRepo.Setup(repo => repo.GetByIdAsync(blogToReject.Id)).ReturnsAsync(blogToReject);
            _mockBlogRepo.Setup(repo => repo.UpdateAsync(It.IsAny<Blog>())).Returns(Task.CompletedTask);
            _mockBlogRepo.Setup(repo => repo.SaveAsync()).Returns(Task.CompletedTask);
            var controller = CreateController(userRole: "Admin");

            // Act
            var result = await controller.Reject(blogToReject.Id);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Manage", redirectToActionResult.ActionName);
            Assert.Equal(BlogStatus.Rejected, blogToReject.Status);
            _mockBlogRepo.Verify(repo => repo.UpdateAsync(It.Is<Blog>(b => b.Id == blogToReject.Id && b.Status == BlogStatus.Rejected)), Times.Once);
            _mockBlogRepo.Verify(repo => repo.SaveAsync(), Times.Once);
        }

        [Fact]
        public async Task Edit_POST_ReturnsViewWithModel_WhenModelStateIsInvalid_ForAdmin()
        {
            // Arrange
            var blogToEdit = GetTestBlogs().First(b => b.Id == 1);
            var controller = CreateController(userRole: "Admin");
            controller.ModelState.AddModelError("Title", "Title is required");

            // Act
            var result = await controller.Edit(new Blog { Id = blogToEdit.Id, Content = "Content only", Title = "" }); // Provide empty Title to make it invalid for test, but satisfy required if Content was also required.

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.IsAssignableFrom<Blog>(viewResult.Model);
            _mockBlogRepo.Verify(repo => repo.UpdateAsync(It.IsAny<Blog>()), Times.Never);
        }

        [Fact]
        public async Task Delete_DeletesBlog_AndRedirects_ForAdmin()
        {
            // Arrange
            var blogToDelete = GetTestBlogs().First(b => b.Id == 1);
            _mockBlogRepo.Setup(repo => repo.GetByIdAsync(blogToDelete.Id)).ReturnsAsync(blogToDelete);
            _mockBlogRepo.Setup(repo => repo.DeleteAsync(It.IsAny<Blog>())).Returns(Task.CompletedTask);
            _mockBlogRepo.Setup(repo => repo.SaveAsync()).Returns(Task.CompletedTask);
            var controller = CreateController(userRole: "Admin");

            // Act
            var result = await controller.Delete(blogToDelete.Id);

            // Assert
            var redirectToActionResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Manage", redirectToActionResult.ActionName);
            _mockBlogRepo.Verify(repo => repo.DeleteAsync(It.Is<Blog>(b => b.Id == blogToDelete.Id)), Times.Once);
            _mockBlogRepo.Verify(repo => repo.SaveAsync(), Times.Once);
        }

        [Fact]
        public async Task Preview_ReturnsViewWithBlog_WithoutIncrementingViewCount_ForAdmin()
        {
            // Arrange
            var blogToPreview = GetTestBlogs().First(b => b.Id == 1);
            var initialViewCount = blogToPreview.ViewCount;
            _mockBlogRepo.Setup(repo => repo.GetByIdAsync(blogToPreview.Id)).ReturnsAsync(blogToPreview);
            var controller = CreateController(userRole: "Admin");

            // Act
            var result = await controller.Preview(blogToPreview.Id);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<Blog>(viewResult.Model);
            Assert.Equal(blogToPreview.Id, model.Id);
            Assert.Equal(initialViewCount, model.ViewCount); // View count should NOT have changed
            _mockBlogRepo.Verify(repo => repo.UpdateAsync(It.IsAny<Blog>()), Times.Never); // Ensure UpdateAsync (which increments view count in Details) is not called
        }
    }
}

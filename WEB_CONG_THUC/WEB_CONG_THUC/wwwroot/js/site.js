// Enhanced Home Page JavaScript
document.addEventListener("DOMContentLoaded", () => {
    // AI Assistant Preview Functionality
    const aiPreviewInput = document.getElementById("aiPreviewInput")
    const aiPreviewSend = document.getElementById("aiPreviewSend")

    if (aiPreviewInput && aiPreviewSend) {
        // Handle send button click
        aiPreviewSend.addEventListener("click", () => {
            handleAIPreviewSubmit()
        })

        // Handle Enter key press
        aiPreviewInput.addEventListener("keypress", (e) => {
            if (e.key === "Enter") {
                e.preventDefault()
                handleAIPreviewSubmit()
            }
        })

        function handleAIPreviewSubmit() {
            const inputValue = aiPreviewInput.value.trim()
            if (inputValue) {
                // Add loading state
                aiPreviewSend.innerHTML = '<i class="fas fa-spinner fa-spin"></i>'
                aiPreviewSend.disabled = true

                // Simulate brief loading then redirect
                setTimeout(() => {
                    // Encode the input value for URL
                    const encodedInput = encodeURIComponent(inputValue)
                    // Redirect to the main chatbot page with the input as a parameter
                    window.location.href = `/FoodAssistant?input=${encodedInput}`
                }, 500)
            }
        }
    }

    // Enhanced Recipe Card Interactions
    const recipeCards = document.querySelectorAll(".recipe-card")

    recipeCards.forEach((card) => {
        // Add hover effect for better UX
        card.addEventListener("mouseenter", function () {
            this.style.transform = "translateY(-8px)"
        })

        card.addEventListener("mouseleave", function () {
            this.style.transform = "translateY(0)"
        })
    })

    // Favorite Button Functionality
    const favoriteButtons = document.querySelectorAll(".favorite-btn")

    favoriteButtons.forEach((button) => {
        button.addEventListener("click", function (e) {
            e.preventDefault()
            e.stopPropagation()

            const icon = this.querySelector("i")
            const isFavorited = icon.classList.contains("fas")

            if (isFavorited) {
                icon.classList.remove("fas")
                icon.classList.add("far")
                this.style.color = ""
            } else {
                icon.classList.remove("far")
                icon.classList.add("fas")
                this.style.color = "#e53e3e"
            }

            // Add animation
            this.style.transform = "scale(1.2)"
            setTimeout(() => {
                this.style.transform = "scale(1)"
            }, 150)
        })
    })

    // Share Button Functionality
    const shareButtons = document.querySelectorAll(".share-btn")

    shareButtons.forEach((button) => {
        button.addEventListener("click", function (e) {
            e.preventDefault()
            e.stopPropagation()

            // Get recipe URL (you can modify this based on your URL structure)
            const recipeCard = this.closest(".recipe-card-link")
            const recipeUrl = recipeCard ? recipeCard.href : window.location.href

            // Try to use Web Share API if available
            if (navigator.share) {
                navigator
                    .share({
                        title: "Công thức nấu ăn hay",
                        text: "Xem công thức nấu ăn này!",
                        url: recipeUrl,
                    })
                    .catch(console.error)
            } else {
                // Fallback: copy to clipboard
                navigator.clipboard
                    .writeText(recipeUrl)
                    .then(() => {
                        // Show feedback
                        const originalIcon = this.innerHTML
                        this.innerHTML = '<i class="fas fa-check"></i>'
                        this.style.color = "#10b981"

                        setTimeout(() => {
                            this.innerHTML = originalIcon
                            this.style.color = ""
                        }, 2000)
                    })
                    .catch(() => {
                        // Fallback for older browsers
                        alert("Link đã được sao chép: " + recipeUrl)
                    })
            }
        })
    })

    // Enhanced Video Play Button
    const playButtons = document.querySelectorAll(".play-button")

    playButtons.forEach((button) => {
        button.addEventListener("click", function () {
            // Add click animation
            this.style.transform = "scale(0.95)"
            setTimeout(() => {
                this.style.transform = "scale(1)"
                // Navigate to videos page
                window.location.href = "/Videos"
            }, 150)
        })
    })

    // Smooth scrolling for anchor links
    const anchorLinks = document.querySelectorAll('a[href^="#"]')

    anchorLinks.forEach((link) => {
        link.addEventListener("click", function (e) {
            e.preventDefault()
            const targetId = this.getAttribute("href").substring(1)
            const targetElement = document.getElementById(targetId)

            if (targetElement) {
                targetElement.scrollIntoView({
                    behavior: "smooth",
                    block: "start",
                })
            }
        })
    })

    // Intersection Observer for animations
    const observerOptions = {
        threshold: 0.1,
        rootMargin: "0px 0px -50px 0px",
    }

    const observer = new IntersectionObserver((entries) => {
        entries.forEach((entry) => {
            if (entry.isIntersecting) {
                entry.target.style.opacity = "1"
                entry.target.style.transform = "translateY(0)"
            }
        })
    }, observerOptions)

    // Observe elements for scroll animations
    const animatedElements = document.querySelectorAll(".recipe-card, .blog-card, .feature-card")

    animatedElements.forEach((el) => {
        el.style.opacity = "0"
        el.style.transform = "translateY(20px)"
        el.style.transition = "opacity 0.6s ease, transform 0.6s ease"
        observer.observe(el)
    })

    // Enhanced button hover effects
    const buttons = document.querySelectorAll(".btn")

    buttons.forEach((button) => {
        button.addEventListener("mouseenter", function () {
            if (!this.disabled) {
                this.style.transform = "translateY(-2px)"
            }
        })

        button.addEventListener("mouseleave", function () {
            if (!this.disabled) {
                this.style.transform = "translateY(0)"
            }
        })
    })

    // Add loading states for navigation
    const navLinks = document.querySelectorAll('a[href^="/"]')

    navLinks.forEach((link) => {
        link.addEventListener("click", function (e) {
            // Don't add loading for external links or anchors
            if (this.hostname !== window.location.hostname || this.getAttribute("href").startsWith("#")) {
                return
            }

            // Add subtle loading indication
            const originalText = this.innerHTML
            if (this.classList.contains("btn")) {
                this.style.opacity = "0.7"
                this.style.pointerEvents = "none"

                // Reset after a short delay in case navigation is cancelled
                setTimeout(() => {
                    this.style.opacity = "1"
                    this.style.pointerEvents = "auto"
                }, 3000)
            }
        })
    })
})

// Add some utility functions
function showNotification(message, type = "info") {
    // Create notification element
    const notification = document.createElement("div")
    notification.className = `notification notification-${type}`
    notification.innerHTML = `
        <div class="notification-content">
            <i class="fas fa-${type === "success" ? "check" : type === "error" ? "exclamation" : "info"}-circle"></i>
            <span>${message}</span>
        </div>
    `

    // Add styles
    notification.style.cssText = `
        position: fixed;
        top: 20px;
        right: 20px;
        background: ${type === "success" ? "#10b981" : type === "error" ? "#ef4444" : "#3b82f6"};
        color: white;
        padding: 1rem 1.5rem;
        border-radius: 12px;
        box-shadow: 0 10px 25px rgba(0, 0, 0, 0.1);
        z-index: 1000;
        transform: translateX(100%);
        transition: transform 0.3s ease;
    `

    document.body.appendChild(notification)

    // Animate in
    setTimeout(() => {
        notification.style.transform = "translateX(0)"
    }, 100)

    // Remove after delay
    setTimeout(() => {
        notification.style.transform = "translateX(100%)"
        setTimeout(() => {
            document.body.removeChild(notification)
        }, 300)
    }, 3000)
}

// Export for use in other scripts if needed
window.homePageUtils = {
    showNotification,
}

document.addEventListener('DOMContentLoaded', function () {
    const chatContainer = document.querySelector('.chat-container');
    const chatHistoryRef = document.getElementById('chatHistory'); // Reference for inserting banners

    // Dynamically create loadingBanner if it doesn't exist
    let loadingBanner = document.getElementById('loadingBanner');
    if (!loadingBanner && chatContainer && chatHistoryRef) {
        loadingBanner = document.createElement('div');
        loadingBanner.id = 'loadingBanner';
        loadingBanner.style.display = 'none'; 
        loadingBanner.textContent = 'Đang xử lý yêu cầu...';
        // If you have specific CSS classes for banners in assistant.css, add them here:
        // loadingBanner.classList.add('your-loading-banner-class'); 
        chatContainer.insertBefore(loadingBanner, chatHistoryRef);
    }

    // Dynamically create errorBanner if it doesn't exist
    let errorBanner = document.getElementById('errorBanner');
    if (!errorBanner && chatContainer && chatHistoryRef) {
        errorBanner = document.createElement('div');
        errorBanner.id = 'errorBanner';
        errorBanner.style.display = 'none'; 
        // errorBanner.classList.add('your-error-banner-class');
        
        if (loadingBanner && loadingBanner.parentElement === chatContainer) {
            // Insert errorBanner immediately after loadingBanner
            if (loadingBanner.nextSibling) {
                chatContainer.insertBefore(errorBanner, loadingBanner.nextSibling);
            } else {
                chatContainer.appendChild(errorBanner);
            }
        } else {
            chatContainer.insertBefore(errorBanner, chatHistoryRef);
        }
    }

    // Define other constants for DOM elements (ensure these are correct based on your HTML)
    const chatHistoryDiv = document.getElementById('chatHistory'); 
    const userInput = document.getElementById('userInput');
    const sendChatButton = document.getElementById('sendChatButton');
    const suggestFoodButton = document.getElementById('suggestFoodButton');
    const extractFromUrlButton = document.getElementById('extractFromUrlButton');
    const recipeResultDisplayDiv = document.getElementById('recipeResultDisplay');

    let chatSessionId = null;

    // Function to process pending query from sessionStorage
    function processPendingQuery() {
        const pendingQuery = sessionStorage.getItem('pendingAiQuery');
        if (pendingQuery) {
            if (userInput) {
                userInput.value = pendingQuery;
                autoResizeTextarea(userInput); // Resize textarea after setting value
            }
            sendMessageToServer(pendingQuery);
            sessionStorage.removeItem('pendingAiQuery');
        }
    }

    function showLoading(isLoading) {
        if (loadingBanner) {
            if (isLoading && !loadingBanner.textContent) { 
                loadingBanner.textContent = 'Đang xử lý yêu cầu...';
            }
            loadingBanner.style.display = isLoading ? 'block' : 'none';
        }
    }

    function showError(message) {
        if (errorBanner) {
            errorBanner.textContent = message;
            errorBanner.style.display = 'block';
        }
    }

    function clearNotifications() {
        if (loadingBanner) {
            loadingBanner.style.display = 'none';
        }
        if (errorBanner) {
            errorBanner.style.display = 'none';
        }
    }

    function appendMessage(text, sender, isLoading = false) {
        const messageDiv = document.createElement('div');
        messageDiv.classList.add('message', sender === 'user' ? 'user-message' : 'assistant-message');
        if (isLoading) {
            messageDiv.classList.add('loading-message');
        }

        if (sender === 'assistant') {
            const processedText = text.replace(/\n/g, '<br>');
            messageDiv.innerHTML = processedText;
        } else {
            messageDiv.textContent = text;
        }

        if (chatHistoryDiv) { // Ensure chatHistoryDiv is found
            chatHistoryDiv.appendChild(messageDiv);
            chatHistoryDiv.scrollTop = chatHistoryDiv.scrollHeight;
        }
        return messageDiv;
    }

    async function sendMessageToServer(messageText, actionType = null) {
        clearNotifications();
        let isInputFromButton = !!actionType;
        let currentMessageText = messageText;

        if (isInputFromButton && !currentMessageText) {
            if (actionType === 'extractRecipeViaUrl') {
                showError("Vui lòng nhập URL video vào ô chat trước khi nhấn nút trích xuất.");
                return;
            }
            if (actionType === 'getSuggestion') {
                currentMessageText = "Gợi ý cho tôi một món ăn.";
            }
        }

        if (!currentMessageText) return;

        appendMessage(currentMessageText, 'user');
        if (userInput) {
            userInput.value = '';
            autoResizeTextarea(userInput);
        }

        if (sendChatButton) sendChatButton.disabled = true;
        if (suggestFoodButton) suggestFoodButton.disabled = true;
        if (extractFromUrlButton) extractFromUrlButton.disabled = true;

        let loadingMessageElement = null;
        const determinedAction = actionType || (isPotentialYouTubeUrl(currentMessageText) ? 'extractRecipeViaUrl' : 'getSuggestion');

        if (determinedAction === 'extractRecipeViaUrl') {
            if (recipeResultDisplayDiv) recipeResultDisplayDiv.innerHTML = '';
            loadingMessageElement = appendMessage("Đang phân tích video và trích xuất công thức...", 'assistant', true);
        } else {
            loadingMessageElement = appendMessage("Trợ lý đang soạn tin...", 'assistant', true);
        }
        showLoading(true);

        try {
            const response = await fetch('/api/FoodAssistant/process-message', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                },
                body: JSON.stringify({
                    sessionId: chatSessionId,
                    userInput: currentMessageText,
                    actionType: determinedAction
                })
            });

            if (loadingMessageElement) loadingMessageElement.remove();
            showLoading(false);

            if (response.ok) {
                const result = await response.json();
                chatSessionId = result.sessionId;

                if (recipeResultDisplayDiv) recipeResultDisplayDiv.innerHTML = '';

                if (result.responseType === 'recipeInfo') {
                    appendMessage("Đã trích xuất công thức từ video. Chi tiết bên dưới.", 'assistant');
                    renderRecipeToDisplay(result.data, 'url', currentMessageText);
                } else if (result.responseType === 'recipeList') {
                    const searchedDishName = result.searchedDishName || (result.data && result.data.length > 0 && result.data[0].title ? result.data[0].title : "các món liên quan");
                    if (result.data && result.data.length > 0) {
                        appendMessage('Tìm thấy các công thức sau liên quan đến "' + searchedDishName + '" trong cơ sở dữ liệu:', 'assistant');
                        renderRecipeToDisplay(result.data, 'db', null, searchedDishName);
                    } else {
                        appendMessage('Xin lỗi, tôi không tìm thấy công thức nào phù hợp cho "' + searchedDishName + '" trong cơ sở dữ liệu.', 'assistant');
                    }
                } else if (result.responseType === 'suggestion') {
                    appendMessage(result.data, 'assistant');
                } else if (result.responseType === 'error') {
                    appendMessage(result.data, 'assistant');
                    showError(result.data);
                }
            } else {
                const errorText = await response.text();
                const detailError = `Lỗi: ${response.status} - ${errorText || 'Không thể nhận phản hồi.'}`;
                appendMessage(detailError, 'assistant');
                showError(detailError);
            }
        } catch (error) {
            if (loadingMessageElement) loadingMessageElement.remove();
            showLoading(false);
            console.error('Error sending message:', error);
            const connError = 'Lỗi kết nối khi gửi tin nhắn.';
            appendMessage(connError, 'assistant');
            showError(connError);
        }
        if (sendChatButton) sendChatButton.disabled = false;
        if (suggestFoodButton) suggestFoodButton.disabled = false;
        if (extractFromUrlButton) extractFromUrlButton.disabled = false;
        if (userInput) userInput.focus();
    }

    function isPotentialYouTubeUrl(text) {
        if (!text) return false;
        const youtubeRegex = /^(https?:\/\/)?(www\.)?(youtube\.com\/watch\?v=|youtu\.be\/)([\w-]+)/;
        return youtubeRegex.test(text.trim());
    }

    function autoResizeTextarea(textarea) {
        if (textarea) {
            textarea.style.height = 'auto';
            textarea.style.height = textarea.scrollHeight + 'px';
        }
    }

    function renderRecipeToDisplay(recipeData, source, videoUrlForUrlSource = null, dishNameToSearch = null) {
        if (!recipeResultDisplayDiv) {
            console.error('recipeResultDisplayDiv not found');
            return;
        }
        recipeResultDisplayDiv.innerHTML = '';

        let title, description, ingredients, instructions, imageUrl, prepTime, cookTime, servings, recipeId, detailUrl;

        if (source === 'url') {
            title = recipeData.DishName;
            description = recipeData.Description;
            ingredients = recipeData.Ingredients;
            instructions = recipeData.Instructions;
            imageUrl = recipeData.ImageUrl;
            prepTime = recipeData.PreparationTime;
            cookTime = recipeData.CookingTime;
            servings = recipeData.Servings;

            if (!recipeData || !title) {
                const errorMsg = '<p class="text-danger text-center">' +
                    (recipeData && title === null ? "Không thể trích xuất tên món ăn từ video." : "Không nhận được thông tin công thức hợp lệ từ video.") +
                    '</p>';
                recipeResultDisplayDiv.innerHTML = errorMsg;
                return;
            }

            let html = '<div class="recipe-details">';
            html += `<h3>${title}</h3>`;

            if (prepTime) html += `<p><strong>Thời gian chuẩn bị:</strong> ${prepTime}</p>`;
            if (cookTime) html += `<p><strong>Thời gian nấu:</strong> ${cookTime}</p>`;
            if (servings) html += `<p><strong>Khẩu phần:</strong> ${servings}</p>`;

            if (ingredients && ingredients.length > 0) {
                html += '<h5>Nguyên liệu:</h5><ul>';
                ingredients.forEach(ing => { html += `<li>${ing}</li>`; });
                html += '</ul>';
            }

            if (instructions && instructions.length > 0) {
                html += '<h5>Các bước thực hiện:</h5><ol>';
                instructions.forEach(step => { html += `<li>${step}</li>`; });
                html += '</ol>';
            }
            
            const useRecipeButton = document.createElement('button');
            useRecipeButton.textContent = 'Sử dụng công thức này để tạo mới';
            useRecipeButton.classList.add('btn', 'btn-use-recipe', 'mt-3');
            useRecipeButton.onclick = function () {
                const recipeToStore = { ...recipeData, VideoUrl: videoUrlForUrlSource };
                sessionStorage.setItem('extractedRecipe', JSON.stringify(recipeToStore));
                window.location.href = '/Recipes/Create';
            };
            
            html += '</div>';
            recipeResultDisplayDiv.innerHTML = html;
            const recipeDetailsElement = recipeResultDisplayDiv.querySelector('.recipe-details');
            if (recipeDetailsElement) {
                 recipeDetailsElement.appendChild(useRecipeButton);
            }
            // Apply animation if defined in CSS
            if (recipeDetailsElement && window.getComputedStyle(recipeDetailsElement).animationName !== 'none') {
                // Ensure the class is only added if not present to avoid re-triggering on every call if element persists
                if (!recipeDetailsElement.classList.contains('slideUp-animation')) {
                    recipeDetailsElement.classList.add('slideUp-animation');
                }
            }

        } else if (source === 'db') {
            if (!Array.isArray(recipeData) || recipeData.length === 0) {
                recipeResultDisplayDiv.innerHTML = '<p class="text-danger text-center" style="margin-top:20px;">Không tìm thấy công thức nào phù hợp.</p>';
                return;
            }

            // Add a container for the recipe grid for consistent styling
            let htmlContent = `
                <div class="container-fluid assistant-recipe-list-container" style="padding-top: 20px; padding-bottom: 20px;">
                    <h5 style="text-align: center; margin-bottom: 25px; color: var(--text-dark); font-weight: 600;">Công thức được tìm thấy cho "${dishNameToSearch || 'tìm kiếm của bạn'}":</h5>
                    <div class="recipe-grid">`; // Use .recipe-grid for layout consistency

            const recipesToShow = recipeData.slice(0, 4);

            recipesToShow.forEach(singleRecipe => {
                const recipeTitle = singleRecipe.title || 'Không có tiêu đề';
                const recipeDescription = singleRecipe.description || 'Không có mô tả.';
                const recipeImageUrl = singleRecipe.imageUrl || '/images/recipe-placeholder.jpg';
                const prepTimeString = singleRecipe.prepTime || "Không rõ";
                const cookTimeString = singleRecipe.cookTime || "Không rõ";
                const servingsString = singleRecipe.servings || "Không rõ";
                const recipeDetailUrl = singleRecipe.id ? `/Recipes/Details/${singleRecipe.id}` : '#';

                // Combine prep and cook time if both are numbers (extracted from strings like "X phút")
                let totalTimeString = "Không rõ";
                const prepTimeValue = parseInt(prepTimeString.split(' ')[0]);
                const cookTimeValue = parseInt(cookTimeString.split(' ')[0]);

                if (!isNaN(prepTimeValue) && !isNaN(cookTimeValue)) {
                    totalTimeString = (prepTimeValue + cookTimeValue) + " phút";
                } else if (!isNaN(prepTimeValue)) {
                    totalTimeString = prepTimeString;
                } else if (!isNaN(cookTimeValue)) {
                    totalTimeString = cookTimeString;
                }


                const cardHtml = `
                    <div class="recipe-card">
                        <a href="${recipeDetailUrl}" class="recipe-link">
                            <div class="recipe-image">
                                <img src="${recipeImageUrl}" alt="${recipeTitle}" />
                            </div>
                            <div class="recipe-content">
                                <h3>
                                    <a href="${recipeDetailUrl}">${recipeTitle}</a>
                                </h3>
                                <p class="recipe-description-short">${recipeDescription}</p>
                                <div class="recipe-meta">
                                    ${totalTimeString !== "Không rõ" ? `
                                    <div class="meta-item">
                                        <i class="fas fa-clock"></i>
                                        <span>${totalTimeString}</span>
                                    </div>` : ''}
                                    ${servingsString !== "Không rõ" ? `
                                    <div class="meta-item">
                                        <i class="fas fa-users"></i>
                                        <span>${servingsString}</span>
                                    </div>` : ''}
                                </div>
                                <div class="recipe-rating">
                                    <div class="stars">
                                        <i class="far fa-star"></i><i class="far fa-star"></i><i class="far fa-star"></i><i class="far fa-star"></i><i class="far fa-star"></i>
                                    </div>
                                    <span>Chưa có đánh giá</span>
                                </div>
                                <!-- Nút Xem chi tiết có thể thêm ở đây nếu muốn, hoặc dựa vào link bọc ngoài -->
                                <a href="${recipeDetailUrl}" class="btn btn-sm btn-outline-primary mt-2" style="background-color: var(--primary-orange); border-color: var(--primary-orange); color: white; display: block; width: fit-content; margin-left: auto; margin-right: auto;">
                                    Xem chi tiết
                                 </a>
                            </div>
                        </a>
                    </div>
                `;
                htmlContent += cardHtml;
            });

            htmlContent += '</div>'; // Close .recipe-grid

            if (dishNameToSearch && recipeData.length > 0) {
                htmlContent += `
                    <div style="text-align: center; margin-top: 30px; margin-bottom: 10px;">
                        <button id="viewAllMatchingRecipesBtn" class="btn btn-info"
                                style="background-color: var(--secondary-orange); border-color: var(--secondary-orange); color: white; padding: 12px 30px; font-size: 1rem; border-radius: 8px; font-weight: 500;"
                                data-search-term="${encodeURIComponent(dishNameToSearch)}">
                            <i class="fas fa-search-plus" style="margin-right: 8px;"></i>Xem tất cả công thức cho "${dishNameToSearch}"
                        </button>
                    </div>
                `;
            }
            htmlContent += '</div>'; // Close .assistant-recipe-list-container
            recipeResultDisplayDiv.innerHTML = htmlContent;

            const viewAllBtn = document.getElementById('viewAllMatchingRecipesBtn');
            if (viewAllBtn) {
                viewAllBtn.addEventListener('click', function() {
                    const searchTerm = this.dataset.searchTerm;
                    window.location.href = `/Recipes/Index?searchString=${searchTerm}`;
                });
            }
            // Logic cắt ngắn mô tả (nếu cần và chưa được xử lý bởi CSS)
            document.querySelectorAll('.assistant-recipe-list-container .recipe-description-short').forEach(desc => {
                const maxHeight = 45; // Approx 2 lines
                if (desc.scrollHeight > maxHeight) {
                    let text = desc.textContent;
                    desc.innerHTML = ''; 
                    const tempSpan = document.createElement('span');
                    desc.appendChild(tempSpan);
                    let currentHeight = 0;
                    let resultText = '';
                    const words = text.split(' ');

                    for (let i = 0; i < words.length; i++) {
                        tempSpan.textContent = resultText + (resultText ? ' ' : '') + words[i] + '...';
                        currentHeight = tempSpan.scrollHeight;
                        if (currentHeight > maxHeight) {
                            if (resultText) { 
                                tempSpan.textContent = resultText.trim() + '...';
                            } else {
                                tempSpan.textContent = words[0].substring(0, Math.floor(words[0].length * 0.7)) + '...'; 
                            }
                            break;
                        }
                        resultText += (resultText ? ' ' : '') + words[i];
                        if (i === words.length - 1) { 
                            tempSpan.textContent = resultText;
                        }
                    }
                }
            });

        } else {
            recipeResultDisplayDiv.innerHTML = '<p class="text-danger text-center">Lỗi: Nguồn dữ liệu công thức không xác định.</p>';
        }
        recipeResultDisplayDiv.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }

    // Event listeners
    if (userInput) {
        userInput.addEventListener('input', () => {
            autoResizeTextarea(userInput);
        });

        userInput.addEventListener('keydown', function (event) {
            if (event.key === 'Enter') {
                if (event.shiftKey) {
                    autoResizeTextarea(userInput);
                } else {
                    event.preventDefault();
                    sendMessageToServer(userInput.value.trim());
                }
            }
        });
        autoResizeTextarea(userInput); 
    }

    if (sendChatButton) {
        sendChatButton.addEventListener('click', () => {
            if (userInput) sendMessageToServer(userInput.value.trim());
        });
    }

    if (suggestFoodButton) {
        suggestFoodButton.addEventListener('click', () => {
            if (userInput) sendMessageToServer(userInput.value.trim(), 'getSuggestion');
        });
    }

    if (extractFromUrlButton) {
        extractFromUrlButton.addEventListener('click', () => {
            if (userInput) sendMessageToServer(userInput.value.trim(), 'extractRecipeViaUrl');
        });
    }

    // Process pending query on page load
    processPendingQuery();

    // Create food icons
    const foodIcons = ['🍕', '🍔', '🍟', '🌭', '🍿', '🧁', '🍩', '🍪', '🍫', '🍬', '🍭', '🍮', '🍯', '🍼', '🥛', '☕', '🍵', '🍶', '🍾', '🍷', '🍸', '🍹', '🍺', '🍻', '🥂', '🥃', '🥤', '🥢', '🍽️', '🍴', '🥄', '🔪', '🏺', '🌮', '🌯', '🥙', '🥚', '🍳', '🥘', '🍲', '🥣', '🥗', '🍿', '🧂', '🥫', '🍱', '🍘', '🍙', '🍚', '🍛', '🍜', '🍝', '🍠', '🍢', '🍣', '🍤', '🍥', '🥮', '🍡', '🥟', '🥠', '🥡', '🦪', '🍦', '🍧', '🍨', '🍩', '🍪', '🎂', '🍰', '🧁', '🥧', '🍫', '🍬', '🍭', '🍮', '🍯', '🍼', '🥛', '☕', '🍵', '🍶', '🍾', '🍷', '🍸', '🍹', '🍺', '🍻', '🥂', '🥃', '🥤'];

    const container = document.querySelector('.assistant-page-container');

    // Create 20 food icons
    if (container) { // Check if container exists to avoid errors if not on assistant page
        for (let i = 0; i < 20; i++) {
            const icon = document.createElement('div');
            icon.className = 'food-icon'; // Make sure this class is defined in assistant.css
            icon.textContent = foodIcons[Math.floor(Math.random() * foodIcons.length)];
            icon.style.left = `${Math.random() * 100}vw`;
            icon.style.top = `${Math.random() * 100}vh`;
            icon.style.animationDelay = `${Math.random() * 15}s`;
            icon.style.fontSize = `${Math.random() * 1.5 + 0.8}rem`; // Adjusted size
            icon.style.opacity = `${Math.random() * 0.2 + 0.1}`; // Adjusted opacity
            document.body.appendChild(icon); // Append to body, they are position: fixed
        }
    }

    // Add wave to header
    const header = document.querySelector('.chat-container h4');
    if (header) {
        const wave = document.createElement('div');
        wave.className = 'wave';
        header.appendChild(wave);
    }

    // Add confetti effect to recipe button
    document.addEventListener('click', function (e) {
        if (e.target.classList.contains('btn-use-recipe')) { // Applied to the new button in 'url' source
            createConfetti(e.clientX, e.clientY);
        }
    });

    function createConfetti(x, y) {
        const colors = ['#FF9A8B', '#FF6A88', '#FF99AC', '#42E695', '#3BB2B8', '#E0C3FC', '#8EC5FC'];

        for (let i = 0; i < 50; i++) {
            const confetti = document.createElement('div');
            confetti.className = 'confetti';
            confetti.style.left = `${x}px`;
            confetti.style.top = `${y}px`;
            confetti.style.background = colors[Math.floor(Math.random() * colors.length)];
            confetti.style.transform = `rotate(${Math.random() * 360}deg)`;
            confetti.style.width = `${Math.random() * 10 + 5}px`;
            confetti.style.height = `${Math.random() * 10 + 5}px`;
            confetti.style.borderRadius = Math.random() > 0.5 ? '50%' : '0';
            confetti.style.animationDuration = `${Math.random() * 3 + 2}s`;

            document.body.appendChild(confetti);

            setTimeout(() => {
                confetti.remove();
            }, 5000);
        }
    }

    // Same for recipe details
    // const recipeDetailsQuerySelector = '.recipe-details'; 
    // let recipeDetailsObserver = null;

    // function setupRecipeDetailsTilt() {
    //     const recipeDetails = document.querySelector(recipeDetailsQuerySelector);
    //     if (recipeDetails) {
    //         recipeDetails.addEventListener('mousemove', function (e) {
    //             const rect = recipeDetails.getBoundingClientRect();
    //             const xAxis = ((rect.left + rect.width / 2) - e.clientX) / 20;
    //             const yAxis = ((rect.top + rect.height / 2) - e.clientY) / 20;
    //             recipeDetails.style.transform = `perspective(1000px) rotateY(${xAxis}deg) rotateX(${yAxis}deg) scale(1.02)`;
    //         });
    //         recipeDetails.addEventListener('mouseenter', function () {
    //             recipeDetails.style.transition = 'transform 0.1s ease-out';
    //         });
    //         recipeDetails.addEventListener('mouseleave', function () {
    //             recipeDetails.style.transition = 'transform 0.5s cubic-bezier(0.23, 1, 0.32, 1)';
    //             recipeDetails.style.transform = 'perspective(1000px) rotateY(0deg) rotateX(0deg) scale(1)';
    //         });
    //         if (recipeDetailsObserver) {
    //             recipeDetailsObserver.disconnect(); 
    //         }
    //     } else if (!recipeDetailsObserver && recipeResultDisplayDiv) { 
    //         recipeDetailsObserver = new MutationObserver(function(mutations, observer) {
    //             const recipeDetailsElement = recipeResultDisplayDiv.querySelector(recipeDetailsQuerySelector);
    //             if (recipeDetailsElement) {
    //                 setupRecipeDetailsTilt(); 
    //                 observer.disconnect(); 
    //                 recipeDetailsObserver = null; 
    //             }
    //         });
    //         recipeDetailsObserver.observe(recipeResultDisplayDiv, { childList: true, subtree: true });
    //     }
    // }
    // setupRecipeDetailsTilt(); // Initial attempt to setup

    // if (recipeResultDisplayDiv) {
    //     recipeResultDisplayDiv.addEventListener('mousemove', function(e) {
    //         const card = e.target.closest('.recipe-card');
    //         if (card) {
    //             const rect = card.getBoundingClientRect();
    //             const xAxis = ((rect.left + rect.width / 2) - e.clientX) / 20;
    //             const yAxis = ((rect.top + rect.height / 2) - e.clientY) / 20;
    //             card.style.transform = `perspective(1000px) rotateY(${xAxis}deg) rotateX(${yAxis}deg) scale(1.02)`;
    //         }
    //     });
    //     recipeResultDisplayDiv.addEventListener('mouseover', function(e) {
    //         const card = e.target.closest('.recipe-card');
    //         if (card) {
    //             card.style.transition = 'transform 0.1s ease-out';
    //         }
    //     });
    //     recipeResultDisplayDiv.addEventListener('mouseout', function(e) {
    //         const card = e.target.closest('.recipe-card');
    //         if (card) {
    //             card.style.transition = 'transform 0.5s cubic-bezier(0.23, 1, 0.32, 1)';
    //             card.style.transform = 'perspective(1000px) rotateY(0deg) rotateX(0deg) scale(1)';
    //         }
    //     });
    // }
});

// Thêm sound effect (tùy chọn)
function playNotificationSound() {
    const audio = new Audio('/sounds/notification.mp3');
    audio.volume = 0.3;
    audio.play().catch(() => { }); // Ignore errors
}

// Thêm typing indicator animation (tùy chọn)
function showTypingIndicator() {
    const dots = document.querySelectorAll('.typing-dots span');
    dots.forEach((dot, index) => {
        dot.style.animationDelay = `${index * 0.2}s`;
    });
}
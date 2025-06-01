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

                if (result.responseType === 'recipeInfo') {
                    appendMessage("Đã trích xuất công thức từ video. Chi tiết bên dưới.", 'assistant');
                    displayRecipe(result.data, currentMessageText);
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

    function displayRecipe(recipe, videoUrl) {
        if (recipeResultDisplayDiv) recipeResultDisplayDiv.innerHTML = '';

        if (!recipe || !recipe.DishName) {
            const errorMsg = document.createElement('p');
            errorMsg.classList.add('text-danger', 'text-center');
            errorMsg.textContent = recipe && recipe.DishName === null ? "Không thể trích xuất tên món ăn từ video." : "Không nhận được thông tin công thức hợp lệ từ video.";
            if (recipeResultDisplayDiv) recipeResultDisplayDiv.appendChild(errorMsg);
            return;
        }

        let html = '<div class="recipe-details">';
        html += `<h3>${recipe.DishName}</h3>`;

        if (recipe.PreparationTime) html += `<p><strong>Thời gian chuẩn bị:</strong> ${recipe.PreparationTime}</p>`;
        if (recipe.CookingTime) html += `<p><strong>Thời gian nấu:</strong> ${recipe.CookingTime}</p>`;
        if (recipe.Servings) html += `<p><strong>Khẩu phần:</strong> ${recipe.Servings}</p>`;

        if (recipe.Ingredients && recipe.Ingredients.length > 0) {
            html += '<h5>Nguyên liệu:</h5><ul>';
            recipe.Ingredients.forEach(ing => { html += `<li>${ing}</li>`; });
            html += '</ul>';
        }

        if (recipe.Instructions && recipe.Instructions.length > 0) {
            html += '<h5>Các bước thực hiện:</h5><ol>';
            recipe.Instructions.forEach(step => { html += `<li>${step}</li>`; });
            html += '</ol>';
        }
        
        const useRecipeButton = document.createElement('button');
        useRecipeButton.textContent = 'Sử dụng công thức này để tạo mới';
        useRecipeButton.classList.add('btn', 'btn-use-recipe', 'mt-3');
        useRecipeButton.onclick = function () {
            const recipeToStore = { ...recipe, VideoUrl: videoUrl };
            sessionStorage.setItem('extractedRecipe', JSON.stringify(recipeToStore));
            window.location.href = '/Recipes/Create';
        };
        
        html += '</div>';
        if (recipeResultDisplayDiv) {
            recipeResultDisplayDiv.innerHTML = html;
            const recipeDetailsElement = recipeResultDisplayDiv.querySelector('.recipe-details');
            if (recipeDetailsElement) {
                 recipeDetailsElement.appendChild(useRecipeButton);
            }
        }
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


// js riêng
document.addEventListener('DOMContentLoaded', function () {
    // Create food icons
    const foodIcons = ['🍕', '🍔', '🍟', '🌭', '🍿', '🧁', '🍩', '🍪', '🍫', '🍬', '🍭', '🍮', '🍯', '🍼', '🥛', '☕', '🍵', '🍶', '🍾', '🍷', '🍸', '🍹', '🍺', '🍻', '🥂', '🥃', '🥤', '🥢', '🍽️', '🍴', '🥄', '🔪', '🏺', '🌮', '🌯', '🥙', '🥚', '🍳', '🥘', '🍲', '🥣', '🥗', '🍿', '🧂', '🥫', '🍱', '🍘', '🍙', '🍚', '🍛', '🍜', '🍝', '🍠', '🍢', '🍣', '🍤', '🍥', '🥮', '🍡', '🥟', '🥠', '🥡', '🦪', '🍦', '🍧', '🍨', '🍩', '🍪', '🎂', '🍰', '🧁', '🥧', '🍫', '🍬', '🍭', '🍮', '🍯', '🍼', '🥛', '☕', '🍵', '🍶', '🍾', '🍷', '🍸', '🍹', '🍺', '🍻', '🥂', '🥃', '🥤'];

    const container = document.querySelector('.assistant-page-container');

    // Create 20 food icons
    for (let i = 0; i < 20; i++) {
        const icon = document.createElement('div');
        icon.className = 'food-icon';
        icon.textContent = foodIcons[Math.floor(Math.random() * foodIcons.length)];
        icon.style.left = `${Math.random() * 100}vw`;
        icon.style.top = `${Math.random() * 100}vh`;
        icon.style.animationDelay = `${Math.random() * 15}s`;
        icon.style.fontSize = `${Math.random() * 2 + 1}rem`;
        icon.style.opacity = `${Math.random() * 0.3}`;
        document.body.appendChild(icon);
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
        if (e.target.classList.contains('btn-use-recipe')) {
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

    //// Add 3D tilt effect
    //const chatContainer = document.querySelector('.chat-container');
    //if (chatContainer) {
    //    chatContainer.addEventListener('mousemove', function (e) {
    //        const xAxis = (window.innerWidth / 2 - e.pageX) / 25;
    //        const yAxis = (window.innerHeight / 2 - e.pageY) / 25;
    //        chatContainer.style.transform = `rotateY(${xAxis}deg) rotateX(${yAxis}deg)`;
    //    });

    //    chatContainer.addEventListener('mouseenter', function () {
    //        chatContainer.style.transition = 'none';
    //    });

    //    chatContainer.addEventListener('mouseleave', function () {
    //        chatContainer.style.transition = 'transform 0.5s ease';
    //        chatContainer.style.transform = 'rotateY(0deg) rotateX(0deg)';
    //    });
    //}

    // Same for recipe details
    const recipeDetails = document.querySelector('.recipe-details');
    if (recipeDetails) {
        recipeDetails.addEventListener('mousemove', function (e) {
            const rect = recipeDetails.getBoundingClientRect();
            const xAxis = ((rect.left + rect.width / 2) - e.clientX) / 25;
            const yAxis = ((rect.top + rect.height / 2) - e.clientY) / 25;
            recipeDetails.style.transform = `rotateY(${xAxis}deg) rotateX(${yAxis}deg) translateZ(10px)`;
        });

        recipeDetails.addEventListener('mouseenter', function () {
            recipeDetails.style.transition = 'none';
        });

        //recipeDetails.addEventListener('mouseleave', function () {
        //    recipeDetails.style.transition = 'transform 0.5s ease';
        //    recipeDetails.style.transform = 'rotateY(0deg) rotateX(0deg) translateZ(0)';
        //});
    }
});
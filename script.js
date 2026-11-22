const messageForm = document.getElementById("messageForm");
const messageInput = document.getElementById("messageInput");
const messages = document.getElementById("messages");
const typing = document.getElementById("typing");
const quickReplies = document.getElementById("quickReplies");
const newChat = document.getElementById("newChat");
const conversationStatus = document.getElementById("conversationStatus");
const detailStatus = document.getElementById("detailStatus");
const conversationId = document.getElementById("conversationId");
const agentName = document.getElementById("agentName");
const joinConversation = document.getElementById("joinConversation");
const closeConversation = document.getElementById("closeConversation");
const historyButton = document.getElementById("historyButton");
const detailsPanel = document.getElementById("detailsPanel");
const joinButton = document.getElementById("joinButton");
const closeDetails = document.getElementById("closeDetails");

let currentStatus = "Active";

function scrollToBottom() {
  messages.scrollTop = messages.scrollHeight;
}

function nowLabel() {
  return new Intl.DateTimeFormat("vi-VN", {
    hour: "2-digit",
    minute: "2-digit",
    hour12: false
  }).format(new Date());
}

function appendMessage(text, outgoing = true) {
  const row = document.createElement("div");
  row.className = `message-row ${outgoing ? "outgoing" : "incoming"}`;

  if (!outgoing) {
    const avatar = document.createElement("div");
    avatar.className = "mini-avatar";
    avatar.textContent = "CS";
    row.appendChild(avatar);
  }

  const content = document.createElement("div");
  content.className = "message-content";
  content.innerHTML = `
    <div class="bubble"></div>
    <time>${nowLabel()} ${outgoing ? '<span class="read">✓✓</span>' : ""}</time>
  `;
  content.querySelector(".bubble").textContent = text;
  row.appendChild(content);
  typing.before(row);
  scrollToBottom();
}

function sendMessage(text) {
  const cleanText = text.trim();
  if (!cleanText) return;

  appendMessage(cleanText);
  messageInput.value = "";
  typing.classList.add("visible");
  scrollToBottom();

  window.setTimeout(() => {
    typing.classList.remove("visible");
    let reply = "Cảm ơn bạn đã gửi thông tin. Nhân viên hỗ trợ sẽ phản hồi chi tiết ngay.";
    if (/địa chỉ|giao hàng/i.test(cleanText)) {
      reply = "Bạn có thể cập nhật địa chỉ trước khi đơn hàng được bàn giao cho đơn vị vận chuyển.";
    } else if (/nhân viên/i.test(cleanText)) {
      reply = "Mình đã chuyển yêu cầu của bạn đến nhân viên hỗ trợ. Bạn sẽ sớm được kết nối.";
    } else if (/cảm ơn/i.test(cleanText)) {
      reply = "Không có gì ạ. CareConnect luôn sẵn sàng hỗ trợ bạn!";
    }
    appendMessage(reply, false);
  }, 900);
}

messageForm.addEventListener("submit", (event) => {
  event.preventDefault();
  sendMessage(messageInput.value);
});

quickReplies.addEventListener("click", (event) => {
  if (event.target.matches("button")) sendMessage(event.target.textContent);
});

newChat.addEventListener("click", () => {
  messages.querySelectorAll(".message-row").forEach((row) => row.remove());
  const divider = messages.querySelector(".date-divider");
  if (divider) divider.remove();
  const date = document.createElement("div");
  date.className = "date-divider";
  date.innerHTML = "<span>Cuộc trò chuyện mới</span>";
  messages.insertBefore(date, typing);
  appendMessage("Chào bạn! Bạn cần CareConnect hỗ trợ điều gì?", false);
  setConversationStatus("Waiting");
  conversationId.textContent = "#CC" + Math.floor(2025000 + Math.random() * 900);
  agentName.textContent = "Chưa phân công";
});

document.querySelectorAll(".chat-item").forEach((item) => {
  item.addEventListener("click", () => {
    document.querySelectorAll(".chat-item").forEach((chat) => chat.classList.remove("active"));
    item.classList.add("active");
    setConversationStatus(item.dataset.status || "Active");
    const idText = item.querySelector(".chat-copy small")?.textContent || "";
    conversationId.textContent = idText.split(" · ")[0] || "#CC2024568";
    agentName.textContent = item.dataset.status === "Closed" ? "Nhân viên hỗ trợ" : "Chưa phân công";
  });
});

function setConversationStatus(status) {
  currentStatus = status;
  const normalized = status.toLowerCase();
  [conversationStatus, detailStatus].forEach((badge) => {
    badge.textContent = status;
    badge.className = `conversation-status ${normalized}`;
  });
  if (status === "Closed") {
    messageInput.disabled = true;
    messageInput.placeholder = "Phiên hỗ trợ đã đóng";
    joinConversation.disabled = true;
    joinConversation.textContent = "Phiên đã đóng";
  } else {
    messageInput.disabled = false;
    messageInput.placeholder = "Nhập tin nhắn...";
    joinConversation.disabled = false;
    joinConversation.textContent = "Tham gia phiên";
  }
}

joinConversation?.addEventListener("click", () => {
  if (currentStatus === "Closed") return;
  setConversationStatus("Active");
  agentName.textContent = "Minh Anh - Nhân viên hỗ trợ";
  appendMessage("Nhân viên hỗ trợ Minh Anh đã tham gia phiên.", false);
  joinConversation.textContent = "Đã tham gia phiên";
  joinConversation.disabled = true;
});

closeConversation?.addEventListener("click", () => {
  setConversationStatus("Closed");
  appendMessage("Phiên hỗ trợ đã được đóng. Cảm ơn bạn đã liên hệ CareConnect.", false);
});

historyButton?.addEventListener("click", () => {
  const history = document.createElement("div");
  history.className = "date-divider";
  history.innerHTML = "<span>Lịch sử hội thoại · đã lưu</span>";
  messages.insertBefore(history, typing);
  scrollToBottom();
});

joinButton?.addEventListener("click", () => {
  if (window.innerWidth > 760) {
    detailsPanel.style.display = detailsPanel.style.display === "none" ? "block" : "none";
  }
});

closeDetails?.addEventListener("click", () => {
  detailsPanel.style.display = "none";
});

scrollToBottom();

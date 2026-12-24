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
let currentConversationId = "CC2024568";
let connection;
const seenMessageIds = new Set();
const knownConversations = new Map();
let realtimeNotice;

function scrollToBottom() {
  messages.scrollTop = messages.scrollHeight;
}

function nowLabel(date = new Date()) {
  return new Intl.DateTimeFormat("vi-VN", {
    hour: "2-digit",
    minute: "2-digit",
    hour12: false
  }).format(date);
}

function showNotice(text) {
  const notice = document.createElement("div");
  notice.className = "date-divider";
  notice.setAttribute("role", "status");
  const label = document.createElement("span");
  label.textContent = text;
  notice.appendChild(label);
  messages.insertBefore(notice, typing);
  scrollToBottom();
  return notice;
}

function showRealtimeNotice() {
  if (!realtimeNotice?.isConnected) {
    realtimeNotice = showNotice("Kết nối thời gian thực bị gián đoạn, đang thử kết nối lại.");
  }
}

function clearRealtimeNotice() {
  realtimeNotice?.remove();
  realtimeNotice = undefined;
}

async function requestJson(url, options) {
  const response = await fetch(url, {
    ...options,
    headers: {
      "Content-Type": "application/json",
      ...options?.headers
    }
  });
  if (!response.ok) {
    const body = await response.json().catch(() => null);
    const detail = body?.error || Object.values(body?.errors || {}).flat()[0];
    throw new Error(detail || `Yêu cầu thất bại (${response.status}).`);
  }
  return response.status === 204 ? null : response.json();
}

function appendMessage(message) {
  if (seenMessageIds.has(message.id)) return;
  seenMessageIds.add(message.id);

  const outgoing = message.sender === "customer";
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
  const bubble = document.createElement("div");
  bubble.className = "bubble";
  bubble.textContent = message.text;
  const time = document.createElement("time");
  time.textContent = nowLabel(new Date(message.createdAt));
  if (outgoing) {
    const read = document.createElement("span");
    read.className = "read";
    read.textContent = "✓✓";
    time.append(" ", read);
  }
  content.append(bubble, time);
  row.appendChild(content);
  typing.before(row);
  scrollToBottom();
}

function clearMessages() {
  messages.querySelectorAll(".message-row, .date-divider").forEach((item) => item.remove());
  seenMessageIds.clear();
  const divider = document.createElement("div");
  divider.className = "date-divider";
  const label = document.createElement("span");
  label.textContent = "Hôm nay";
  divider.appendChild(label);
  messages.insertBefore(divider, typing);
}

async function loadMessages(id) {
  const items = await requestJson(`/api/conversations/${encodeURIComponent(id)}/messages`);
  if (id !== currentConversationId) return;
  clearMessages();
  items.forEach(appendMessage);
}

function setConversationStatus(status) {
  currentStatus = status;
  const normalized = status.toLowerCase();
  [conversationStatus, detailStatus].forEach((badge) => {
    badge.textContent = status;
    badge.className = `conversation-status ${normalized}`;
  });
  messageInput.disabled = status === "Closed";
  messageInput.placeholder = status === "Closed" ? "Phiên hỗ trợ đã đóng" : "Nhập tin nhắn...";
  closeConversation.disabled = status === "Closed";
  joinConversation.disabled = status === "Closed" || status === "Active";
  joinConversation.textContent = status === "Closed"
    ? "Phiên đã đóng"
    : status === "Active" ? "Đã tham gia phiên" : "Tham gia phiên";
}

function applyConversation(conversation) {
  knownConversations.set(conversation.id, conversation);
  const item = document.querySelector(`[data-conversation-id="${conversation.id}"]`);
  if (item) {
    item.dataset.status = conversation.status;
    item.querySelector(".chat-copy small").textContent =
      `#${conversation.id} · ${conversation.subject}`;
    const dot = item.querySelector(".status-dot");
    if (dot) {
      dot.className = `status-dot status-${conversation.status.toLowerCase()}`;
      dot.title = conversation.status;
    }
  }
  if (conversation.id === currentConversationId) {
    setConversationStatus(conversation.status);
    agentName.textContent = conversation.assignedAgent || "Chưa phân công";
    updateConversationHeader(conversation);
  }
}

function updateConversationHeader(conversation) {
  const heading = document.querySelector(".chat-header h1");
  const statusText = document.querySelector(".chat-header .agent-info p");
  const avatar = document.querySelector(".agent-avatar span");
  const isTechnical = conversation.subject === "Kỹ thuật";
  heading.textContent = isTechnical ? "Kỹ thuật viên" : "Bộ phận hỗ trợ";
  avatar.textContent = isTechnical ? "TV" : "CS";
  statusText.innerHTML = conversation.status === "Closed"
    ? "<span></span> Phiên đã đóng"
    : "<span></span> Đang trực tuyến";
}

async function joinCurrentConversation() {
  if (typeof signalR !== "undefined" &&
      connection?.state === signalR.HubConnectionState.Connected) {
    await connection.invoke("JoinConversation", currentConversationId);
  }
}

async function startRealtimeConnection() {
  let retryDelay = 1000;
  while (connection.state === signalR.HubConnectionState.Disconnected) {
    try {
      await connection.start();
      await joinCurrentConversation();
      clearRealtimeNotice();
      return;
    } catch (error) {
      console.error("Realtime connection failed; retrying.", error);
      showRealtimeNotice();
      await new Promise((resolve) => window.setTimeout(resolve, retryDelay));
      retryDelay = Math.min(retryDelay * 2, 15000);
    }
  }
}

async function selectConversation(id, status) {
  if (connection?.state === signalR.HubConnectionState.Connected && currentConversationId !== id) {
    await connection.invoke("LeaveConversation", currentConversationId);
  }
  currentConversationId = id;
  conversationId.textContent = `#${id}`;
  setConversationStatus(status);
  const selected = knownConversations.get(id);
  agentName.textContent = selected?.assignedAgent || "Chưa phân công";
  if (selected) updateConversationHeader(selected);
  document.querySelectorAll(".chat-item").forEach((item) => {
    item.classList.toggle("active", item.dataset.conversationId === id);
  });
  await joinCurrentConversation();
  await loadMessages(id);
}

async function sendMessage(text) {
  const cleanText = text.trim();
  if (!cleanText || currentStatus === "Closed") return;

  messageInput.value = "";
  try {
    const result = await requestJson(
      `/api/conversations/${encodeURIComponent(currentConversationId)}/messages`,
      { method: "POST", body: JSON.stringify({ text: cleanText }) }
    );
    appendMessage(result.message);
    appendMessage(result.reply);
  } catch (error) {
    showNotice(error.message);
  }
}

messageForm.addEventListener("submit", (event) => {
  event.preventDefault();
  sendMessage(messageInput.value);
});

quickReplies.addEventListener("click", (event) => {
  if (event.target.matches("button")) sendMessage(event.target.textContent);
});

newChat.addEventListener("click", async () => {
  try {
    const conversation = await requestJson("/api/conversations", {
      method: "POST",
      body: JSON.stringify({ subject: "Hỗ trợ mới" })
    });
    const item = document.createElement("button");
    item.className = "chat-item";
    item.dataset.conversationId = conversation.id;
    item.dataset.status = conversation.status;
    item.innerHTML = `
      <span class="avatar avatar-blue">KH</span>
      <span class="chat-copy"><strong>Bộ phận hỗ trợ</strong><small></small></span>
      <span class="status-dot status-waiting" title="Đang chờ"></span>
    `;
    document.querySelector(".chat-nav").appendChild(item);
    applyConversation(conversation);
    await selectConversation(conversation.id, conversation.status);
  } catch (error) {
    showNotice(error.message);
  }
});

document.querySelector(".chat-nav").addEventListener("click", async (event) => {
  const item = event.target.closest(".chat-item");
  if (!item) return;
  try {
    await selectConversation(item.dataset.conversationId, item.dataset.status || "Active");
  } catch (error) {
    showNotice(error.message);
  }
});

joinConversation.addEventListener("click", async () => {
  try {
    const conversation = await requestJson(
      `/api/conversations/${encodeURIComponent(currentConversationId)}/status`,
      { method: "PATCH", body: JSON.stringify({ status: "Active" }) }
    );
    applyConversation(conversation);
    showNotice("Phiên hỗ trợ đã được tiếp nhận.");
  } catch (error) {
    showNotice(error.message);
  }
});

closeConversation.addEventListener("click", async () => {
  try {
    const conversation = await requestJson(
      `/api/conversations/${encodeURIComponent(currentConversationId)}/status`,
      { method: "PATCH", body: JSON.stringify({ status: "Closed" }) }
    );
    applyConversation(conversation);
  } catch (error) {
    showNotice(error.message);
  }
});

historyButton.addEventListener("click", () => loadMessages(currentConversationId)
  .catch((error) => showNotice(error.message)));

joinButton.addEventListener("click", () => {
  if (window.innerWidth > 760) {
    detailsPanel.style.display = detailsPanel.style.display === "none" ? "block" : "none";
  }
});

closeDetails.addEventListener("click", () => {
  detailsPanel.style.display = "none";
});

async function initialize() {
  try {
    const conversations = await requestJson("/api/conversations");
    conversations.forEach(applyConversation);
    const initial = conversations.find((item) => item.id === currentConversationId)
      || conversations[0];
    if (!initial) throw new Error("Chưa có phiên hỗ trợ nào.");
    currentConversationId = initial.id;
    conversationId.textContent = `#${initial.id}`;
    setConversationStatus(initial.status);
    agentName.textContent = initial.assignedAgent || "Chưa phân công";
    updateConversationHeader(initial);
    await loadMessages(initial.id);
  } catch (error) {
    showNotice(`Không thể tải dữ liệu chat: ${error.message}`);
    return;
  }

  if (typeof signalR === "undefined") {
    showNotice("Không tải được thư viện kết nối thời gian thực. Tin nhắn vẫn được lưu qua API.");
    return;
  }

  connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/chat")
    .withAutomaticReconnect()
    .build();
  connection.on("MessageReceived", (message) => {
    if (message.conversationId === currentConversationId) appendMessage(message);
  });
  connection.on("ConversationUpdated", applyConversation);
  connection.onreconnecting((error) => {
    console.error("Realtime connection interrupted.", error);
    showRealtimeNotice();
  });
  connection.onreconnected(async () => {
    clearRealtimeNotice();
    try {
      await joinCurrentConversation();
      await loadMessages(currentConversationId);
    } catch (error) {
      showNotice(`Không thể khôi phục kết nối chat: ${error.message}`);
    }
  });
  connection.onclose(() => startRealtimeConnection());
  await startRealtimeConnection();
}

initialize();

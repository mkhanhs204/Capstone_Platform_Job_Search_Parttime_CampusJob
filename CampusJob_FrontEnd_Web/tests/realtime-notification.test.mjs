import test from "node:test"
import assert from "node:assert/strict"
import * as signalR from "@microsoft/signalr"

// Accept self-signed cert for local testing
process.env.NODE_TLS_REJECT_UNAUTHORIZED = "0"

const API_BASE = "https://localhost:7087"

test("SignalR notification hub receives real-time broadcast and user notifications", async () => {
  // 1. Login as admin
  const loginRes = await fetch(`${API_BASE}/api/auth/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      usernameOrEmail: "admin",
      password: "admin123",
    }),
  })

  assert.equal(loginRes.ok, true, "Admin login should succeed")
  const loginData = await loginRes.json()
  const token = loginData.accessToken || loginData.token
  assert.ok(token, "Access token must be present")

  // 2. Connect via SignalR Hub
  const receivedEvents = []
  let resolveEvent
  const eventPromise = new Promise((resolve) => {
    resolveEvent = resolve
  })

  const hubConnection = new signalR.HubConnectionBuilder()
    .withUrl(`${API_BASE}/hubs/notifications`, {
      accessTokenFactory: () => token,
      transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
    })
    .withAutomaticReconnect()
    .build()

  hubConnection.on("ReceiveNotification", (data) => {
    receivedEvents.push(data)
    resolveEvent(data)
  })

  await hubConnection.start()
  assert.equal(hubConnection.state, signalR.HubConnectionState.Connected, "SignalR should be connected")

  // 3. Post a broadcast notification as Admin
  const testTitle = `Test Realtime Notif ${Date.now()}`
  const testContent = "Nội dung kiểm tra thông báo thời gian thực"

  const broadcastRes = await fetch(`${API_BASE}/api/admin/notifications/broadcast`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${token}`,
    },
    body: JSON.stringify({
      title: testTitle,
      content: testContent,
      targetRole: "ALL",
      notificationType: "SYSTEM",
    }),
  })

  assert.equal(broadcastRes.ok, true, "Broadcast notification should succeed")

  // 4. Wait for SignalR event (timeout after 5 seconds)
  const received = await Promise.race([
    eventPromise,
    new Promise((_, reject) => setTimeout(() => reject(new Error("Timeout waiting for real-time notification")), 5000)),
  ])

  assert.ok(received, "Should have received notification via SignalR")
  const receivedTitle = received.title || received.Title
  const receivedMessage = received.message || received.Message
  assert.equal(receivedTitle, testTitle, "Title must match broadcasted title")
  assert.equal(receivedMessage, testContent, "Content must match broadcasted content")

  // Clean up
  await hubConnection.stop()
})

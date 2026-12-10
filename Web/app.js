const API_BASE = "http://localhost:8080";

const loadForm = document.getElementById("load-form");
const createForm = document.getElementById("create-form");
const transfersList = document.getElementById("transfers-list");
const statusMessage = document.getElementById("status-message");

function setStatus(text, isError = false) {
  statusMessage.textContent = text;
  statusMessage.style.color = isError ? "#b91c1c" : "#334155";
}

function renderTransfers(items) {
  transfersList.innerHTML = "";
  if (!Array.isArray(items) || items.length === 0) {
    transfersList.innerHTML = "<p>No transfers found for this customer.</p>";
    return;
  }

  for (const item of items) {
    const div = document.createElement("div");
    div.className = "transfer-item";
    div.textContent =
      `#${item.id} | Recipient: ${item.recipientId} | Amount: ${item.amount} | Fee: ${item.fee} | Total: ${item.total} | Status: ${item.status}`;
    transfersList.appendChild(div);
  }
}

async function fetchTransfers(customerId) {
  setStatus("Loading transfers...");
  try {
    const response = await fetch(`${API_BASE}/customers/${customerId}/transfers`);
    if (!response.ok) {
      throw new Error(`HTTP ${response.status}`);
    }
    const data = await response.json();
    const list = Array.isArray(data) ? data : (data.transfers ?? data.items ?? []);
    renderTransfers(list);
    setStatus(`Loaded ${list.length} transfer(s) for customer ${customerId}.`);
  } catch (err) {
    setStatus(`Failed to load transfers: ${err.message}`, true);
  }
}

loadForm.addEventListener("submit", (e) => {
  e.preventDefault();
  const customerId = document.getElementById("view-customer-id").value;
  fetchTransfers(customerId);
});

createForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  const customerId = Number(document.getElementById("create-customer-id").value);
  const payload = {
    customerId,
    recipientId: Number(document.getElementById("recipient-id").value),
    amount: Number(document.getElementById("amount").value)
  };

  setStatus("Creating transfer...");
  try {
    const response = await fetch(`${API_BASE}/transfers`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });

    if (!response.ok) {
      const errorBody = await response.text();
      throw new Error(`HTTP ${response.status}: ${errorBody}`);
    }

    setStatus("Transfer created.");
    document.getElementById("view-customer-id").value = customerId;
    await fetchTransfers(customerId);
  } catch (err) {
    setStatus(`Failed to create transfer: ${err.message}`, true);
  }
});

fetchTransfers(1);
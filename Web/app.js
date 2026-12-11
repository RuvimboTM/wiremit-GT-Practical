const API_BASE = "http://localhost:8080";

// Filled from the API for the currently selected customer: { recipientId: fullName }
let recipientNames = {};

const apiStatusEl = document.getElementById("api-status");
const formEl = document.getElementById("transfer-form");
const customerSelectEl = document.getElementById("customer-select");
const recipientSelectEl = document.getElementById("recipient-select");
const amountInputEl = document.getElementById("amount-input");
const summaryAmountEl = document.getElementById("summary-amount");
const summaryFeeEl = document.getElementById("summary-fee");
const summaryTotalEl = document.getElementById("summary-total");
const submitBtnEl = document.getElementById("submit-btn");
const formFeedbackEl = document.getElementById("form-feedback");
const statusFilterEl = document.getElementById("status-filter");
const tableFeedbackEl = document.getElementById("table-feedback");
const tbodyEl = document.getElementById("transfers-tbody");

function escapeHtml(value) {
  return String(value).replace(/[&<>"']/g, (c) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    '"': "&quot;",
    "'": "&#39;"
  }[c]));
}

function formatMoney(value) {
  return Number(value).toLocaleString("en-US", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2
  });
}

function formatCreatedDate(isoString) {
  if (!isoString) return "-";
  const date = new Date(isoString);
  if (Number.isNaN(date.getTime())) return isoString;
  return date.toLocaleString("en-US", {
    month: "numeric",
    day: "numeric",
    year: "numeric",
    hour: "numeric",
    minute: "2-digit",
    second: "2-digit",
    hour12: true
  });
}

function calculateFeePreview(amount) {
  if (!Number.isFinite(amount) || amount <= 0) {
    return null;
  }
  const fee = Math.max(2, Number((amount * 0.03).toFixed(2)));
  const total = Number((amount + fee).toFixed(2));
  return { amount, fee, total };
}

function updateSummary() {
  const raw = amountInputEl.value.trim();
  if (!raw) {
    summaryAmountEl.textContent = "-";
    summaryFeeEl.textContent = "-";
    summaryTotalEl.textContent = "-";
    return;
  }
  const parsed = Number(raw);
  const calc = calculateFeePreview(parsed);
  if (!calc) {
    summaryAmountEl.textContent = "-";
    summaryFeeEl.textContent = "-";
    summaryTotalEl.textContent = "-";
    return;
  }
  summaryAmountEl.textContent = formatMoney(calc.amount);
  summaryFeeEl.textContent = formatMoney(calc.fee);
  summaryTotalEl.textContent = formatMoney(calc.total);
}

function setFeedback(el, message, type = "") {
  el.textContent = message;
  el.className = "feedback";
  if (type === "error") el.classList.add("feedback--error");
  if (type === "success") el.classList.add("feedback--success");
}

function renderStatusBadge(status) {
  const normalized = String(status || "").toUpperCase();
  const cls =
    normalized === "PENDING"
      ? "badge--pending"
      : normalized === "PAID"
        ? "badge--paid"
        : normalized === "CANCELLED"
          ? "badge--cancelled"
          : "badge--failed";
  return `<span class="badge ${cls}">${normalized}</span>`;
}

function renderTransfers(transfers) {
  if (!Array.isArray(transfers) || transfers.length === 0) {
    tbodyEl.innerHTML = `<tr><td colspan="8" class="empty-cell">No transfers found.</td></tr>`;
    return;
  }

  tbodyEl.innerHTML = transfers
    .map((t) => {
      const recipientName = escapeHtml(
        recipientNames[t.recipientId] || `Recipient #${t.recipientId}`
      );
      const isPending = String(t.status || "").toUpperCase() === "PENDING";
      const actionHtml = isPending
        ? `<button type="button" class="btn--cancel" data-cancel-id="${t.id}">Cancel</button>`
        : "";

      return `
        <tr>
          <td>${t.id}</td>
          <td>${recipientName}</td>
          <td>${formatMoney(t.amount)}</td>
          <td>${formatMoney(t.fee)}</td>
          <td>${formatMoney(t.total)}</td>
          <td>${renderStatusBadge(t.status)}</td>
          <td>${formatCreatedDate(t.createdAt)}</td>
          <td class="col-action">${actionHtml}</td>
        </tr>
      `;
    })
    .join("");
}

async function checkHealth() {
  try {
    const res = await fetch(`${API_BASE}/health`);
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    apiStatusEl.textContent = "API :8080 Online";
    apiStatusEl.className = "api-badge api-badge--ok";
  } catch {
    apiStatusEl.textContent = "API :8080 Offline";
    apiStatusEl.className = "api-badge api-badge--err";
  }
}

async function loadCustomers() {
  const res = await fetch(`${API_BASE}/customers`);
  if (!res.ok) throw new Error(`Failed to load customers (${res.status})`);
  const customers = await res.json();

  if (customers.length === 0) {
    customerSelectEl.replaceChildren(new Option("No customers", ""));
    return;
  }

  customerSelectEl.replaceChildren(
    ...customers.map((c) => new Option(c.fullName, c.id))
  );
}

async function loadRecipients() {
  const customerId = Number(customerSelectEl.value);
  if (!customerId) {
    recipientNames = {};
    recipientSelectEl.replaceChildren(new Option("No recipients", ""));
    submitBtnEl.disabled = true;
    return;
  }

  const res = await fetch(`${API_BASE}/customers/${customerId}/recipients`);
  if (!res.ok) throw new Error(`Failed to load recipients (${res.status})`);
  const recipients = await res.json();

  recipientNames = Object.fromEntries(recipients.map((r) => [r.id, r.fullName]));

  if (recipients.length === 0) {
    recipientSelectEl.replaceChildren(new Option("No recipients", ""));
    submitBtnEl.disabled = true;
  } else {
    recipientSelectEl.replaceChildren(
      ...recipients.map((r) => new Option(`${r.fullName} (${r.countryCode})`, r.id))
    );
    submitBtnEl.disabled = false;
  }
}

async function loadTransfers() {
  const customerId = Number(customerSelectEl.value);
  if (!customerId) {
    renderTransfers([]);
    return;
  }

  const status = statusFilterEl.value;
  const query = status ? `?status=${encodeURIComponent(status)}` : "";

  try {
    setFeedback(tableFeedbackEl, "");
    const res = await fetch(`${API_BASE}/customers/${customerId}/transfers${query}`);
    if (!res.ok) {
      const errBody = await res.json().catch(() => ({}));
      throw new Error(errBody.error || `Failed to load transfers (${res.status})`);
    }
    const data = await res.json();
    renderTransfers(data);
  } catch (err) {
    tbodyEl.innerHTML = `<tr><td colspan="8" class="empty-cell">Unable to load transfers.</td></tr>`;
    setFeedback(tableFeedbackEl, err.message, "error");
  }
}

async function handleCreateTransfer(event) {
  event.preventDefault();
  setFeedback(formFeedbackEl, "");

  const customerId = Number(customerSelectEl.value);
  const recipientId = Number(recipientSelectEl.value);
  const amount = Number(amountInputEl.value);

  if (!customerId || !recipientId) {
    setFeedback(formFeedbackEl, "Select a customer and a recipient.", "error");
    return;
  }

  if (!Number.isFinite(amount) || amount < 10 || amount > 1000) {
    setFeedback(formFeedbackEl, "Enter an amount between USD 10 and 1,000.", "error");
    return;
  }

  submitBtnEl.disabled = true;
  try {
    const res = await fetch(`${API_BASE}/transfers`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ customerId, recipientId, amount })
    });

    const data = await res.json().catch(() => ({}));
    if (!res.ok) {
      throw new Error(data.error || data.title || `Transfer failed (${res.status})`);
    }

    amountInputEl.value = "";
    updateSummary();
    setFeedback(formFeedbackEl, `Transfer #${data.id} created (${data.status}).`, "success");
    await loadTransfers();
  } catch (err) {
    setFeedback(formFeedbackEl, err.message, "error");
  } finally {
    submitBtnEl.disabled = false;
  }
}

async function handleCancelTransfer(transferId) {
  try {
    setFeedback(tableFeedbackEl, "");
    const res = await fetch(`${API_BASE}/transfers/${transferId}/cancel`, {
      method: "PATCH"
    });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) {
      throw new Error(data.error || `Could not cancel transfer #${transferId} (${res.status})`);
    }
    setFeedback(tableFeedbackEl, `Transfer #${transferId} cancelled.`, "success");
    await loadTransfers();
  } catch (err) {
    setFeedback(tableFeedbackEl, err.message, "error");
  }
}

// Recipients must load before transfers so the name lookup is ready for the table.
async function onCustomerChange() {
  try {
    await loadRecipients();
    await loadTransfers();
  } catch (err) {
    setFeedback(formFeedbackEl, err.message, "error");
  }
}

async function init() {
  checkHealth();
  try {
    await loadCustomers();
    await onCustomerChange();
  } catch (err) {
    setFeedback(formFeedbackEl, err.message, "error");
    tbodyEl.innerHTML = `<tr><td colspan="8" class="empty-cell">Unable to load data.</td></tr>`;
  }
}

amountInputEl.addEventListener("input", updateSummary);
customerSelectEl.addEventListener("change", onCustomerChange);
statusFilterEl.addEventListener("change", loadTransfers);
formEl.addEventListener("submit", handleCreateTransfer);

tbodyEl.addEventListener("click", (event) => {
  const btn = event.target.closest("[data-cancel-id]");
  if (!btn) return;
  const id = btn.getAttribute("data-cancel-id");
  if (id) handleCancelTransfer(id);
});

init();
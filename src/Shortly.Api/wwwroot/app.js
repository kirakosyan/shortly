const state = {
  domains: [],
  createdShortUrl: null,
  qrObjectUrl: null
};

const elements = {
  portalStatus: document.getElementById("portal-status"),
  shortenForm: document.getElementById("shorten-form"),
  shortenUrl: document.getElementById("shorten-url"),
  shortenDomain: document.getElementById("shorten-domain"),
  shortenSubmit: document.getElementById("shorten-submit"),
  shortenClear: document.getElementById("shorten-clear"),
  shortenFeedback: document.getElementById("shorten-feedback"),
  createdCard: document.getElementById("created-card"),
  createdShortUrl: document.getElementById("created-short-url"),
  createdShortCode: document.getElementById("created-short-code"),
  createdDomain: document.getElementById("created-domain"),
  createdOriginalUrl: document.getElementById("created-original-url"),
  createdState: document.getElementById("created-state"),
  copyShortUrl: document.getElementById("copy-short-url"),
  useShortUrlForQr: document.getElementById("use-short-url-for-qr"),
  useOriginalUrlForQr: document.getElementById("use-original-url-for-qr"),
  addDomainForm: document.getElementById("add-domain-form"),
  newDomain: document.getElementById("new-domain"),
  domainFeedback: document.getElementById("domain-feedback"),
  domainEmpty: document.getElementById("domain-empty"),
  domainList: document.getElementById("domain-list"),
  domainRowTemplate: document.getElementById("domain-row-template"),
  qrForm: document.getElementById("qr-form"),
  qrUrl: document.getElementById("qr-url"),
  clearQr: document.getElementById("clear-qr"),
  qrFeedback: document.getElementById("qr-feedback"),
  qrPreviewShell: document.getElementById("qr-preview-shell"),
  qrPreview: document.getElementById("qr-preview"),
  qrDownload: document.getElementById("qr-download")
};

document.addEventListener("DOMContentLoaded", () => {
  bindEvents();
  initializePortal().catch((error) => {
    console.error(error);
    setPortalStatus("Portal failed to load. Check the API and refresh.", "error");
  });
});

function bindEvents() {
  elements.shortenForm.addEventListener("submit", handleShortenSubmit);
  elements.shortenClear.addEventListener("click", clearShortener);
  elements.copyShortUrl.addEventListener("click", handleCopyShortUrl);
  elements.useShortUrlForQr.addEventListener("click", () => useShortUrlForQr(false));
  elements.useOriginalUrlForQr.addEventListener("click", () => useShortUrlForQr(true));

  elements.addDomainForm.addEventListener("submit", handleAddDomainSubmit);

  elements.qrForm.addEventListener("submit", handleGenerateQrSubmit);
  elements.clearQr.addEventListener("click", clearQrSection);
}

async function initializePortal() {
  setPortalStatus("Loading domains and portal state...", "neutral");
  await loadDomains();
  setPortalStatus("Portal ready. Startup migration and domain state are live.", "success");
}

async function loadDomains(preferredDomainId) {
  const domains = await getJson("/api/domains");
  state.domains = domains;

  renderDomainOptions(preferredDomainId);
  renderDomainList();
  syncCreateAvailability();
}

function renderDomainOptions(preferredDomainId) {
  const previouslySelected = preferredDomainId ?? elements.shortenDomain.value;
  elements.shortenDomain.innerHTML = "";

  for (const domain of state.domains) {
    const option = document.createElement("option");
    option.value = domain.domain;
    option.textContent = domain.domain + (domain.isDefault ? " - default" : "");
    option.dataset.domainId = domain.id;
    elements.shortenDomain.append(option);
  }

  const preferredDomain = state.domains.find((domain) => domain.id === preferredDomainId)
    ?? state.domains.find((domain) => domain.domain === previouslySelected)
    ?? state.domains[0];

  if (preferredDomain) {
    elements.shortenDomain.value = preferredDomain.domain;
  }
}

function renderDomainList() {
  elements.domainList.innerHTML = "";
  elements.domainEmpty.hidden = state.domains.length !== 0;

  for (const domain of state.domains) {
    const rowFragment = elements.domainRowTemplate.content.cloneNode(true);
    const row = rowFragment.querySelector("[data-testid='domain-row']");
    const input = rowFragment.querySelector("[data-testid='domain-inline-input']");
    const defaultBadge = rowFragment.querySelector("[data-testid='domain-default-badge']");
    const saveButton = rowFragment.querySelector("[data-testid='domain-save']");
    const deleteButton = rowFragment.querySelector("[data-testid='domain-delete']");

    row.dataset.domainId = domain.id;
    input.value = domain.domain;
    defaultBadge.hidden = !domain.isDefault;

    saveButton.addEventListener("click", async () => {
      await saveDomain(row.dataset.domainId, input.value.trim());
    });

    deleteButton.addEventListener("click", async () => {
      await deleteDomain(row.dataset.domainId, domain.domain);
    });

    elements.domainList.append(rowFragment);
  }
}

function syncCreateAvailability() {
  const hasDomains = state.domains.length > 0;
  elements.shortenSubmit.disabled = !hasDomains;

  if (!hasDomains) {
    elements.shortenFeedback.dataset.locked = "domains";
    showFeedback(
      elements.shortenFeedback,
      "Add at least one predefined domain before creating a short URL.",
      "error");
  } else if (elements.shortenFeedback.dataset.locked === "domains") {
    hideFeedback(elements.shortenFeedback);
  }
}

async function handleShortenSubmit(event) {
  event.preventDefault();
  hideFeedback(elements.shortenFeedback);

  const payload = {
    url: elements.shortenUrl.value.trim(),
    domain: elements.shortenDomain.value
  };

  const response = await fetch("/api/short-urls", {
    method: "POST",
    headers: {
      "Content-Type": "application/json"
    },
    body: JSON.stringify(payload)
  });

  if (!response.ok) {
    showFeedback(elements.shortenFeedback, await readProblemMessage(response), "error");
    return;
  }

  const result = await response.json();
  state.createdShortUrl = result;

  elements.createdShortUrl.textContent = result.shortUrl;
  elements.createdShortCode.textContent = result.shortCode;
  elements.createdDomain.textContent = result.domain;
  elements.createdOriginalUrl.textContent = result.url;
  elements.createdState.textContent = result.wasReused ? "Reused" : "Created";
  elements.createdCard.hidden = false;
  elements.useShortUrlForQr.disabled = false;
  elements.useOriginalUrlForQr.disabled = false;

  showFeedback(
    elements.shortenFeedback,
    result.wasReused
      ? "An active short URL for that URL and domain already existed, so the existing code was reused."
      : "Short URL created successfully.",
    result.wasReused ? "neutral" : "success");
}

function clearShortener() {
  elements.shortenForm.reset();
  elements.createdCard.hidden = true;
  elements.useShortUrlForQr.disabled = true;
  elements.useOriginalUrlForQr.disabled = true;
  state.createdShortUrl = null;
  hideFeedback(elements.shortenFeedback);

  if (state.domains[0]) {
    elements.shortenDomain.value = state.domains[0].domain;
  }
}

async function handleCopyShortUrl() {
  if (!state.createdShortUrl) {
    return;
  }

  try {
    await navigator.clipboard.writeText(state.createdShortUrl.shortUrl);
    showFeedback(elements.shortenFeedback, "Short URL copied to clipboard.", "success");
  } catch {
    showFeedback(elements.shortenFeedback, "Clipboard access was unavailable. Copy the URL manually from the result card.", "neutral");
  }
}

function useShortUrlForQr(useOriginalUrl) {
  if (!state.createdShortUrl) {
    return;
  }

  elements.qrUrl.value = useOriginalUrl
    ? state.createdShortUrl.url
    : state.createdShortUrl.shortUrl;

  document.getElementById("qr").scrollIntoView({ behavior: "smooth", block: "start" });
}

async function handleAddDomainSubmit(event) {
  event.preventDefault();
  hideFeedback(elements.domainFeedback);

  const response = await fetch("/api/domains", {
    method: "POST",
    headers: {
      "Content-Type": "application/json"
    },
    body: JSON.stringify({
      domain: elements.newDomain.value.trim()
    })
  });

  if (!response.ok) {
    showFeedback(elements.domainFeedback, await readProblemMessage(response), "error");
    return;
  }

  const created = await response.json();
  elements.newDomain.value = "";
  await loadDomains(created.id);
  showFeedback(elements.domainFeedback, "Domain added successfully.", "success");
}

async function saveDomain(id, domainValue) {
  hideFeedback(elements.domainFeedback);

  const response = await fetch(`/api/domains/${id}`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json"
    },
    body: JSON.stringify({
      domain: domainValue
    })
  });

  if (!response.ok) {
    showFeedback(elements.domainFeedback, await readProblemMessage(response), "error");
    return;
  }

  await loadDomains(id);
  showFeedback(elements.domainFeedback, "Domain updated.", "success");
}

async function deleteDomain(id, domainName) {
  hideFeedback(elements.domainFeedback);

  const confirmed = window.confirm(`Delete '${domainName}' from the predefined domain list?`);
  if (!confirmed) {
    return;
  }

  const response = await fetch(`/api/domains/${id}`, {
    method: "DELETE"
  });

  if (!response.ok) {
    showFeedback(elements.domainFeedback, await readProblemMessage(response), "error");
    return;
  }

  await loadDomains();
  showFeedback(elements.domainFeedback, "Domain removed from the active list.", "neutral");
}

async function handleGenerateQrSubmit(event) {
  event.preventDefault();
  hideFeedback(elements.qrFeedback);
  clearQrPreview();

  const response = await fetch("/api/qr-codes", {
    method: "POST",
    headers: {
      "Content-Type": "application/json"
    },
    body: JSON.stringify({
      url: elements.qrUrl.value.trim()
    })
  });

  if (!response.ok) {
    showFeedback(elements.qrFeedback, await readProblemMessage(response), "error");
    return;
  }

  const blob = await response.blob();
  state.qrObjectUrl = URL.createObjectURL(blob);
  elements.qrPreview.src = state.qrObjectUrl;
  elements.qrDownload.href = state.qrObjectUrl;
  elements.qrDownload.download = readDownloadFileName(response.headers.get("content-disposition")) ?? "shortly-qr.png";
  elements.qrPreviewShell.hidden = false;

  showFeedback(elements.qrFeedback, "QR code generated and ready to download.", "success");
}

function clearQrSection() {
  elements.qrForm.reset();
  hideFeedback(elements.qrFeedback);
  clearQrPreview();
}

function clearQrPreview() {
  if (state.qrObjectUrl) {
    URL.revokeObjectURL(state.qrObjectUrl);
    state.qrObjectUrl = null;
  }

  elements.qrPreview.removeAttribute("src");
  elements.qrDownload.removeAttribute("href");
  elements.qrPreviewShell.hidden = true;
}

function showFeedback(element, message, tone) {
  element.hidden = false;
  element.textContent = message;
  element.className = `feedback feedback-${tone}`;
}

function hideFeedback(element) {
  element.hidden = true;
  element.textContent = "";
  element.className = "feedback";
  delete element.dataset.locked;
}

function setPortalStatus(message, tone) {
  elements.portalStatus.textContent = message;
  elements.portalStatus.className = `portal-status portal-status-${tone}`;
}

async function getJson(url) {
  const response = await fetch(url, {
    headers: {
      Accept: "application/json"
    }
  });

  if (!response.ok) {
    throw new Error(await readProblemMessage(response));
  }

  return response.json();
}

async function readProblemMessage(response) {
  try {
    const body = await response.json();

    if (body?.errors) {
      return Object.values(body.errors)
        .flat()
        .join(" ");
    }

    if (body?.detail) {
      return body.detail;
    }

    if (body?.title) {
      return body.title;
    }
  } catch {
    // Ignore parse failures and fall back to status text.
  }

  return response.statusText || "The request failed.";
}

function readDownloadFileName(contentDisposition) {
  if (!contentDisposition) {
    return null;
  }

  const match = /filename="?([^"]+)"?/i.exec(contentDisposition);
  return match?.[1] ?? null;
}

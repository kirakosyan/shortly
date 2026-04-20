const defaultSearchResponse = () => ({
  items: [],
  totalCount: 0,
  pageNumber: 1,
  pageSize: 10,
  totalPages: 0
});

const hashToView = {
  "#workbench": "workbench",
  "#shortener": "workbench",
  "#domains": "workbench",
  "#qr": "workbench",
  "#insights": "insights",
  "#search": "insights",
  "#dashboard": "insights"
};

const state = {
  currentUser: null,
  domains: [],
  createdShortUrl: null,
  qrObjectUrl: null,
  searchResponse: defaultSearchResponse(),
  dashboard: null,
  activeView: "workbench",
  insightsLoaded: false,
  insightsDirty: true,
  search: {
    pageNumber: 1,
    pageSize: 10,
    hasExecuted: false
  },
  details: {
    currentLinkId: null
  }
};

const elements = {
  portalStatus: document.getElementById("portal-status"),
  currentUserName: document.getElementById("current-user-name"),
  currentUserEmail: document.getElementById("current-user-email"),
  authModeBadge: document.getElementById("auth-mode-badge"),
  signOutButton: document.getElementById("sign-out-button"),
  viewTabs: Array.from(document.querySelectorAll("[data-view-target]")),
  workbenchView: document.getElementById("workbench-view"),
  insightsView: document.getElementById("insights-view"),
  insightsTabIndicator: document.getElementById("insights-tab-indicator"),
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
  createdBy: document.getElementById("created-by"),
  createdAt: document.getElementById("created-at"),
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
  qrDownload: document.getElementById("qr-download"),
  searchPanel: document.getElementById("search"),
  searchForm: document.getElementById("search-form"),
  searchQuery: document.getElementById("search-query"),
  searchDomain: document.getElementById("search-domain"),
  searchFrom: document.getElementById("search-from"),
  searchTo: document.getElementById("search-to"),
  searchSubmit: document.getElementById("search-submit"),
  searchReset: document.getElementById("search-reset"),
  searchCount: document.getElementById("search-count"),
  searchSummary: document.getElementById("search-summary"),
  searchFeedback: document.getElementById("search-feedback"),
  searchIdle: document.getElementById("search-idle"),
  searchEmpty: document.getElementById("search-empty"),
  searchResults: document.getElementById("search-results"),
  searchRowTemplate: document.getElementById("search-row-template"),
  searchPreviousPage: document.getElementById("search-previous-page"),
  searchNextPage: document.getElementById("search-next-page"),
  searchPageIndicator: document.getElementById("search-page-indicator"),
  detailsDialog: document.getElementById("details-dialog"),
  detailsClose: document.getElementById("details-close"),
  detailsTitle: document.getElementById("details-title"),
  detailsFeedback: document.getElementById("details-feedback"),
  detailsLoading: document.getElementById("details-loading"),
  detailsContent: document.getElementById("details-content"),
  detailsShortUrl: document.getElementById("details-short-url"),
  detailsOriginalUrl: document.getElementById("details-original-url"),
  detailsShortCode: document.getElementById("details-short-code"),
  detailsDomain: document.getElementById("details-domain"),
  detailsCreatedAt: document.getElementById("details-created-at"),
  detailsCreatedBy: document.getElementById("details-created-by"),
  detailsTotalClicks: document.getElementById("details-total-clicks"),
  detailsUniqueVisitors: document.getElementById("details-unique-visitors"),
  detailsLastVisit: document.getElementById("details-last-visit"),
  detailsVisitsEmpty: document.getElementById("details-visits-empty"),
  detailsVisits: document.getElementById("details-visits"),
  visitRowTemplate: document.getElementById("visit-row-template"),
  dashboardForm: document.getElementById("dashboard-form"),
  dashboardDomain: document.getElementById("dashboard-domain"),
  dashboardFrom: document.getElementById("dashboard-from"),
  dashboardTo: document.getElementById("dashboard-to"),
  dashboardRefresh: document.getElementById("dashboard-refresh"),
  dashboardReset: document.getElementById("dashboard-reset"),
  dashboardFeedback: document.getElementById("dashboard-feedback"),
  dashboardTotalLinks: document.getElementById("dashboard-total-links"),
  dashboardTotalClicks: document.getElementById("dashboard-total-clicks"),
  dashboardUniqueVisitors: document.getElementById("dashboard-unique-visitors"),
  dashboardLastVisit: document.getElementById("dashboard-last-visit"),
  dashboardTopDomains: document.getElementById("dashboard-top-domains"),
  dashboardTopCreators: document.getElementById("dashboard-top-creators")
};

const timestampFormatter = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short"
});

document.addEventListener("DOMContentLoaded", () => {
  bindEvents();
  initializePortal().catch((error) => {
    console.error(error);
    setPortalStatus("Portal failed to load. Check authentication and refresh.", "error");
  });
});

function bindEvents() {
  elements.signOutButton.addEventListener("click", handleSignOut);

  for (const tabButton of elements.viewTabs) {
    tabButton.addEventListener("click", async () => {
      await activateView(tabButton.dataset.viewTarget, { historyMode: "push" });
    });
  }

  const syncViewFromLocation = () => {
    const requestedView = readRequestedView();
    const shouldCanonicalizeHash = shouldCanonicalizeCurrentHash(requestedView);

    if (requestedView !== state.activeView || shouldCanonicalizeHash) {
      activateView(requestedView, {
        historyMode: shouldCanonicalizeHash ? "replace" : "none"
      }).catch((error) => {
        console.error(error);
        setPortalStatus("Unable to switch views.", "error");
      });
    }
  };

  window.addEventListener("hashchange", syncViewFromLocation);
  window.addEventListener("popstate", syncViewFromLocation);

  elements.shortenForm.addEventListener("submit", handleShortenSubmit);
  elements.shortenClear.addEventListener("click", clearShortener);
  elements.copyShortUrl.addEventListener("click", handleCopyShortUrl);
  elements.useShortUrlForQr.addEventListener("click", () => useShortUrlForQr(false));
  elements.useOriginalUrlForQr.addEventListener("click", () => useShortUrlForQr(true));

  elements.addDomainForm.addEventListener("submit", handleAddDomainSubmit);

  elements.qrForm.addEventListener("submit", handleGenerateQrSubmit);
  elements.clearQr.addEventListener("click", clearQrSection);

  elements.searchForm.addEventListener("submit", handleSearchSubmit);
  elements.searchReset.addEventListener("click", resetSearch);
  elements.searchPreviousPage.addEventListener("click", () => changeSearchPage(-1));
  elements.searchNextPage.addEventListener("click", () => changeSearchPage(1));
  elements.detailsClose.addEventListener("click", closeDetails);
  elements.detailsDialog.addEventListener("cancel", (event) => {
    event.preventDefault();
    closeDetails();
  });

  elements.dashboardForm.addEventListener("submit", handleDashboardSubmit);
  elements.dashboardReset.addEventListener("click", resetDashboard);
}

async function initializePortal() {
  setPortalStatus("Loading authenticated portal state...", "neutral");
  await loadCurrentUser();
  await loadDomains();
  syncInsightsTabIndicator();
  const requestedView = readRequestedView();
  await activateView(requestedView, {
    historyMode: shouldCanonicalizeCurrentHash(requestedView) ? "replace" : "none"
  });
  setPortalStatus(`Portal ready for ${state.currentUser.displayName}.`, "success");
}

async function activateView(viewName, options = {}) {
  const { historyMode = "none" } = options;
  const nextView = viewName === "insights" ? "insights" : "workbench";
  const targetHash = getCanonicalHash(nextView);
  const viewChanged = state.activeView !== nextView;

  state.activeView = nextView;

  if (viewChanged) {
    renderActiveView();
  }

  if (historyMode !== "none" && window.location.hash !== targetHash) {
    const historyMethod = historyMode === "replace" ? "replaceState" : "pushState";
    history[historyMethod](null, "", targetHash);
  }

  if (state.activeView !== "insights") {
    closeDetails();
  }

  if (state.activeView === "insights") {
    await loadInsightsIfNeeded({
      resetSearchPage: !state.insightsLoaded || state.insightsDirty
    });
  }
}

function renderActiveView() {
  const insightsActive = state.activeView === "insights";

  elements.workbenchView.hidden = insightsActive;
  elements.insightsView.hidden = !insightsActive;

  for (const tabButton of elements.viewTabs) {
    const isActive = tabButton.dataset.viewTarget === state.activeView;
    tabButton.classList.toggle("is-active", isActive);
    tabButton.setAttribute("aria-selected", String(isActive));
  }
}

async function loadInsightsIfNeeded(options = {}) {
  const { resetSearchPage = false } = options;

  if (resetSearchPage && state.search.hasExecuted) {
    state.search.pageNumber = 1;
  }

  if (state.insightsLoaded && !state.insightsDirty) {
    return;
  }

  await refreshDashboard(false);

  if (state.search.hasExecuted) {
    await runSearch({ showSuccessMessage: false });
  } else {
    renderSearchIdle();
  }

  state.insightsLoaded = true;
  state.insightsDirty = false;
  syncInsightsTabIndicator();
}

function markInsightsDirty() {
  state.insightsDirty = true;
  syncInsightsTabIndicator();
}

function syncInsightsTabIndicator() {
  elements.insightsTabIndicator.hidden = !state.insightsDirty;
}

async function loadCurrentUser() {
  const user = await getJson("/api/auth/me");
  state.currentUser = user;

  elements.currentUserName.textContent = user.displayName;
  elements.currentUserEmail.textContent = user.email;
  elements.authModeBadge.hidden = !user.isBypassMode;
}

async function loadDomains(preferredDomainId) {
  const domains = await getJson("/api/domains");
  state.domains = domains;

  renderShortenerDomainOptions(preferredDomainId);
  renderAnalyticsDomainOptions(elements.searchDomain);
  renderAnalyticsDomainOptions(elements.dashboardDomain);
  renderDomainList();
  syncCreateAvailability();
}

function renderShortenerDomainOptions(preferredDomainId) {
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

function renderAnalyticsDomainOptions(selectElement) {
  const previousValue = selectElement.value;
  selectElement.innerHTML = "";

  const anyOption = document.createElement("option");
  anyOption.value = "";
  anyOption.textContent = "All domains";
  selectElement.append(anyOption);

  for (const domain of state.domains) {
    const option = document.createElement("option");
    option.value = domain.domain;
    option.textContent = domain.domain;
    selectElement.append(option);
  }

  if (state.domains.some((domain) => domain.domain === previousValue)) {
    selectElement.value = previousValue;
  } else {
    selectElement.value = "";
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

  const response = await apiFetch("/api/short-urls", {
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
  elements.createdBy.textContent = state.currentUser.displayName;
  elements.createdAt.textContent = formatDateTime(result.createdAtUtc);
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

  markInsightsDirty();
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

  const response = await apiFetch("/api/domains", {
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
  markInsightsDirty();
  showFeedback(elements.domainFeedback, "Domain added successfully.", "success");
}

async function saveDomain(id, domainValue) {
  hideFeedback(elements.domainFeedback);

  const response = await apiFetch(`/api/domains/${id}`, {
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
  markInsightsDirty();
  showFeedback(elements.domainFeedback, "Domain updated.", "success");
}

async function deleteDomain(id, domainName) {
  hideFeedback(elements.domainFeedback);

  const confirmed = window.confirm(`Delete '${domainName}' from the predefined domain list?`);
  if (!confirmed) {
    return;
  }

  const response = await apiFetch(`/api/domains/${id}`, {
    method: "DELETE"
  });

  if (!response.ok) {
    showFeedback(elements.domainFeedback, await readProblemMessage(response), "error");
    return;
  }

  await loadDomains();
  markInsightsDirty();
  showFeedback(elements.domainFeedback, "Domain removed from the active list.", "neutral");
}

async function handleGenerateQrSubmit(event) {
  event.preventDefault();
  hideFeedback(elements.qrFeedback);
  clearQrPreview();

  const response = await apiFetch("/api/qr-codes", {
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

async function handleSearchSubmit(event) {
  event.preventDefault();
  closeDetails();

  if (!hasSearchCriteria()) {
    state.search.hasExecuted = false;
    hideFeedback(elements.searchFeedback);
    renderSearchIdle("Enter a query or choose at least one filter before running search.");
    return;
  }

  state.search.pageNumber = 1;
  await runSearch({ showSuccessMessage: true });
}

async function changeSearchPage(delta) {
  const nextPage = state.search.pageNumber + delta;
  if (nextPage < 1 || (state.searchResponse.totalPages !== 0 && nextPage > state.searchResponse.totalPages)) {
    return;
  }

  closeDetails();
  state.search.pageNumber = nextPage;
  await runSearch({ showSuccessMessage: false });
  elements.searchPanel.scrollIntoView({ behavior: "smooth", block: "start" });
}

async function runSearch(options = {}) {
  const { showSuccessMessage = false } = options;
  hideFeedback(elements.searchFeedback);

  if (!hasSearchCriteria()) {
    state.search.hasExecuted = false;
    renderSearchIdle("Enter a query or choose at least one filter before running search.");
    return;
  }

  const response = await apiFetch(`/api/search/short-urls?${buildAnalyticsQuery({
    query: elements.searchQuery.value.trim(),
    domain: elements.searchDomain.value,
    from: elements.searchFrom.value,
    to: elements.searchTo.value,
    page: state.search.pageNumber,
    take: state.search.pageSize
  })}`);

  if (!response.ok) {
    showFeedback(elements.searchFeedback, await readProblemMessage(response), "error");
    return;
  }

  state.searchResponse = await response.json();
  state.search.pageNumber = state.searchResponse.pageNumber;
  state.search.hasExecuted = true;
  renderSearchResults();

  if (showSuccessMessage) {
    showFeedback(elements.searchFeedback, "Search results refreshed.", "success");
  }
}

function renderSearchIdle(message) {
  elements.searchResults.innerHTML = "";
  elements.searchIdle.hidden = false;
  elements.searchIdle.textContent = message ?? "Enter a query or choose at least one filter to search. Insights does not preload the full catalog.";
  elements.searchEmpty.hidden = true;
  elements.searchCount.textContent = "No search yet";
  elements.searchSummary.textContent = elements.searchIdle.textContent;
  elements.searchPageIndicator.textContent = "Page 0 of 0";
  elements.searchPreviousPage.disabled = true;
  elements.searchNextPage.disabled = true;
}

function renderSearchResults() {
  const { items, totalCount, pageNumber, pageSize, totalPages } = state.searchResponse;
  elements.searchResults.innerHTML = "";
  elements.searchIdle.hidden = true;

  const start = totalCount === 0 ? 0 : ((pageNumber - 1) * pageSize) + 1;
  const end = totalCount === 0 ? 0 : start + items.length - 1;

  elements.searchCount.textContent = totalCount === 0
    ? "0 results"
    : `${start}-${end} of ${totalCount}`;

  elements.searchSummary.textContent = totalCount === 0
    ? "No links matched the current filters."
    : `Showing ${start} to ${end} of ${totalCount} matches in pages of ${pageSize}.`;

  elements.searchPageIndicator.textContent = totalPages === 0
    ? "Page 0 of 0"
    : `Page ${pageNumber} of ${totalPages}`;

  elements.searchPreviousPage.disabled = pageNumber <= 1;
  elements.searchNextPage.disabled = totalPages === 0 || pageNumber >= totalPages;
  elements.searchEmpty.hidden = totalCount !== 0;

  for (const item of items) {
    const rowFragment = elements.searchRowTemplate.content.cloneNode(true);
    const shortUrlAnchor = rowFragment.querySelector("[data-testid='search-row-short-url']");
    const detailsButton = rowFragment.querySelector("[data-testid='search-row-details']");

    shortUrlAnchor.href = item.shortUrl;
    shortUrlAnchor.textContent = item.shortUrl;
    rowFragment.querySelector("[data-testid='search-row-code']").textContent = item.shortCode;
    rowFragment.querySelector("[data-testid='search-row-domain']").textContent = item.domain;
    rowFragment.querySelector("[data-testid='search-row-created-at']").textContent = formatDateTime(item.createdAtUtc);
    rowFragment.querySelector("[data-testid='search-row-created-by']").textContent = formatCreator(item.createdByDisplayName, item.createdByEmail);
    rowFragment.querySelector("[data-testid='search-row-clicks']").textContent = String(item.totalClicks);
    rowFragment.querySelector("[data-testid='search-row-unique-visitors']").textContent = String(item.uniqueVisitors);
    rowFragment.querySelector("[data-testid='search-row-last-visit']").textContent = item.lastVisitedAtUtc
      ? formatDateTime(item.lastVisitedAtUtc)
      : "No visits yet";
    rowFragment.querySelector("[data-testid='search-row-original-url']").textContent = item.url;
    detailsButton.addEventListener("click", async () => {
      await openDetails(item.id);
    });

    elements.searchResults.append(rowFragment);
  }
}

function resetSearch() {
  elements.searchForm.reset();
  hideFeedback(elements.searchFeedback);
  state.search.pageNumber = 1;
  state.search.hasExecuted = false;
  state.searchResponse = defaultSearchResponse();
  closeDetails();
  renderSearchIdle();
}

async function handleDashboardSubmit(event) {
  event.preventDefault();
  await refreshDashboard(true);
}

async function refreshDashboard(showSuccessMessage) {
  hideFeedback(elements.dashboardFeedback);

  const response = await apiFetch(`/api/dashboard?${buildAnalyticsQuery({
    domain: elements.dashboardDomain.value,
    from: elements.dashboardFrom.value,
    to: elements.dashboardTo.value
  })}`);

  if (!response.ok) {
    showFeedback(elements.dashboardFeedback, await readProblemMessage(response), "error");
    return;
  }

  state.dashboard = await response.json();
  renderDashboard();

  if (showSuccessMessage) {
    showFeedback(elements.dashboardFeedback, "Dashboard refreshed.", "success");
  }
}

function renderDashboard() {
  elements.dashboardTotalLinks.textContent = String(state.dashboard.totalLinksCreated);
  elements.dashboardTotalClicks.textContent = String(state.dashboard.totalClicks);
  elements.dashboardUniqueVisitors.textContent = String(state.dashboard.uniqueVisitors);
  elements.dashboardLastVisit.textContent = state.dashboard.lastVisitedAtUtc
    ? formatDateTime(state.dashboard.lastVisitedAtUtc)
    : "No visits yet";

  renderBreakdownList(
    elements.dashboardTopDomains,
    state.dashboard.topDomains,
    "No domain data in the current filter range.");
  renderBreakdownList(
    elements.dashboardTopCreators,
    state.dashboard.topCreators,
    "No creator data in the current filter range.");
}

function renderBreakdownList(listElement, items, emptyMessage) {
  listElement.innerHTML = "";

  if (items.length === 0) {
    const emptyItem = document.createElement("li");
    emptyItem.className = "breakdown-item breakdown-item-empty";
    emptyItem.textContent = emptyMessage;
    listElement.append(emptyItem);
    return;
  }

  for (const item of items) {
    const entry = document.createElement("li");
    entry.className = "breakdown-item";
    entry.innerHTML = `<span>${escapeHtml(item.label)}</span><strong>${item.count}</strong>`;
    listElement.append(entry);
  }
}

function resetDashboard() {
  elements.dashboardForm.reset();
  hideFeedback(elements.dashboardFeedback);
  refreshDashboard(false).catch((error) => {
    console.error(error);
    showFeedback(elements.dashboardFeedback, "Dashboard refresh failed.", "error");
  });
}

async function openDetails(shortUrlId) {
  state.details.currentLinkId = shortUrlId;
  showDetailsDialog();
  hideFeedback(elements.detailsFeedback);
  elements.detailsLoading.hidden = false;
  elements.detailsContent.hidden = true;
  elements.detailsVisits.innerHTML = "";
  elements.detailsVisitsEmpty.hidden = true;
  elements.detailsTitle.textContent = "Loading link details...";

  const response = await apiFetch(`/api/short-urls/${shortUrlId}/details`);
  if (!response.ok) {
    elements.detailsLoading.hidden = true;
    showFeedback(elements.detailsFeedback, await readProblemMessage(response), "error");
    return;
  }

  const details = await response.json();
  renderDetails(details);
}

function renderDetails(details) {
  elements.detailsLoading.hidden = true;
  elements.detailsContent.hidden = false;
  elements.detailsTitle.textContent = details.shortUrl;
  elements.detailsShortUrl.href = details.shortUrl;
  elements.detailsShortUrl.textContent = details.shortUrl;
  elements.detailsOriginalUrl.textContent = details.url;
  elements.detailsShortCode.textContent = details.shortCode;
  elements.detailsDomain.textContent = details.domain;
  elements.detailsCreatedAt.textContent = formatDateTime(details.createdAtUtc);
  elements.detailsCreatedBy.textContent = formatCreator(details.createdByDisplayName, details.createdByEmail);
  elements.detailsTotalClicks.textContent = String(details.totalClicks);
  elements.detailsUniqueVisitors.textContent = String(details.uniqueVisitors);
  elements.detailsLastVisit.textContent = details.lastVisitedAtUtc
    ? formatDateTime(details.lastVisitedAtUtc)
    : "No visits yet";
  elements.detailsVisits.innerHTML = "";
  elements.detailsVisitsEmpty.hidden = details.visits.length !== 0;

  for (const visit of details.visits) {
    const rowFragment = elements.visitRowTemplate.content.cloneNode(true);
    rowFragment.querySelector("[data-testid='details-visit-timestamp']").textContent = formatDateTime(visit.visitedAtUtc);
    rowFragment.querySelector("[data-testid='details-visit-device']").textContent = visit.deviceType ?? "Unknown device";
    rowFragment.querySelector("[data-testid='details-visit-browser']").textContent = formatBrowser(visit.browserName, visit.browserVersion);
    rowFragment.querySelector("[data-testid='details-visit-os']").textContent = visit.operatingSystem ?? "Unknown OS";
    rowFragment.querySelector("[data-testid='details-visit-ip']").textContent = visit.remoteIp ?? "Unavailable";
    rowFragment.querySelector("[data-testid='details-visit-language']").textContent = visit.acceptLanguage ?? "Unavailable";
    rowFragment.querySelector("[data-testid='details-visit-referrer']").textContent = formatReferrer(visit.referrerHost, visit.referrer);
    rowFragment.querySelector("[data-testid='details-visit-bot']").textContent = visit.isBot ? "Yes" : "No";
    rowFragment.querySelector("[data-testid='details-visit-user-agent']").textContent = visit.userAgent ?? "Unavailable";
    elements.detailsVisits.append(rowFragment);
  }
}

function showDetailsDialog() {
  if (typeof elements.detailsDialog.showModal === "function") {
    if (!elements.detailsDialog.open) {
      elements.detailsDialog.showModal();
    }

    return;
  }

  elements.detailsDialog.setAttribute("open", "open");
}

function closeDetails() {
  state.details.currentLinkId = null;
  hideFeedback(elements.detailsFeedback);
  elements.detailsLoading.hidden = true;
  elements.detailsContent.hidden = true;
  elements.detailsVisits.innerHTML = "";
  elements.detailsVisitsEmpty.hidden = true;

  if (typeof elements.detailsDialog.close === "function" && elements.detailsDialog.open) {
    elements.detailsDialog.close();
  } else {
    elements.detailsDialog.removeAttribute("open");
  }
}

function handleSignOut() {
  if (state.currentUser?.isBypassMode) {
    setPortalStatus("Testing authentication bypass is enabled, so sign-out is inactive in this environment.", "neutral");
    return;
  }

  const form = document.createElement("form");
  form.method = "post";
  form.action = "/sign-out";
  document.body.append(form);
  form.submit();
}

function buildAnalyticsQuery(values) {
  const params = new URLSearchParams();

  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined && value !== null && value !== "") {
      params.set(key, String(value));
    }
  }

  return params.toString();
}

function hasSearchCriteria() {
  return Boolean(
    elements.searchQuery.value.trim() ||
    elements.searchDomain.value ||
    elements.searchFrom.value ||
    elements.searchTo.value);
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

async function apiFetch(url, options = {}) {
  const method = (options.method ?? "GET").toUpperCase();
  const isMutating = method !== "GET" && method !== "HEAD" && method !== "OPTIONS";
  const headers = new Headers(options.headers ?? {});

  if (isMutating) {
    const token = readAntiforgeryToken();
    if (token) {
      headers.set("X-XSRF-TOKEN", token);
    }
  }

  const response = await fetch(url, {
    credentials: "same-origin",
    ...options,
    headers
  });

  if (response.status === 401) {
    window.location.assign(`/sign-in?returnUrl=${encodeURIComponent(window.location.pathname + window.location.hash)}`);
    throw new Error("Authentication required.");
  }

  return response;
}

function readAntiforgeryToken() {
  const match = document.cookie.match(/(?:^|;\s*)XSRF-TOKEN=([^;]+)/);
  return match ? decodeURIComponent(match[1]) : null;
}

async function getJson(url) {
  const response = await apiFetch(url, {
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

function formatDateTime(value) {
  return timestampFormatter.format(new Date(value));
}

function formatCreator(displayName, email) {
  return email ? `${displayName} (${email})` : displayName;
}

function formatBrowser(name, version) {
  if (!name) {
    return "Unknown browser";
  }

  return version ? `${name} ${version}` : name;
}

function formatReferrer(referrerHost, referrer) {
  if (referrerHost && referrer) {
    return `${referrerHost} - ${referrer}`;
  }

  return referrer ?? "Direct / unavailable";
}

function escapeHtml(value) {
  return value
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll("\"", "&quot;")
    .replaceAll("'", "&#39;");
}

function readRequestedView() {
  return hashToView[window.location.hash] ?? "workbench";
}

function shouldCanonicalizeCurrentHash(viewName) {
  if (!window.location.hash) {
    return true;
  }

  return window.location.hash !== getCanonicalHash(viewName);
}

function getCanonicalHash(viewName) {
  return viewName === "insights" ? "#insights" : "#workbench";
}

// Rway Hkyaal UI Interactions & Helpers

document.addEventListener("DOMContentLoaded", () => {
  // 0. Render Lucide thin-stroke icons
  const renderIcons = () => {
    if (window.lucide && typeof window.lucide.createIcons === "function") {
      window.lucide.createIcons({ attrs: { "stroke-width": "1.75" } });
    }
  };
  renderIcons();

  // 1. Sidebar Rail Toggle, Persistent Mini State & Mobile Drawer
  const railToggle = document.getElementById("railToggle");
  const rail = document.getElementById("rail");
  const mobileOverlay = document.getElementById("mobileOverlay");
  const RAIL_STORAGE_KEY = "rk_rail_mini";

  const syncRailAria = () => {
    if (!railToggle || !rail) return;
    const isExpanded = window.innerWidth <= 991
      ? rail.classList.contains("mobile-open")
      : !rail.classList.contains("is-mini");
    railToggle.setAttribute("aria-expanded", String(isExpanded));
  };

  const closeMobileRail = () => {
    if (rail) rail.classList.remove("mobile-open");
    if (mobileOverlay) mobileOverlay.classList.remove("is-open");
    syncRailAria();
  };

  if (railToggle && rail) {
    try {
      if (window.innerWidth > 991 && localStorage.getItem(RAIL_STORAGE_KEY) === "1") {
        rail.classList.add("is-mini");
      }
    } catch { /* ignore storage errors */ }
    syncRailAria();

    railToggle.addEventListener("click", () => {
      if (window.innerWidth <= 991) {
        const opening = !rail.classList.contains("mobile-open");
        rail.classList.toggle("mobile-open", opening);
        if (mobileOverlay) mobileOverlay.classList.toggle("is-open", opening);
      } else {
        const mini = rail.classList.toggle("is-mini");
        try { localStorage.setItem(RAIL_STORAGE_KEY, mini ? "1" : "0"); } catch { /* ignore */ }
      }
      syncRailAria();
    });

    if (mobileOverlay) {
      mobileOverlay.addEventListener("click", closeMobileRail);
    }

    document.addEventListener("click", (e) => {
      if (window.innerWidth <= 991 && rail.classList.contains("mobile-open")) {
        if (!rail.contains(e.target) && !railToggle.contains(e.target)) {
          closeMobileRail();
        }
      }
    });

    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && rail.classList.contains("mobile-open")) {
        closeMobileRail();
      }
    });
  }

  // Background appearance is fixed in CSS; discard old browser previews.
  try {
    ["rk_bg_dim", "rk_bg_blur", "rk_custom_bg", "rk_custom_logo"].forEach((key) => localStorage.removeItem(key));
  } catch { /* ignore storage errors */ }
  // 4. Global Tooltip System (Mouse & Keyboard Focus)
  const tooltip = document.getElementById("tooltip");
  window.showTip = (eOrEl, title, text) => {
    if (!tooltip) return;
    tooltip.textContent = "";
    const b = document.createElement("b");
    b.textContent = title;
    const span = document.createElement("span");
    span.textContent = text;
    tooltip.append(b, span);

    let x = 20;
    let y = 20;
    if (eOrEl && typeof eOrEl.clientX === "number") {
      x = eOrEl.clientX + 12;
      y = eOrEl.clientY - 20;
    } else if (eOrEl && typeof eOrEl.getBoundingClientRect === "function") {
      const rect = eOrEl.getBoundingClientRect();
      x = rect.left + rect.width / 2;
      y = rect.top - 36;
    }
    tooltip.style.left = Math.min(Math.max(10, x), window.innerWidth - 230) + "px";
    tooltip.style.top = Math.max(10, y) + "px";
    tooltip.classList.add("show");
  };

  window.hideTip = () => {
    if (tooltip) tooltip.classList.remove("show");
  };

  // 5. Segmented Cards/Table View Switcher (Shared helper)
  const bindSegmentedView = (cardsBtnId, tableBtnId, cardsId, tableId, storageKey, defaultView) => {
    const cardsBtn = document.getElementById(cardsBtnId);
    const tableBtn = document.getElementById(tableBtnId);
    const cardsEl = document.getElementById(cardsId);
    const tableEl = document.getElementById(tableId);
    const cardPager = document.getElementById("cardPager");
    if (!cardsBtn || !tableBtn || !cardsEl || !tableEl) return;

    const showCards = () => {
      cardsEl.style.display = "grid";
      tableEl.style.display = "none";
      if (cardPager) cardPager.style.display = "flex";
      cardsBtn.classList.add("active");
      tableBtn.classList.remove("active");
      try { localStorage.setItem(storageKey, "cards"); } catch { /* ignore */ }
    };

    const showTable = () => {
      cardsEl.style.display = "none";
      tableEl.style.display = "block";
      if (cardPager) cardPager.style.display = "none";
      tableBtn.classList.add("active");
      cardsBtn.classList.remove("active");
      try { localStorage.setItem(storageKey, "table"); } catch { /* ignore */ }
    };

    cardsBtn.addEventListener("click", showCards);
    tableBtn.addEventListener("click", showTable);

    try {
      const saved = localStorage.getItem(storageKey);
      if (saved === "cards" && defaultView !== "cards") showCards();
      else if (saved === "table" && defaultView !== "table") showTable();
    } catch { /* ignore */ }
  };

  bindSegmentedView("cardsBtn", "tableBtn", "projectCards", "projectTable", "rk_projects_view", "cards");
  bindSegmentedView("eventsCardsBtn", "eventsTableBtn", "eventsCards", "eventsTable", "rk_events_view", "table");
  bindSegmentedView("usersCardsBtn", "usersTableBtn", "usersCards", "usersTable", "rk_users_view", "table");
  bindSegmentedView("emailAccountsCardsBtn", "emailAccountsTableBtn", "emailAccountsCards", "emailAccountsTable", "rk_email_accounts_view", "table");

  // 6. Password / Secret Visibility Toggle
  document.querySelectorAll(".toggle-secret-btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      const targetId = btn.getAttribute("data-target");
      const input = targetId ? document.getElementById(targetId) : null;
      if (!input) return;
      const isPassword = input.type === "password";
      input.type = isPassword ? "text" : "password";
      btn.innerHTML = `<i data-lucide="${isPassword ? "eye-off" : "eye"}"></i>`;
      renderIcons();
    });
  });

  // 7. Copy Button Helper
  document.querySelectorAll(".copy-pill, .copy-btn").forEach((pill) => {
    pill.addEventListener("click", async () => {
      const text = pill.dataset.copy || pill.innerText.trim();
      try {
        await navigator.clipboard.writeText(text);
        const originalHtml = pill.innerHTML;
        pill.innerHTML = '<i data-lucide="check" class="text-valid"></i> <span>Copied</span>';
        renderIcons();
        setTimeout(() => {
          pill.innerHTML = originalHtml;
          renderIcons();
        }, 1800);
      } catch (err) {
        console.error("Copy failed", err);
      }
    });
  });

  // 8. Escape parent stacking contexts (backdrop-filter / z-index) so modals sit above .modal-backdrop
  const hoistModalToBody = (modal) => {
    if (modal && modal.parentElement !== document.body) {
      document.body.appendChild(modal);
    }
  };
  document.querySelectorAll(".modal").forEach(hoistModalToBody);
  document.addEventListener("show.bs.modal", (e) => hoistModalToBody(e.target));
});

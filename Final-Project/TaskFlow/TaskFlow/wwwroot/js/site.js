// TaskFlow shared UI behaviour: toasts, theme/settings, sidebar, delete-confirmation modals.

// Shared toast helper used by forms, the Kanban board and delete confirmations.
window.showToast = function (type, message) {
    const container = document.getElementById("appToasts");
    if (!container || typeof bootstrap === "undefined") return;

    const isSuccess = type === "success";
    const toast = document.createElement("div");
    toast.className = "toast app-toast";
    toast.setAttribute("role", "alert");
    toast.setAttribute("aria-live", "assertive");
    toast.setAttribute("aria-atomic", "true");

    const header = document.createElement("div");
    header.className = "toast-header";

    const icon = document.createElement("i");
    icon.className = isSuccess
        ? "bi bi-check-circle-fill text-success me-2"
        : "bi bi-exclamation-circle-fill text-danger me-2";

    const title = document.createElement("strong");
    title.className = "me-auto";
    title.textContent = isSuccess ? "Success" : "Error";

    const close = document.createElement("button");
    close.type = "button";
    close.className = "btn-close";
    close.setAttribute("data-bs-dismiss", "toast");
    close.setAttribute("aria-label", "Close");

    const body = document.createElement("div");
    body.className = "toast-body";
    body.textContent = message;

    header.append(icon, title, close);
    toast.append(header, body);
    container.appendChild(toast);

    toast.addEventListener("hidden.bs.toast", function () { toast.remove(); });
    bootstrap.Toast.getOrCreateInstance(toast, { delay: 4000 }).show();
};

(function () {
    const THEME_KEY = "taskflow-theme";
    const COMPACT_KEY = "taskflow-compact";

    function readSetting(key, fallback) {
        try {
            const value = window.localStorage.getItem(key);
            return value === null ? fallback : value;
        } catch (e) {
            return fallback;
        }
    }

    function writeSetting(key, value) {
        try {
            window.localStorage.setItem(key, value);
        } catch (e) { /* storage unavailable: the setting just won't persist */ }
    }

    const themeSelect = document.getElementById("themeSelect");
    const themeToggle = document.getElementById("themeToggle");
    const themeIcon = document.getElementById("themeIcon");
    const compactToggle = document.getElementById("compactToggle");

    // Current theme state lives here so it also works on pages without the settings UI (login/register).
    let theme = readSetting(THEME_KEY, "dark") === "light" ? "light" : "dark";
    let compact = readSetting(COMPACT_KEY, "false") === "true";

    function applySettings() {
        const isLight = theme === "light";

        document.body.classList.toggle("light-mode", isLight);
        document.body.classList.toggle("compact-mode", compact);

        if (themeSelect) themeSelect.value = theme;
        if (compactToggle) compactToggle.checked = compact;
        if (themeIcon) themeIcon.className = isLight ? "bi bi-sun" : "bi bi-moon-stars";
        if (themeToggle) {
            themeToggle.setAttribute("aria-label", isLight ? "Switch to dark theme" : "Switch to light theme");
        }

        document.dispatchEvent(new CustomEvent("themechange", { detail: { light: isLight } }));
    }

    function persistSettings() {
        writeSetting(THEME_KEY, theme);
        writeSetting(COMPACT_KEY, String(compact));
    }

    // The script is loaded at the end of <body>, so the theme can be applied immediately (no flash).
    applySettings();

    document.addEventListener("DOMContentLoaded", function () {
        // Theme toggle + settings modal
        themeToggle?.addEventListener("click", function () {
            theme = theme === "light" ? "dark" : "light";
            persistSettings();
            applySettings();
        });

        document.getElementById("saveSettings")?.addEventListener("click", function () {
            theme = themeSelect && themeSelect.value === "light" ? "light" : "dark";
            compact = !!(compactToggle && compactToggle.checked);
            persistSettings();
            applySettings();

            const modalElement = document.getElementById("settingsModal");
            if (modalElement) bootstrap.Modal.getOrCreateInstance(modalElement).hide();
        });

        // Account menu entries
        document.getElementById("viewAccount")?.addEventListener("click", function () {
            const modalElement = document.getElementById("accountModal");
            if (modalElement) bootstrap.Modal.getOrCreateInstance(modalElement).show();
        });

        document.getElementById("accountSettings")?.addEventListener("click", function () {
            const modalElement = document.getElementById("settingsModal");
            if (modalElement) bootstrap.Modal.getOrCreateInstance(modalElement).show();
        });

        // Server-side messages (TempData) are rendered as toasts
        document.querySelectorAll("#appToasts .toast").forEach(function (element) {
            bootstrap.Toast.getOrCreateInstance(element, { delay: 4000 }).show();
        });

        // Sidebar (mobile)
        const sidebar = document.querySelector(".sidebar");
        const toggleButton = document.getElementById("sidebarToggle");
        const overlay = document.getElementById("sidebarOverlay");

        function openSidebar() {
            sidebar?.classList.add("show");
            overlay?.classList.add("show");
            toggleButton?.setAttribute("aria-expanded", "true");
        }

        function closeSidebar() {
            sidebar?.classList.remove("show");
            overlay?.classList.remove("show");
            toggleButton?.setAttribute("aria-expanded", "false");
        }

        toggleButton?.addEventListener("click", function () {
            if (sidebar?.classList.contains("show")) {
                closeSidebar();
            } else {
                openSidebar();
            }
        });

        overlay?.addEventListener("click", closeSidebar);

        document.addEventListener("keydown", function (event) {
            if (event.key === "Escape") closeSidebar();
        });

        window.addEventListener("resize", function () {
            if (window.innerWidth > 767) closeSidebar();
        });

        // Delete confirmation modals: the trigger button carries data-id and data-name.
        document.querySelectorAll(".delete-modal").forEach(function (modal) {
            modal.addEventListener("show.bs.modal", function (event) {
                const trigger = event.relatedTarget;
                if (!trigger) return;

                const idInput = modal.querySelector('input[name="id"]');
                const nameLabel = modal.querySelector(".delete-name");
                if (idInput) idInput.value = trigger.getAttribute("data-id") || "";
                if (nameLabel) nameLabel.textContent = trigger.getAttribute("data-name") || "";
            });
        });
    });
})();

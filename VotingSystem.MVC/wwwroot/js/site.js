// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

document.addEventListener("DOMContentLoaded", () => {
    const controls = document.querySelectorAll("[data-catalog-view]");
    if (controls.length) {
        const selectView = (view) => {
            controls.forEach((button) => {
                const active = button.dataset.catalogView === view;
                button.setAttribute("aria-pressed", String(active));
                document.getElementById(button.getAttribute("aria-controls")).hidden = !active;
            });
        };
        controls.forEach((button) => button.addEventListener("click", () => {
            selectView(button.dataset.catalogView);
            try { localStorage.setItem("pjvs-catalog-view", button.dataset.catalogView); } catch { /* Storage may be unavailable. */ }
        }));
        try {
            if (localStorage.getItem("pjvs-catalog-view") === "table") selectView("table");
        } catch { /* Default to cards. */ }
    }
    document.querySelectorAll("[data-request-data-modal]").forEach((element) => {
        const modal = bootstrap.Modal.getOrCreateInstance(element, {
            backdrop: "static",
            keyboard: false
        });

        modal.show();
    });

    document.querySelectorAll("[data-photo-input]").forEach((input) => {
        const previewId = input.getAttribute("data-photo-preview");
        const wrapId = input.getAttribute("data-photo-preview-wrap");
        const previewImg = previewId ? document.getElementById(previewId) : null;
        const previewWrap = wrapId ? document.getElementById(wrapId) : previewImg;
        if (!previewImg) return;

        let activeObjectUrl = null;
        input.addEventListener("change", () => {
            if (activeObjectUrl) {
                URL.revokeObjectURL(activeObjectUrl);
                activeObjectUrl = null;
            }

            const file = input.files && input.files[0];
            if (file) {
                activeObjectUrl = URL.createObjectURL(file);
                previewImg.src = activeObjectUrl;
                if (previewWrap) previewWrap.hidden = false;
                return;
            }

            const fallbackSrc = previewImg.getAttribute("data-existing-src") || "";
            if (fallbackSrc) {
                previewImg.src = fallbackSrc;
                if (previewWrap) previewWrap.hidden = false;
            } else {
                previewImg.removeAttribute("src");
                if (previewWrap) previewWrap.hidden = true;
            }
        });
    });
});

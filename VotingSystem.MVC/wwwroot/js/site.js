// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

document.addEventListener("DOMContentLoaded", function () {
    const controls = document.querySelectorAll("[data-catalog-view]");
    if (controls.length) {
        const selectView = function (view) {
            for (const button of controls) {
                const active = button.dataset.catalogView === view;
                button.setAttribute("aria-pressed", String(active));
                const panelId = button.getAttribute("aria-controls");
                const panel = document.getElementById(panelId);
                if (panel) {
                    panel.hidden = !active;
                }
            }
        };

        for (const button of controls) {
            button.addEventListener("click", function () {
                selectView(button.dataset.catalogView);
                try {
                    localStorage.setItem("pjvs-catalog-view", button.dataset.catalogView);
                } catch {
                    // Storage may be unavailable.
                }
            });
        }

        try {
            if (localStorage.getItem("pjvs-catalog-view") === "table") {
                selectView("table");
            }
        } catch {
            // Default to cards.
        }
    }

    const requestModals = document.querySelectorAll("[data-request-data-modal]");
    for (const element of requestModals) {
        const modal = bootstrap.Modal.getOrCreateInstance(element, {
            backdrop: "static",
            keyboard: false
        });

        modal.show();
    }

    const photoInputs = document.querySelectorAll("[data-photo-input]");
    for (const input of photoInputs) {
        const previewId = input.getAttribute("data-photo-preview");
        const wrapId = input.getAttribute("data-photo-preview-wrap");
        const previewImg = previewId
            ? document.getElementById(previewId)
            : null;
        const previewWrap = wrapId
            ? document.getElementById(wrapId)
            : previewImg;
        if (!previewImg) {
            continue;
        }

        let activeObjectUrl = null;
        input.addEventListener("change", function () {
            if (activeObjectUrl) {
                URL.revokeObjectURL(activeObjectUrl);
                activeObjectUrl = null;
            }

            const file = input.files && input.files[0];
            if (file) {
                activeObjectUrl = URL.createObjectURL(file);
                previewImg.src = activeObjectUrl;
                if (previewWrap) {
                    previewWrap.hidden = false;
                }

                return;
            }

            const fallbackSrc = previewImg.getAttribute("data-existing-src") || "";
            if (fallbackSrc) {
                previewImg.src = fallbackSrc;
                if (previewWrap) {
                    previewWrap.hidden = false;
                }
            } else {
                previewImg.removeAttribute("src");
                if (previewWrap) {
                    previewWrap.hidden = true;
                }
            }
        });
    }
});

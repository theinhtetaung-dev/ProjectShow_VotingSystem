window.NotificationService = (function () {
    const displayed = new Set();
    const titles = {
        success: "Success",
        error: "Something went wrong",
        warning: "Please check",
        info: "Information"
    };

    const show = function (options) {
        if (typeof Swal === "undefined") {
            console.error("SweetAlert2 is unavailable.", options);
            return Promise.resolve({ isConfirmed: false });
        }

        const notification = {
            icon: options.icon || "info",
            title: options.title || titles[options.icon] || titles.info,
            text: options.message || "",
            confirmButtonColor: "#2196F3",
            ...options
        };
        delete notification.message;

        const key = `${notification.icon}|${notification.title}|${notification.text}`;
        if (options.dedupe !== false &&
            displayed.has(key)) {
            return Promise.resolve({ isDismissed: true });
        }

        if (options.dedupe !== false) {
            displayed.add(key);
        }

        delete notification.dedupe;

        if (notification.toast) {
            Object.assign(notification, {
                position: "top-end",
                showConfirmButton: false,
                timer: notification.timer || 3500,
                timerProgressBar: true
            });
        }

        return Swal.fire(notification);
    };

    const requestConfirmation = function (message, options = {}) {
        return show({
            icon: "warning",
            title: options.title || "Are you sure?",
            message,
            showCancelButton: true,
            confirmButtonText: options.confirmButtonText || "Yes, continue",
            cancelButtonText: options.cancelButtonText || "Cancel",
            confirmButtonColor: options.confirmButtonColor || "#C2526B",
            focusCancel: true,
            allowOutsideClick: false,
            dedupe: false
        });
    };

    const fromApiError = function (apiError) {
        if (!apiError) {
            return show({
                icon: "error",
                message: "The request could not be completed. Please try again."
            });
        }

        if (apiError.name === "TypeError") {
            return show({
                icon: "error",
                title: "Network error",
                message: "The server could not be reached. Check your connection and try again."
            });
        }

        const validation = apiError.errors
            ? Object.values(apiError.errors).flat().join("\n")
            : null;
        return show({
            icon: "error",
            title: validation ? "Please check your input" : titles.error,
            message: validation ||
                apiError.message ||
                apiError.title ||
                "The server could not complete the request."
        });
    };

    return {
        show,
        success: function (message, title = titles.success) {
            return show({
                icon: "success",
                title,
                message,
                toast: true
            });
        },
        error: function (message, title = titles.error) {
            return show({
                icon: "error",
                title,
                message
            });
        },
        warning: function (message, title = titles.warning) {
            return show({
                icon: "warning",
                title,
                message
            });
        },
        info: function (message, title = titles.info) {
            return show({
                icon: "info",
                title,
                message
            });
        },
        requestConfirmation,
        fromApiError
    };
})();

document.addEventListener("DOMContentLoaded", function () {
    const notifications = [];
    const notificationData = document.getElementById("page-notifications");
    if (notificationData) {
        try {
            notifications.push(...JSON.parse(notificationData.textContent));
        } catch (error) {
            console.error("Unable to read page notifications.", error);
        }
    }

    const notificationElements = document.querySelectorAll("[data-swal-notification]");
    for (const element of notificationElements) {
        notifications.push({
            icon: element.dataset.swalIcon || "info",
            title: element.dataset.swalTitle,
            message: element.dataset.swalMessage,
            toast: element.dataset.swalToast === "true"
        });
    }

    const showPageNotifications = async function (items) {
        for (const notification of items) {
            await NotificationService.show(notification);
        }
    };
    showPageNotifications(notifications);

    document.addEventListener("submit", async function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const needsConfirmation = form.matches("[data-confirm-message]") &&
            form.dataset.confirmed !== "true";
        if (needsConfirmation) {
            event.preventDefault();
            const result = await NotificationService.requestConfirmation(
                form.dataset.confirmMessage,
                {
                    title: form.dataset.confirmTitle,
                    confirmButtonText: form.dataset.confirmButtonText,
                    confirmButtonColor: form.dataset.confirmColor
                });
            if (result.isConfirmed) {
                form.dataset.confirmed = "true";
                form.requestSubmit(event.submitter || undefined);
            }

            return;
        }

        if (form.matches("[data-loading-submit]")) {
            const hasJqueryValidation = typeof window.$ !== "undefined" &&
                typeof window.$.fn?.valid === "function";
            const isValid = hasJqueryValidation
                ? window.$(form).valid()
                : form.checkValidity();
            if (!isValid) {
                return;
            }

            const submitButton = event.submitter instanceof HTMLButtonElement
                ? event.submitter
                : form.querySelector("[data-submit-button]");
            const loadingText = form.dataset.loadingSubmit;

            window.setTimeout(function () {
                if (submitButton) {
                    submitButton.disabled = true;
                    submitButton.setAttribute("aria-busy", "true");
                    const icon = document.createElement("span");
                    icon.className = "btn-spinner";
                    icon.setAttribute("aria-hidden", "true");
                    submitButton.replaceChildren(icon);
                    if (loadingText) {
                        const label = document.createElement("span");
                        label.textContent = loadingText;
                        submitButton.append(" ", label);
                    }
                }
            }, 0);
        }
    });

    document.addEventListener("invalid", function (event) {
        const form = event.target.form;
        if (!form ||
            form.dataset.validationNotificationShown === "true") {
            return;
        }

        form.dataset.validationNotificationShown = "true";
        NotificationService.warning(
            "Complete all required fields and correct any invalid values before continuing.",
            "Please check your input");
        window.setTimeout(function () {
            delete form.dataset.validationNotificationShown;
        }, 500);
    }, true);
});

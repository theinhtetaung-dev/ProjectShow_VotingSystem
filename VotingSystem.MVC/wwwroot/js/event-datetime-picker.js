// Custom Rway Hkyaal Event Date & Half-Hour Time Picker + Live Schedule Validation
(() => {
    const MONTHS = [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    ];
    const SHORT_MONTHS = [
        "Jan", "Feb", "Mar", "Apr", "May", "Jun",
        "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
    ];
    const WEEKDAYS = ["Su", "Mo", "Tu", "We", "Th", "Fr", "Sa"];

    const pad2 = (n) => String(n).padStart(2, "0");

    const parseIso = (value) => {
        if (!value) return null;
        const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value.trim());
        if (!match) return null;
        const year = Number(match[1]);
        const month = Number(match[2]) - 1;
        const day = Number(match[3]);
        const hour = Number(match[4]);
        const minute = Number(match[5]);
        const dt = new Date(year, month, day, hour, minute, 0, 0);
        return Number.isNaN(dt.getTime()) ? null : dt;
    };

    const toIso = (dt) =>
        `${dt.getFullYear()}-${pad2(dt.getMonth() + 1)}-${pad2(dt.getDate())}T${pad2(dt.getHours())}:${pad2(dt.getMinutes())}`;

    const formatDisplay = (dt) => {
        const hour24 = dt.getHours();
        const period = hour24 >= 12 ? "PM" : "AM";
        const hour12 = hour24 % 12 === 0 ? 12 : hour24 % 12;
        return `${pad2(dt.getDate())} ${SHORT_MONTHS[dt.getMonth()]} ${dt.getFullYear()} · ${pad2(hour12)}:${pad2(dt.getMinutes())} ${period}`;
    };

    const formatTimeSlot = (minutesOfDay) => {
        const hour24 = Math.floor(minutesOfDay / 60);
        const minute = minutesOfDay % 60;
        const period = hour24 >= 12 ? "PM" : "AM";
        const hour12 = hour24 % 12 === 0 ? 12 : hour24 % 12;
        return `${pad2(hour12)}:${pad2(minute)} ${period}`;
    };

    const startOfDay = (dt) => new Date(dt.getFullYear(), dt.getMonth(), dt.getDate(), 0, 0, 0, 0);
    const sameDay = (a, b) =>
        a.getFullYear() === b.getFullYear() &&
        a.getMonth() === b.getMonth() &&
        a.getDate() === b.getDate();

    const TIME_SLOTS = Array.from({ length: 48 }, (_, i) => i * 30);

    document.addEventListener("DOMContentLoaded", () => {
        const form = document.querySelector("[data-event-form]");
        if (!form) return;

        const pickers = new Map();
        form.querySelectorAll("[data-dt-picker]").forEach((el) => {
            const field = el.dataset.field;
            pickers.set(field, {
                field,
                root: el,
                label: el.dataset.label || field,
                required: el.dataset.required === "true",
                placeholder: el.dataset.placeholder || "Select date & time",
                input: el.querySelector("[data-dt-value]"),
                trigger: el.querySelector("[data-dt-trigger]"),
                display: el.querySelector("[data-dt-display]"),
                clearBtn: el.querySelector("[data-dt-clear]"),
                errorEl: el.querySelector("[data-dt-error]")
            });
        });

        if (pickers.size === 0) return;

        const getValue = (field) => parseIso(pickers.get(field)?.input.value);

        const setValue = (field, dt) => {
            const picker = pickers.get(field);
            if (!picker) return;
            picker.input.value = dt ? toIso(dt) : "";
            picker.display.textContent = dt ? formatDisplay(dt) : picker.placeholder;
            picker.display.classList.toggle("is-placeholder", !dt);
            if (picker.clearBtn) {
                picker.clearBtn.hidden = !dt;
            }
        };

        const getConstraints = (field) => {
            const eventStart = getValue("StartDate");
            const eventEnd = getValue("EndDate");
            const votingStart = getValue("VotingStartAt");
            const resultStart = getValue("ResultShowStartAt");

            switch (field) {
                case "EndDate":
                    return { min: eventStart, minExclusive: true, max: null, maxExclusive: false };
                case "VotingStartAt":
                    return { min: eventStart, minExclusive: false, max: eventEnd, maxExclusive: false };
                case "VotingEndAt": {
                    const min = votingStart && eventStart
                        ? (votingStart > eventStart ? votingStart : eventStart)
                        : (votingStart || eventStart);
                    const minExclusive = Boolean(votingStart && min.getTime() === votingStart.getTime());
                    return { min, minExclusive, max: eventEnd, maxExclusive: false };
                }
                case "ResultShowEndAt":
                    return { min: resultStart, minExclusive: true, max: null, maxExclusive: false };
                default:
                    return { min: null, minExclusive: false, max: null, maxExclusive: false };
            }
        };

        const isMomentAllowed = (field, candidate) => {
            const { min, minExclusive, max, maxExclusive } = getConstraints(field);
            if (min) {
                if (minExclusive ? candidate <= min : candidate < min) return false;
            }
            if (max) {
                if (maxExclusive ? candidate >= max : candidate > max) return false;
            }
            return true;
        };

        const isDayAllowed = (field, dayDate) => {
            const dayEnd = new Date(dayDate.getFullYear(), dayDate.getMonth(), dayDate.getDate(), 23, 30, 0, 0);
            const dayStart = startOfDay(dayDate);
            const { min, minExclusive, max, maxExclusive } = getConstraints(field);
            if (min) {
                if (minExclusive ? dayEnd <= min : dayEnd < min) return false;
            }
            if (max) {
                if (maxExclusive ? dayStart >= max : dayStart > max) return false;
            }
            return true;
        };

        const firstAllowedSlotForDay = (field, dayDate, preferredMinutes) => {
            if (typeof preferredMinutes === "number") {
                const preferred = new Date(
                    dayDate.getFullYear(),
                    dayDate.getMonth(),
                    dayDate.getDate(),
                    Math.floor(preferredMinutes / 60),
                    preferredMinutes % 60,
                    0,
                    0);
                if (isMomentAllowed(field, preferred)) return preferred;
            }
            for (const slot of TIME_SLOTS) {
                const dt = new Date(
                    dayDate.getFullYear(),
                    dayDate.getMonth(),
                    dayDate.getDate(),
                    Math.floor(slot / 60),
                    slot % 60,
                    0,
                    0);
                if (isMomentAllowed(field, dt)) return dt;
            }
            return null;
        };

        const validateAll = () => {
            const errors = new Map();
            const setError = (field, msg) => {
                if (!errors.has(field)) errors.set(field, msg);
            };

            const start = getValue("StartDate");
            const end = getValue("EndDate");
            const votingStart = getValue("VotingStartAt");
            const votingEnd = getValue("VotingEndAt");
            const resultStart = getValue("ResultShowStartAt");
            const resultEnd = getValue("ResultShowEndAt");

            for (const [field, picker] of pickers) {
                const val = getValue(field);
                if (picker.required && !val) {
                    setError(field, `${picker.label} is required.`);
                } else if (val && val.getMinutes() !== 0 && val.getMinutes() !== 30) {
                    setError(field, `${picker.label} time must be on the hour or half-hour (:00 or :30).`);
                }
            }

            if (start && end && end <= start) {
                setError("EndDate", "Event end must be later than event start.");
            }
            if (votingStart && votingEnd && votingEnd <= votingStart) {
                setError("VotingEndAt", "Voting end must be later than voting start.");
            }
            if (start && votingStart && votingStart < start) {
                setError("VotingStartAt", "Voting start cannot be earlier than event start.");
            }
            if (end && votingEnd && votingEnd > end) {
                setError("VotingEndAt", "Voting end cannot be later than event end.");
            }
            if (Boolean(resultStart) !== Boolean(resultEnd)) {
                setError(
                    resultStart ? "ResultShowEndAt" : "ResultShowStartAt",
                    "Both results show dates are required when either one is entered.");
            } else if (resultStart && resultEnd && resultEnd <= resultStart) {
                setError("ResultShowEndAt", "Results show end must be later than results show start.");
            }

            for (const [field, picker] of pickers) {
                const message = errors.get(field) || "";
                picker.errorEl.textContent = message;
                picker.trigger.classList.toggle("is-invalid", Boolean(message));
            }

            return errors;
        };

        // Shared Floating Popover
        const popover = document.createElement("div");
        popover.className = "rk-dt-popover";
        popover.setAttribute("role", "dialog");
        popover.setAttribute("aria-modal", "false");
        popover.hidden = true;
        popover.innerHTML = `
            <div class="rk-dt-pop-head">
                <div>
                    <div class="rk-dt-pop-label" data-pop-label></div>
                    <div class="rk-dt-pop-preview" data-pop-preview></div>
                </div>
                <button type="button" class="rk-dt-icon-btn" data-pop-close aria-label="Close picker">
                    <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18"/><path d="m6 6 12 12"/></svg>
                </button>
            </div>
            <div class="rk-dt-pop-body">
                <div class="rk-dt-cal">
                    <div class="rk-dt-cal-nav">
                        <button type="button" class="rk-dt-icon-btn" data-cal-prev aria-label="Previous month">
                            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m15 18-6-6 6-6"/></svg>
                        </button>
                        <strong class="rk-dt-cal-title" data-cal-title></strong>
                        <button type="button" class="rk-dt-icon-btn" data-cal-next aria-label="Next month">
                            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m9 18 6-6-6-6"/></svg>
                        </button>
                    </div>
                    <div class="rk-dt-weekdays">
                        ${WEEKDAYS.map((w) => `<span>${w}</span>`).join("")}
                    </div>
                    <div class="rk-dt-days" data-cal-days></div>
                </div>
                <div class="rk-dt-times-col">
                    <div class="rk-dt-times-head">Time (:00 / :30)</div>
                    <div class="rk-dt-times nice-scroll" data-time-list></div>
                </div>
            </div>
            <div class="rk-dt-pop-foot">
                <button type="button" class="btn btn-ghost btn-sm" data-pop-today>Today</button>
                <div class="d-flex gap-2">
                    <button type="button" class="btn btn-ghost btn-sm" data-pop-clear hidden>Clear</button>
                    <button type="button" class="btn btn-primary btn-sm" data-pop-done>Done</button>
                </div>
            </div>
        `;
        document.body.appendChild(popover);

        const popLabel = popover.querySelector("[data-pop-label]");
        const popPreview = popover.querySelector("[data-pop-preview]");
        const calTitle = popover.querySelector("[data-cal-title]");
        const calDays = popover.querySelector("[data-cal-days]");
        const timeList = popover.querySelector("[data-time-list]");
        const popClear = popover.querySelector("[data-pop-clear]");

        let activeField = null;
        let viewYear = new Date().getFullYear();
        let viewMonth = new Date().getMonth();

        const positionPopover = () => {
            if (!activeField) return;
            const trigger = pickers.get(activeField)?.trigger;
            if (!trigger) return;

            const rect = trigger.getBoundingClientRect();
            const popRect = popover.getBoundingClientRect();
            const gap = 8;
            const vw = window.innerWidth;
            const vh = window.innerHeight;

            let top = rect.bottom + gap;
            if (top + popRect.height > vh - 12 && rect.top - gap - popRect.height > 12) {
                top = rect.top - gap - popRect.height;
            }
            top = Math.max(12, Math.min(top, vh - popRect.height - 12));

            let left = rect.left;
            if (left + popRect.width > vw - 12) {
                left = vw - popRect.width - 12;
            }
            left = Math.max(12, left);

            popover.style.top = `${top}px`;
            popover.style.left = `${left}px`;
        };

        const renderPopover = () => {
            if (!activeField) return;
            const picker = pickers.get(activeField);
            const selected = getValue(activeField);
            const today = new Date();

            popLabel.textContent = picker.label;
            popPreview.textContent = selected ? formatDisplay(selected) : "Pick a date & time";
            popClear.hidden = picker.required || !selected;
            calTitle.textContent = `${MONTHS[viewMonth]} ${viewYear}`;

            // Render 6-week calendar grid
            const firstOfMonth = new Date(viewYear, viewMonth, 1);
            const startOffset = firstOfMonth.getDay();
            const gridStart = new Date(viewYear, viewMonth, 1 - startOffset);

            calDays.innerHTML = "";
            for (let i = 0; i < 42; i++) {
                const dayDate = new Date(gridStart.getFullYear(), gridStart.getMonth(), gridStart.getDate() + i);
                const btn = document.createElement("button");
                btn.type = "button";
                btn.className = "rk-dt-day";
                btn.textContent = String(dayDate.getDate());
                if (dayDate.getMonth() !== viewMonth) btn.classList.add("is-outside");
                if (sameDay(dayDate, today)) btn.classList.add("is-today");
                if (selected && sameDay(dayDate, selected)) btn.classList.add("is-selected");

                const allowed = isDayAllowed(activeField, dayDate);
                btn.disabled = !allowed;
                btn.dataset.isoDay = `${dayDate.getFullYear()}-${pad2(dayDate.getMonth() + 1)}-${pad2(dayDate.getDate())}`;
                calDays.appendChild(btn);
            }

            // Render 48 half-hour time slots
            const fallbackDate = getConstraints(activeField).min || today;
            const referenceDay = selected ? startOfDay(selected) : startOfDay(fallbackDate);
            const selectedMinutes = selected ? selected.getHours() * 60 + selected.getMinutes() : -1;

            timeList.innerHTML = "";
            let selectedBtn = null;
            for (const slot of TIME_SLOTS) {
                const btn = document.createElement("button");
                btn.type = "button";
                btn.className = "rk-dt-time-btn";
                btn.textContent = formatTimeSlot(slot);
                btn.dataset.minutes = String(slot);

                const slotDate = new Date(
                    referenceDay.getFullYear(),
                    referenceDay.getMonth(),
                    referenceDay.getDate(),
                    Math.floor(slot / 60),
                    slot % 60,
                    0,
                    0);
                const allowed = isMomentAllowed(activeField, slotDate);
                btn.disabled = !allowed;

                if (slot === selectedMinutes) {
                    btn.classList.add("is-selected");
                    selectedBtn = btn;
                }
                timeList.appendChild(btn);
            }

            if (selectedBtn) {
                requestAnimationFrame(() => {
                    selectedBtn.scrollIntoView({ block: "center", behavior: "instant" });
                });
            }
        };

        const openPicker = (field) => {
            if (activeField === field && !popover.hidden) {
                closePicker();
                return;
            }
            if (activeField) {
                pickers.get(activeField)?.trigger.classList.remove("is-open");
                pickers.get(activeField)?.trigger.setAttribute("aria-expanded", "false");
            }

            activeField = field;
            const picker = pickers.get(field);
            const constraints = getConstraints(field);
            let current = getValue(field) || constraints.min || new Date();
            if (constraints.min && current < constraints.min) {
                current = constraints.min;
            }
            viewYear = current.getFullYear();
            viewMonth = current.getMonth();

            picker.trigger.classList.add("is-open");
            picker.trigger.setAttribute("aria-expanded", "true");
            popover.hidden = false;
            renderPopover();
            positionPopover();
        };

        const closePicker = () => {
            if (!activeField) return;
            const picker = pickers.get(activeField);
            picker?.trigger.classList.remove("is-open");
            picker?.trigger.setAttribute("aria-expanded", "false");
            activeField = null;
            popover.hidden = true;
        };

        // Trigger & Clear button listeners
        for (const [field, picker] of pickers) {
            picker.trigger.addEventListener("click", () => openPicker(field));
            if (picker.clearBtn) {
                picker.clearBtn.addEventListener("click", (e) => {
                    e.stopPropagation();
                    setValue(field, null);
                    validateAll();
                    if (activeField === field) renderPopover();
                });
            }
        }

        // Popover interactions
        popover.querySelector("[data-pop-close]").addEventListener("click", closePicker);
        popover.querySelector("[data-pop-done]").addEventListener("click", closePicker);

        popover.querySelector("[data-cal-prev]").addEventListener("click", () => {
            viewMonth--;
            if (viewMonth < 0) {
                viewMonth = 11;
                viewYear--;
            }
            renderPopover();
        });

        popover.querySelector("[data-cal-next]").addEventListener("click", () => {
            viewMonth++;
            if (viewMonth > 11) {
                viewMonth = 0;
                viewYear++;
            }
            renderPopover();
        });

        popover.querySelector("[data-pop-today]").addEventListener("click", () => {
            if (!activeField) return;
            const today = new Date();
            viewYear = today.getFullYear();
            viewMonth = today.getMonth();
            const existing = getValue(activeField);
            const preferredMinutes = existing ? existing.getHours() * 60 + existing.getMinutes() : 9 * 60;
            const nextDt = firstAllowedSlotForDay(activeField, today, preferredMinutes);
            if (nextDt) {
                setValue(activeField, nextDt);
                validateAll();
            }
            renderPopover();
        });

        popClear.addEventListener("click", () => {
            if (!activeField) return;
            setValue(activeField, null);
            validateAll();
            closePicker();
        });

        calDays.addEventListener("click", (e) => {
            const btn = e.target.closest(".rk-dt-day");
            if (!btn || btn.disabled || !activeField) return;
            const [y, m, d] = btn.dataset.isoDay.split("-").map(Number);
            const chosenDay = new Date(y, m - 1, d);
            viewYear = chosenDay.getFullYear();
            viewMonth = chosenDay.getMonth();

            const existing = getValue(activeField);
            const defaultMins = activeField.toLowerCase().includes("end") ? 17 * 60 : 9 * 60;
            const preferredMinutes = existing ? existing.getHours() * 60 + existing.getMinutes() : defaultMins;
            const nextDt = firstAllowedSlotForDay(activeField, chosenDay, preferredMinutes);
            if (nextDt) {
                setValue(activeField, nextDt);
                validateAll();
                renderPopover();
            }
        });

        timeList.addEventListener("click", (e) => {
            const btn = e.target.closest(".rk-dt-time-btn");
            if (!btn || btn.disabled || !activeField) return;
            const minutes = Number(btn.dataset.minutes);
            const current = getValue(activeField) || getConstraints(activeField).min || new Date();
            const nextDt = new Date(
                current.getFullYear(),
                current.getMonth(),
                current.getDate(),
                Math.floor(minutes / 60),
                minutes % 60,
                0,
                0);
            if (!isMomentAllowed(activeField, nextDt)) return;

            setValue(activeField, nextDt);
            validateAll();
            renderPopover();
        });

        document.addEventListener("click", (e) => {
            if (popover.hidden || !activeField) return;
            const picker = pickers.get(activeField);
            if (!popover.contains(e.target) && !picker.root.contains(e.target)) {
                closePicker();
            }
        });

        document.addEventListener("keydown", (e) => {
            if (e.key === "Escape" && !popover.hidden) {
                closePicker();
            }
        });

        window.addEventListener("resize", () => {
            if (!popover.hidden) positionPopover();
        });

        form.addEventListener("submit", (e) => {
            closePicker();
            const errors = validateAll();
            if (errors.size > 0) {
                e.preventDefault();
                e.stopPropagation();
                const firstField = errors.keys().next().value;
                const firstTrigger = pickers.get(firstField)?.trigger;
                if (firstTrigger) {
                    firstTrigger.scrollIntoView({ behavior: "smooth", block: "center" });
                    firstTrigger.focus();
                }
            }
        });
    });
})();

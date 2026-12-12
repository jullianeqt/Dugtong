// Blood request form: progressive enhancement over ONE normal form post.
// Without this script every section is visible and the form works as is. With it, the sections become
// steps (Patient -> Hospital -> Units -> Review), each step is checked before moving on, and the review
// step shows a summary. The server still validates everything.
(function () {
    "use strict";

    function init() {
        var form = document.querySelector("form[data-request-form]");
        if (!form) {
            return;
        }

        var steps = Array.prototype.slice.call(form.querySelectorAll("[data-step]"));
        var nav = form.querySelector("[data-step-nav]");
        var countEl = form.querySelector("[data-step-count]");
        var labelEl = form.querySelector("[data-step-label]");
        var bar = form.querySelector("[data-step-bar]");
        var backBtn = form.querySelector("[data-step-back]");
        var nextBtn = form.querySelector("[data-step-next]");
        var submitBtn = form.querySelector("[data-step-submit]");
        var last = steps.length - 1;
        var current = 0;
        var $ = window.jQuery;

        setupCompatibilityHint(form);
        setupUnitButtons(form);

        if (steps.length < 2 || !nav || !backBtn || !nextBtn || !submitBtn) {
            return;
        }

        form.classList.add("is-stepped");
        nav.hidden = false;
        steps[last].hidden = false;   // the review step only exists with JavaScript
        nextBtn.hidden = false;

        // Fields in hidden steps must still be validated on submit (jQuery Validate skips :hidden by default).
        if ($ && $(form).data("validator")) {
            $(form).data("validator").settings.ignore = "[type=hidden]";
            $(form).on("invalid-form.validate", function (e, validator) {
                var first = validator.errorList && validator.errorList[0];
                if (first) {
                    show(stepOf(first.element), false);
                    first.element.focus();
                }
            });
        }

        function stepOf(el) {
            for (var i = 0; i < steps.length; i++) {
                if (steps[i].contains(el)) {
                    return i;
                }
            }
            return 0;
        }

        function stepIsValid(i) {
            if (i === 1 && form.elements.BloodBankId && !form.elements.BloodBankId.value) {
                var bankMessage = form.querySelector('[data-valmsg-for="BloodBankId"]');
                if (bankMessage) bankMessage.textContent = "Choose a blood bank from the available options.";
                var hospitalField = form.elements.Hospital;
                if (hospitalField) hospitalField.focus();
                return false;
            }
            if (!$ || !$.fn.valid || !$(form).data("validator")) {
                return true;
            }
            var ok = true;
            var seen = {};
            $(steps[i]).find("input, select, textarea").filter("[name]").not("[type=hidden]").each(function () {
                if (seen[this.name]) {
                    return;
                }
                seen[this.name] = true;
                if (!$(this).valid()) {
                    ok = false;
                }
            });
            return ok;
        }

        function show(i, moveFocus) {
            current = Math.max(0, Math.min(i, last));
            steps.forEach(function (s, k) {
                s.classList.toggle("is-active", k === current);
            });
            countEl.textContent = "Step " + (current + 1) + " of " + steps.length;
            labelEl.textContent = steps[current].getAttribute("data-step-title") || "";
            bar.style.width = ((current + 1) / steps.length) * 100 + "%";
            bar.parentElement.setAttribute("aria-valuenow", String(current + 1));
            backBtn.hidden = current === 0;
            nextBtn.hidden = current === last;
            submitBtn.hidden = current !== last;
            if (current === last) {
                fillReview(form);
            }
            if (moveFocus) {
                var heading = steps[current].querySelector(".req-step-title");
                if (heading) {
                    heading.focus();
                }
                nav.scrollIntoView({ block: "start", behavior: "smooth" });
            }
            // Maps measure their container; tell them it may have just become visible.
            window.dispatchEvent(new Event("resize"));
        }

        nextBtn.addEventListener("click", function () {
            if (stepIsValid(current)) {
                show(current + 1, true);
            } else {
                var bad = steps[current].querySelector(".input-validation-error");
                if (bad) {
                    bad.focus();
                }
            }
        });
        backBtn.addEventListener("click", function () {
            show(current - 1, true);
        });
        form.addEventListener("click", function (e) {
            var go = e.target.closest("[data-goto-step]");
            if (go) {
                show(parseInt(go.getAttribute("data-goto-step"), 10) || 0, true);
            }
        });

        // Pressing Enter in a text field moves to the next step instead of posting early.
        form.addEventListener("keydown", function (e) {
            if (e.key !== "Enter" || current === last) {
                return;
            }
            var t = e.target;
            if (t.tagName === "INPUT" && t.type !== "button" && t.type !== "submit") {
                e.preventDefault();
                nextBtn.click();
            }
        });

        // Start on the first step with a server-side error, if any.
        var firstError = form.querySelector(".input-validation-error, .field-validation-error");
        show(firstError ? stepOf(firstError) : 0, false);
    }

    function textOf(form, name) {
        var el = form.elements[name];
        if (!el) {
            return "";
        }
        if (el instanceof RadioNodeList || (el.length && el.tagName !== "SELECT")) {
            var checked = form.querySelector("input[name='" + name + "']:checked");
            if (!checked) {
                return "";
            }
            var label = form.querySelector("label[for='" + checked.id + "']");
            var title = label && label.querySelector(".req-choice-title");
            return ((title || label) ? (title || label).textContent : checked.value).trim();
        }
        if (el.tagName === "SELECT") {
            return el.value ? el.options[el.selectedIndex].text.trim() : "";
        }
        return (el.value || "").trim();
    }

    function fillReview(form) {
        var citySelect = document.getElementById("City");
        var city = citySelect && citySelect.selectedIndex > 0
            ? citySelect.options[citySelect.selectedIndex].text.trim()
            : "";
        var hospital = textOf(form, "Hospital");
        var lat = form.elements.Latitude && form.elements.Latitude.value;
        var units = textOf(form, "UnitsNeeded");
        var deadline = form.elements.Deadline && form.elements.Deadline.value;
        var values = {
            PatientInitials: textOf(form, "PatientInitials"),
            BloodType: textOf(form, "BloodType"),
            Hospital: hospital + (city ? ", " + city : ""),
            Location: lat ? "Pinned on the map" : "City center (approx.)",
            UnitsNeeded: units ? units + (units === "1" ? " unit" : " units") : "",
            Urgency: textOf(form, "Urgency"),
            Deadline: deadline ? formatDeadline(deadline) + " (PH time)" : "",
        };
        Array.prototype.forEach.call(form.querySelectorAll("[data-review]"), function (dd) {
            var v = values[dd.getAttribute("data-review")];
            dd.textContent = v || "Not set";
            dd.classList.toggle("is-missing", !v);
        });
    }

    function formatDeadline(value) {
        // "2026-12-12T14:30" -> "Dec 12, 2026 2:30 PM" without time-zone conversion (the value is PH time).
        var m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value);
        if (!m) {
            return value;
        }
        var months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
        var h = parseInt(m[4], 10);
        var ampm = h >= 12 ? "PM" : "AM";
        var h12 = h % 12 === 0 ? 12 : h % 12;
        return months[parseInt(m[2], 10) - 1] + " " + parseInt(m[3], 10) + ", " + m[1] + " " + h12 + ":" + m[5] + " " + ampm;
    }

    // Shows which donor blood types can give to the chosen patient type (from the server's compatibility table).
    function setupCompatibilityHint(form) {
        var box = form.querySelector("[data-compat]");
        var list = form.querySelector("[data-compat-list]");
        if (!box || !list) {
            return;
        }
        var table;
        try {
            table = JSON.parse(box.getAttribute("data-compat"));
        } catch (e) {
            return;
        }
        function update() {
            var checked = form.querySelector("input[name='BloodType']:checked");
            var types = checked ? table[checked.value] : null;
            list.textContent = "";
            if (!types) {
                box.hidden = true;
                return;
            }
            types.forEach(function (t) {
                var span = document.createElement("span");
                span.className = "type-badge type-badge-sm";
                span.textContent = t;
                list.appendChild(span);
            });
            box.hidden = false;
        }
        form.addEventListener("change", function (e) {
            if (e.target.name === "BloodType") {
                update();
            }
        });
        update();
    }

    function setupUnitButtons(form) {
        var input = form.elements.UnitsNeeded;
        if (!input) {
            return;
        }
        Array.prototype.forEach.call(form.querySelectorAll("[data-units-step]"), function (btn) {
            btn.hidden = false;
            btn.addEventListener("click", function () {
                var min = parseInt(input.min, 10) || 1;
                var max = parseInt(input.max, 10) || 10;
                var v = (parseInt(input.value, 10) || min) + parseInt(btn.getAttribute("data-units-step"), 10);
                input.value = String(Math.max(min, Math.min(max, v)));
                input.dispatchEvent(new Event("change", { bubbles: true }));
            });
        });
    }

    if (window.jQuery) {
        window.jQuery(init);   // after jQuery Validate Unobtrusive has parsed the form
    } else if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();

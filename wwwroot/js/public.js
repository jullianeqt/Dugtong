// Progressive enhancements for the public and account pages. Every feature works without this file:
// the server renders a usable version first, and this script only upgrades it in place.
// Nothing here stores, sends, or tracks anything.
(function () {
    "use strict";

    function ready(fn) {
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", fn);
        } else {
            fn();
        }
    }

    // ----- "Who can donate?" explorer -----
    // The compatibility data comes from the server (IBloodCompatibilityService) in data-compat.
    function initCompatExplorer(root) {
        var data;
        try {
            data = JSON.parse(root.getAttribute("data-compat"));
        } catch (e) {
            return; // keep the plain links
        }

        function chip(text, give) {
            var li = document.createElement("li");
            var span = document.createElement("span");
            span.className = give ? "type-chip" : "type-badge type-badge-sm";
            span.textContent = text;
            li.appendChild(span);
            return li;
        }

        function show(type) {
            var entry = data[type];
            if (!entry) {
                return;
            }
            root.querySelectorAll("[data-compat-label]").forEach(function (el) { el.textContent = entry.label; });
            root.querySelectorAll("[data-compat-list]").forEach(function (list) {
                var key = list.getAttribute("data-compat-list");
                list.replaceChildren.apply(list, (entry[key] || []).map(function (t) { return chip(t, key === "givesTo"); }));
            });
            root.querySelectorAll(".type-pick").forEach(function (a) {
                if (a.getAttribute("data-type") === type) {
                    a.setAttribute("aria-current", "true");
                } else {
                    a.removeAttribute("aria-current");
                }
            });
        }

        root.addEventListener("click", function (e) {
            var link = e.target.closest(".type-pick");
            if (!link || !root.contains(link)) {
                return;
            }
            e.preventDefault();
            show(link.getAttribute("data-type"));
        });
    }

    // ----- Help Center search: filters the FAQ accordion as you type -----
    function initFaqSearch(input) {
        var target = document.querySelector(input.getAttribute("data-faq-search"));
        var empty = document.querySelector(input.getAttribute("data-faq-empty"));
        var term = document.querySelector("[data-faq-term]");
        var clear = document.querySelector("[data-faq-clear]");
        var status = document.querySelector("[data-faq-status]");
        if (!target) {
            return;
        }
        var items = Array.prototype.slice.call(target.querySelectorAll("[data-faq-item]"));

        function apply() {
            var q = input.value.trim().toLowerCase();
            var shown = 0;
            items.forEach(function (item) {
                var match = !q || item.getAttribute("data-faq-text").indexOf(q) !== -1;
                item.hidden = !match;
                if (match) {
                    shown++;
                }
            });
            if (empty) {
                empty.hidden = shown !== 0;
            }
            if (term) {
                term.textContent = input.value.trim();
            }
            if (status) {
                status.textContent = q ? shown + (shown === 1 ? " answer" : " answers") + " found" : "";
            }
        }

        input.addEventListener("input", apply);
        if (clear) {
            clear.addEventListener("click", function () {
                input.value = "";
                apply();
                input.focus();
            });
        }
    }

    // ----- Myth or fact flip cards -----
    function initMyths(root) {
        root.classList.add("js-myths");
        root.querySelectorAll(".myth").forEach(function (card) {
            var btn = card.querySelector("[data-myth-toggle]");
            var front = card.querySelector(".myth-front");
            var back = card.querySelector(".myth-back");
            if (!btn || !front || !back) {
                return;
            }
            function set(flipped) {
                card.classList.toggle("is-flipped", flipped);
                btn.setAttribute("aria-pressed", flipped ? "true" : "false");
                btn.textContent = flipped ? btn.getAttribute("data-label-back") : btn.getAttribute("data-label-front");
                front.setAttribute("aria-hidden", flipped ? "true" : "false");
                back.setAttribute("aria-hidden", flipped ? "false" : "true");
            }
            btn.hidden = false;
            set(false);
            btn.addEventListener("click", function () {
                set(btn.getAttribute("aria-pressed") !== "true");
            });
        });
    }

    // ----- Show / hide password -----
    function initPasswordToggle(btn) {
        var input = document.getElementById(btn.getAttribute("aria-controls"));
        if (!input) {
            return;
        }
        btn.hidden = false;
        btn.addEventListener("click", function () {
            var show = input.type === "password";
            input.type = show ? "text" : "password";
            btn.setAttribute("aria-pressed", show ? "true" : "false");
            btn.textContent = show ? "Hide" : "Show";
        });
    }

    // ----- Eligibility guide: computed in the browser, nothing is sent or saved -----
    function initEligibility(form) {
        form.classList.add("js-elig");
        var button = form.querySelector("[data-elig-check]");
        var result = document.querySelector(form.getAttribute("data-elig-result"));
        var reset = document.querySelector("[data-elig-reset]");
        var groups = Array.prototype.slice.call(form.querySelectorAll("fieldset[data-elig-q]"));
        if (!button || !result) {
            return;
        }
        button.hidden = false;
        form.addEventListener("submit", function (e) { e.preventDefault(); });

        function render() {
            var missing = groups.filter(function (g) { return !g.querySelector("input:checked"); });
            var ready = result.querySelector("[data-elig-ready]");
            var wait = result.querySelector("[data-elig-wait]");
            var incomplete = result.querySelector("[data-elig-incomplete]");
            var reasons = result.querySelector("[data-elig-reasons]");
            ready.hidden = wait.hidden = incomplete.hidden = true;
            result.className = "elig-result";
            result.hidden = false;

            if (missing.length) {
                incomplete.hidden = false;
                var first = missing[0].querySelector("input");
                if (first) {
                    first.focus();
                }
                return;
            }

            var notes = groups.map(function (g) { return g.querySelector("input:checked").getAttribute("data-reason"); })
                .filter(function (r) { return r; });
            if (notes.length === 0) {
                ready.hidden = false;
                result.classList.add("is-ready");
            } else {
                reasons.replaceChildren.apply(reasons, notes.map(function (n) {
                    var li = document.createElement("li");
                    li.textContent = n;
                    return li;
                }));
                wait.hidden = false;
                result.classList.add("is-wait");
            }
            result.focus();
        }

        button.addEventListener("click", render);
        if (reset) {
            reset.addEventListener("click", function () {
                form.reset();
                result.hidden = true;
                var first = form.querySelector("input");
                if (first) {
                    first.focus();
                }
            });
        }
    }

    ready(function () {
        document.querySelectorAll("[data-compat]").forEach(initCompatExplorer);
        document.querySelectorAll("[data-faq-search]").forEach(initFaqSearch);
        document.querySelectorAll("[data-myths]").forEach(initMyths);
        document.querySelectorAll("[data-pw-toggle]").forEach(initPasswordToggle);
        document.querySelectorAll("[data-elig]").forEach(initEligibility);
    });
})();

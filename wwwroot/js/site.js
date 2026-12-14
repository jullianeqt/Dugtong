// Site-wide UI behaviour. Purely visual: nothing here changes data or tracks the user.

// Scroll-reveal: cards and tables fade up as they enter the view, one after another.
// Skipped for "reduce motion" and for browsers without IntersectionObserver.
(function () {
    var reduceMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reduceMotion || !("IntersectionObserver" in window)) {
        return;
    }

    document.documentElement.classList.add("js-anim");

    function init() {
        var targets = document.querySelectorAll("main .card:not(.auth-panel), main .table-responsive, main .list-group");
        if (!targets.length) {
            return;
        }

        // threshold 0: reveal as soon as any part enters the view. A ratio threshold never fires for an
        // element taller than the viewport divided by that ratio (e.g. a long admin table), leaving it hidden.
        var observer = new IntersectionObserver(function (entries) {
            var shown = 0;
            entries.forEach(function (entry) {
                if (!entry.isIntersecting) {
                    return;
                }
                var el = entry.target;
                // Stagger items that appear together.
                el.style.transitionDelay = Math.min(shown, 5) * 80 + "ms";
                el.classList.add("is-visible");
                shown++;
                observer.unobserve(el);
                // Drop the delay afterwards so hover effects stay snappy.
                setTimeout(function () { el.style.transitionDelay = ""; }, 1200);
            });
        }, { threshold: 0, rootMargin: "0px 0px -40px 0px" });

        targets.forEach(function (el) {
            el.classList.add("reveal");
            observer.observe(el);
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();

// Loading state: a submit button with data-loading-text shows that text and is disabled once its
// form passes client-side validation, so a slow request can't be submitted twice.
(function () {
    document.addEventListener("submit", function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement) || e.defaultPrevented) {
            return;
        }
        if (window.jQuery && jQuery(form).valid && !jQuery(form).valid()) {
            return;
        }
        var btn = e.submitter || form.querySelector("[type=submit][data-loading-text]");
        if (!btn || !btn.hasAttribute("data-loading-text")) {
            return;
        }
        btn.setAttribute("aria-busy", "true");
        btn.textContent = btn.getAttribute("data-loading-text");
        // Disable after the submit has captured the button's name/value.
        setTimeout(function () { btn.disabled = true; }, 0);
    });
})();

// Light / dark theme toggle. The inline script in _Layout sets the theme before paint;
// this wires the button and saves the choice. Light is the default until dark is saved.
(function () {
    var root = document.documentElement;
    var KEY = "dug-theme";
    var meta = document.querySelector('meta[name="theme-color"]');

    function apply(theme) {
        root.setAttribute("data-theme", theme);
        root.setAttribute("data-bs-theme", theme);
        if (meta) {
            meta.setAttribute("content", theme === "dark" ? "#0a1a2a" : "#122b40");
        }
        document.querySelectorAll("[data-theme-toggle]").forEach(function (btn) {
            btn.setAttribute("aria-pressed", theme === "dark" ? "true" : "false");
        });
        document.dispatchEvent(new CustomEvent("dug:theme", { detail: { theme: theme } }));
    }

    function init() {
        apply(root.getAttribute("data-theme") === "dark" ? "dark" : "light");

        document.querySelectorAll("[data-theme-toggle]").forEach(function (btn) {
            btn.addEventListener("click", function () {
                var next = root.getAttribute("data-theme") === "dark" ? "light" : "dark";
                try { localStorage.setItem(KEY, next); } catch (e) { }
                apply(next);
            });
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();

// Keep the floating navigation compact after leaving the top of the page.
(function () {
    var header = document.querySelector(".site-header");
    if (!header) {
        return;
    }
    var pending = false;
    function update() {
        if (window.scrollY > 32) {
            header.classList.add("is-condensed");
        } else if (window.scrollY < 8) {
            header.classList.remove("is-condensed");
        }
        pending = false;
    }
    window.addEventListener("scroll", function () {
        if (!pending) {
            pending = true;
            window.requestAnimationFrame(update);
        }
    }, { passive: true });
    update();
})();

// Native details keeps emergency numbers available even without JavaScript.
(function () {
    var drop = document.querySelector("details.emergency-drop");
    if (!drop) {
        return;
    }
    var summary = drop.querySelector("summary");
    var firstLink = drop.querySelector(".emergency-drop-panel a");
    var pointerDownInside = false;
    var modifierKeys = ["Shift", "Control", "Alt", "AltGraph", "Meta", "CapsLock", "NumLock", "ScrollLock", "Fn", "FnLock", "Hyper", "Super", "Symbol", "SymbolLock", "OS"];
    drop.addEventListener("toggle", function () {
        if (drop.open && drop.contains(document.activeElement)) {
            requestAnimationFrame(function () {
                if (drop.open && drop.contains(document.activeElement)) {
                    firstLink.focus({ preventScroll: true });
                }
            });
        }
    });
    document.addEventListener("keydown", function (event) {
        if (modifierKeys.indexOf(event.key) !== -1) return;
        var fromPointerDown = pointerDownInside;
        pointerDownInside = false;
        if (event.key === "Escape" && drop.open && (drop.contains(document.activeElement) || (fromPointerDown && document.activeElement === document.body)) && !event.defaultPrevented) {
            drop.open = false;
            summary.focus({ preventScroll: true });
        }
    });
    document.addEventListener("pointerdown", function (event) {
        pointerDownInside = drop.contains(event.target);
    }, true);
    drop.addEventListener("focusout", function () {
        var fromPointerDown = pointerDownInside;
        requestAnimationFrame(function () {
            if (!fromPointerDown && drop.open && !drop.contains(document.activeElement)) {
                drop.open = false;
            }
        });
    });
    document.addEventListener("click", function (event) {
        if (drop.open && !drop.contains(event.target)) {
            drop.open = false;
        }
    });
})();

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
        var targets = document.querySelectorAll("main .card, main .table-responsive, main .list-group");
        if (!targets.length) {
            return;
        }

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
        }, { threshold: 0.12, rootMargin: "0px 0px -40px 0px" });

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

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

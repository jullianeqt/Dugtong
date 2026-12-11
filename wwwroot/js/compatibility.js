// Blood types page: highlight the picked type's row and column in the full chart.
(function () {
    "use strict";
    var grid = document.querySelector(".compat-page .compat-grid");
    var tool = document.getElementById("compat-explorer");
    if (!grid || !tool) return;
    tool.addEventListener("click", function (e) {
        var link = e.target.closest(".type-pick");
        if (!link) return;
        var type = link.getAttribute("data-type");
        grid.querySelectorAll(".is-selected").forEach(function (el) { el.classList.remove("is-selected"); });
        grid.querySelectorAll('[data-row="' + type + '"], [data-col="' + type + '"]').forEach(function (el) { el.classList.add("is-selected"); });
    });
})();

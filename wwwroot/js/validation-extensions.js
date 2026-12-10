// Client-side validation fixes and form UX. Loaded after jquery.validate.unobtrusive.
(function ($) {
    if (!$ || !$.validator) {
        return;
    }

    // [Range(typeof(bool), "true", "true")] on a checkbox renders data-val-range-min/max="True".
    // jQuery Validate turns those limits into numbers (NaN), so a ticked "I agree" box always
    // failed and the form never submitted. For checkboxes, a bool range of true..true simply
    // means "must be ticked", so read the original attributes and check that.
    function isMustBeTicked(element) {
        return element.type === "checkbox" &&
            String(element.getAttribute("data-val-range-min")).toLowerCase() === "true" &&
            String(element.getAttribute("data-val-range-max")).toLowerCase() === "true";
    }

    var originalRange = $.validator.methods.range;
    $.validator.methods.range = function (value, element, param) {
        if (isMustBeTicked(element)) {
            return element.checked;
        }
        return originalRange.call(this, value, element, param);
    };

    // Unobtrusive validation never marks checkboxes "required", so an unticked box was skipped
    // on the client (the server still rejected it). Make "must be ticked" boxes required too.
    $(function () {
        $("input[type=checkbox][data-val-range-min]").each(function () {
            if (isMustBeTicked(this) && $(this.form).data("validator")) {
                $(this).rules("add", {
                    required: true,
                    messages: { required: this.getAttribute("data-val-range") }
                });
            }
        });
    });

    // When a submit is blocked, bring the first invalid field into view and focus it,
    // so a long form (like Register) never looks like "the button does nothing".
    $(function () {
        $("form").each(function () {
            var validator = $(this).data("validator");
            if (!validator) {
                return;
            }
            validator.settings.focusInvalid = false;
            $(this).on("invalid-form.validate", function (event, v) {
                var first = v.errorList.length ? v.errorList[0].element : null;
                if (!first) {
                    return;
                }
                var reduce = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
                first.scrollIntoView({ behavior: reduce ? "auto" : "smooth", block: "center" });
                setTimeout(function () { first.focus({ preventScroll: true }); }, reduce ? 0 : 300);
            });
        });
    });
})(window.jQuery);

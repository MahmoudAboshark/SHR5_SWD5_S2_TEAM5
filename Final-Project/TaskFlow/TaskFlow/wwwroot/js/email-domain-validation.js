// Client-side rule for [AllowedEmailDomains].
// The error shows until the e-mail ends with a full allowed domain
// (gmail.com, yahoo.com, outlook.com, icloud.com) and disappears only then.
(function () {
    "use strict";

    function register($) {
        $.validator.addMethod("alloweddomains", function (value, element, domains) {
            if (this.optional(element)) {
                return true; // empty is handled by the "required" rule
            }

            var email = $.trim(value);
            var at = email.indexOf("@");

            if (at <= 0 || at !== email.lastIndexOf("@") || at === email.length - 1 || /\s/.test(email)) {
                return false;
            }

            var domain = email.substring(at + 1).toLowerCase();
            return domains.indexOf(domain) !== -1;
        });

        $.validator.unobtrusive.adapters.add("alloweddomains", ["domains"], function (options) {
            options.rules["alloweddomains"] = options.params.domains.toLowerCase().split(",");
            options.messages["alloweddomains"] = options.message;
        });
    }

    function init() {
        var $ = window.jQuery;
        if (!$ || !$.validator || !$.validator.unobtrusive) {
            return; // validation scripts are not on this page
        }

        register($);

        // Re-parse the forms so the new rule is picked up even if parsing already ran
        $("form").each(function () {
            $(this).removeData("validator").removeData("unobtrusiveValidation");
        });
        $.validator.unobtrusive.parse(document);
    }

    // Runs after every script on the page has loaded, so the file can sit anywhere
    if (document.readyState === "complete") {
        init();
    } else {
        window.addEventListener("load", init);
    }
})();
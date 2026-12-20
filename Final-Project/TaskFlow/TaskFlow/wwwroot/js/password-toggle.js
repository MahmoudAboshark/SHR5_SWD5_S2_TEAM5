// Adds a show/hide (eye) button to every <input type="password"> on the page.
// Works for Login, Register, "confirm password", reset password, account modal, etc.
// No per-view changes needed, just include this file once.
(function () {
    "use strict";

    var EYE =
        '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" ' +
        'stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/><circle cx="12" cy="12" r="3"/></svg>';

    var EYE_OFF =
        '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" ' +
        'stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94"/>' +
        '<path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19"/>' +
        '<path d="M14.12 14.12a3 3 0 1 1-4.24-4.24"/><line x1="1" y1="1" x2="23" y2="23"/></svg>';

    function isArabic() {
        return (document.documentElement.lang || "").toLowerCase().indexOf("ar") === 0;
    }

    function label(visible) {
        if (isArabic()) {
            return visible ? "\u0625\u062E\u0641\u0627\u0621 \u0643\u0644\u0645\u0629 \u0627\u0644\u0645\u0631\u0648\u0631"
                : "\u0625\u0638\u0647\u0627\u0631 \u0643\u0644\u0645\u0629 \u0627\u0644\u0645\u0631\u0648\u0631";
        }
        return visible ? "Hide password" : "Show password";
    }

    function injectStyles() {
        if (document.getElementById("pw-toggle-styles")) return;
        var style = document.createElement("style");
        style.id = "pw-toggle-styles";
        style.textContent =
            // The wrapper hugs the input only (label and validation text stay outside),
            // so the button can be pinned with pure CSS and never needs measuring.
            ".pw-toggle-wrap{position:relative;display:block;}" +
            ".pw-toggle-wrap>input{padding-inline-end:2.75rem;}" +
            ".pw-toggle-btn{position:absolute;top:50%;transform:translateY(-50%);" +
            "display:inline-flex;align-items:center;justify-content:center;" +
            "width:2rem;height:2rem;padding:0;border:0;background:transparent;" +
            "color:inherit;opacity:.65;cursor:pointer;z-index:5;inset-inline-end:.5rem;}" +
            ".pw-toggle-btn:hover,.pw-toggle-btn:focus-visible{opacity:1;}" +
            ".pw-toggle-btn:focus-visible{outline:2px solid #0d6efd;outline-offset:1px;border-radius:.25rem;}";
        document.head.appendChild(style);
    }

    function enhance(input) {
        if (input.dataset.pwToggle === "1") return;
        input.dataset.pwToggle = "1";

        var btn = document.createElement("button");
        btn.type = "button";
        btn.className = "pw-toggle-btn";
        btn.innerHTML = EYE;
        btn.setAttribute("aria-label", label(false));
        btn.setAttribute("aria-pressed", "false");
        btn.title = label(false);

        btn.addEventListener("click", function () {
            var show = input.type === "password";
            input.type = show ? "text" : "password";
            btn.innerHTML = show ? EYE_OFF : EYE;
            btn.setAttribute("aria-label", label(show));
            btn.setAttribute("aria-pressed", show ? "true" : "false");
            btn.title = label(show);
            input.focus();
        });

        // Never submit the form with the password visible
        if (input.form) {
            input.form.addEventListener("submit", function () {
                if (input.type !== "password") {
                    input.type = "password";
                }
            });
        }

        // Wrap input + button in a container that hugs the input only.
        // Pure CSS placement (top:50% + translateY) cannot drift when fonts load
        // or when a hidden modal's layout settles after shown.bs.modal.
        var wrap = document.createElement("span");
        wrap.className = "pw-toggle-wrap";
        input.parentNode.insertBefore(wrap, input);
        wrap.appendChild(input);
        wrap.appendChild(btn);
    }

    function init() {
        injectStyles();
        var inputs = document.querySelectorAll('input[type="password"]');
        for (var i = 0; i < inputs.length; i++) {
            enhance(inputs[i]);
        }
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();

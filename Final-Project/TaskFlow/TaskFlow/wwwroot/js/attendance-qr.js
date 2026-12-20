// Renders the check-in QR code for an attendance session.
// The QR data is the absolute check-in URL (with the session token) rendered by the server.
// Library: qrcode-generator 1.4.4 by Kazuhiko Arase (MIT), vendored at ~/lib/qrcode/qrcode.js
(function () {
    "use strict";

    var target = document.getElementById("attendanceQr");
    if (!target) return;

    var text = target.getAttribute("data-qr-text");
    if (!text || typeof qrcode !== "function") return;

    try {
        // 0 = pick the smallest version that fits the URL, 'M' = medium error correction
        var qr = qrcode(0, "M");
        qr.addData(text);
        qr.make();
        target.innerHTML = qr.createSvgTag({ cellSize: 5, margin: 8, scalable: true });
    } catch (e) {
        // The link is also printed as text under the QR, so nothing is lost
        target.textContent = text;
    }
})();

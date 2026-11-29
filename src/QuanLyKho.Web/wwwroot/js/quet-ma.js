/*
 * Thành phần quét mã dùng chung (Bảng 1.6 dòng 6 của báo cáo).
 * Markup: Views/Shared/_QuetMa.cshtml. Mọi màn hình quét mã dùng chung một thành phần này.
 *
 * - Ô nhập tự lấy focus; máy quét mã vạch (giả lập bàn phím) hoặc ứng dụng quét trên điện thoại gõ mã rồi gửi Enter.
 * - Mỗi lần Enter phát sự kiện "quetma:them" (nổi bọt lên document), xóa ô và trả focus để quét tiếp:
 *       document.addEventListener("quetma:them", function (e) { e.detail.giaTri; e.detail.loaiMa; e.detail.nguon; });
 *   nguon là "ban-phim" hoặc "camera".
 * - Trang báo kết quả cho người dùng bằng QuetMa.bao(phanTu, noiDung, loai), loai là "tot", "loi" hoặc "tin".
 *   Thông báo hiện thành khung có màu; "loi" rung và kêu trầm, "tot" rung nhẹ và kêu cao (kêu chỉ khi quét bằng camera).
 *   Trước khi phát sự kiện, thành phần tự ghi "Đã nhận mã ..." để trang nào không báo gì thì người dùng vẫn thấy phản hồi;
 *   trang báo sau đó sẽ thay thông báo này.
 * - Nếu trình duyệt có BarcodeDetector và trang chạy trên HTTPS (hoặc localhost), nút "Quét bằng camera" hiện ra.
 *   Một mã nằm yên trong khung hình chỉ được tính một lần; phải đưa mã ra khỏi khung khoảng 1,5 giây thì mới tính lại.
 *   Đang quét bằng camera mà trang tải lại (vd. sau khi gửi xác nhận) thì camera tự bật lại, tới khi người dùng bấm "Tắt camera".
 */
(function (global) {
    "use strict";

    var KHOANG_CHONG_TRUNG_MS = 1500;   // mã đã quét phải vắng khỏi khung hình chừng này mới được tính lại
    var CHU_KY_QUET_MS = 250;
    var KHOA_NHO_CAMERA = "quetma:camera";
    var DINH_DANG_UU_TIEN = ["code_128", "ean_13", "ean_8", "code_39", "upc_a", "upc_e", "itf", "qr_code"];
    var amThanh = null;

    function coHoTroCamera() {
        return typeof global.BarcodeDetector === "function" &&
            global.isSecureContext === true &&
            !!(global.navigator && global.navigator.mediaDevices && global.navigator.mediaDevices.getUserMedia);
    }

    function keu(tanSo) {
        try {
            var Ctx = global.AudioContext || global.webkitAudioContext;
            if (!Ctx) { return; }
            amThanh = amThanh || new Ctx();
            var dao = amThanh.createOscillator(), am = amThanh.createGain();
            dao.frequency.value = tanSo;
            am.gain.value = 0.08;
            dao.connect(am); am.connect(amThanh.destination);
            dao.start(); dao.stop(amThanh.currentTime + 0.12);
        } catch (e) { /* không có âm thanh thì thôi */ }
    }

    function rung(mau) {
        try { if (global.navigator && global.navigator.vibrate) { global.navigator.vibrate(mau); } } catch (e) { /* bỏ qua */ }
    }

    // Tìm khung thông báo từ chính nó, từ gốc thành phần, hoặc khung đầu tiên trong trang.
    function timKhung(phanTu) {
        if (phanTu && phanTu.hasAttribute && phanTu.hasAttribute("data-quet-ma-thongbao")) { return phanTu; }
        if (phanTu && phanTu.querySelector) {
            var k = phanTu.querySelector("[data-quet-ma-thongbao]");
            if (k) { return k; }
        }
        return global.document.querySelector("[data-quet-ma-thongbao]");
    }

    function bao(phanTu, noiDung, loai) {
        var khung = timKhung(phanTu);
        if (!khung) { return; }
        loai = loai === "tot" || loai === "loi" ? loai : "tin";
        khung.textContent = noiDung || "";
        khung.className = "quet-ma-tb quet-ma-tb--" + loai;
        void khung.offsetWidth;                    // chạy lại hiệu ứng nháy cả khi nội dung trùng lần trước
        khung.classList.add("quet-ma-tb--moi");
        var goc = khung.closest ? khung.closest("[data-quet-ma]") : null;
        var tuCamera = !!(goc && goc.__nguonCuoi === "camera");
        if (loai === "loi") { rung([90, 60, 90]); if (tuCamera) { keu(220); } }
        else if (loai === "tot") { rung(40); if (tuCamera) { keu(880); } }
    }

    function khoiTao(goc) {
        if (!goc || goc.__quetMaDaKhoiTao) { return; }
        goc.__quetMaDaKhoiTao = true;

        var o = goc.querySelector("[data-quet-ma-input]");
        var nutCamera = goc.querySelector("[data-quet-ma-camera]");
        var video = goc.querySelector("[data-quet-ma-video]");
        var loaiMa = goc.getAttribute("data-loai-ma") || "bienthe";
        if (!o) { return; }

        function them(giaTri, nguon) {
            giaTri = (giaTri || "").trim();
            if (!giaTri) { return false; }
            goc.__nguonCuoi = nguon;
            bao(goc, "Đã nhận mã " + giaTri + ".", "tin");   // trang báo kết quả cụ thể sẽ thay dòng này
            goc.dispatchEvent(new CustomEvent("quetma:them", {
                bubbles: true,
                detail: { giaTri: giaTri, loaiMa: loaiMa, nguon: nguon, goc: goc }
            }));
            return true;
        }

        o.addEventListener("keydown", function (e) {
            if (e.key !== "Enter") { return; }
            e.preventDefault();                       // không gửi form khi quét
            if (them(o.value, "ban-phim")) { o.value = ""; }
            // Trang có thể chuyển focus sang ô số lượng khi đã quét đủ; chỉ trả focus về ô quét khi trang không làm vậy.
            var dangO = global.document.activeElement;
            if (!dangO || dangO === o || dangO === global.document.body) { o.focus(); }
        });

        goc.addEventListener("quetma:focus", function () { o.focus(); });

        if (!global.document.activeElement || global.document.activeElement === global.document.body) {
            o.focus();
        }

        // ---- quét bằng camera (chỉ khi trình duyệt hỗ trợ) ----
        if (!nutCamera || !video || !coHoTroCamera()) { return; }
        nutCamera.hidden = false;

        var luong = null, boDem = null, boQuet = null, dangDoc = false, maGanNhat = "", lucThayCuoi = 0;

        function taoBoQuet() {
            if (boQuet) { return Promise.resolve(boQuet); }
            var lay = typeof global.BarcodeDetector.getSupportedFormats === "function"
                ? global.BarcodeDetector.getSupportedFormats() : Promise.resolve([]);
            return lay.then(function (coSan) {
                var hopLe = DINH_DANG_UU_TIEN.filter(function (d) { return coSan.indexOf(d) >= 0; });
                boQuet = hopLe.length ? new global.BarcodeDetector({ formats: hopLe }) : new global.BarcodeDetector();
                return boQuet;
            }, function () { boQuet = new global.BarcodeDetector(); return boQuet; });
        }

        function nhay() {
            video.classList.remove("quet-ma-video--thay");
            void video.offsetWidth;
            video.classList.add("quet-ma-video--thay");
        }

        function dung() {
            if (boDem) { global.clearInterval(boDem); boDem = null; }
            if (luong) { luong.getTracks().forEach(function (t) { t.stop(); }); luong = null; }
            video.srcObject = null;
            video.hidden = true;
            dangDoc = false; maGanNhat = "";
            nutCamera.textContent = "Quét bằng camera";
            nutCamera.setAttribute("aria-pressed", "false");
        }

        function bat() {
            taoBoQuet()
                .then(function () { return global.navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" } }); })
                .then(function (s) {
                    luong = s;
                    video.srcObject = s;
                    video.hidden = false;
                    nutCamera.textContent = "Tắt camera";
                    nutCamera.setAttribute("aria-pressed", "true");
                    return video.play();
                })
                .then(function () {
                    bao(goc, "Camera đang bật. Đưa mã vạch vào giữa khung hình, giữ yên một chút.", "tin");
                    boDem = global.setInterval(function () {
                        if (!luong || dangDoc || video.readyState < 2) { return; }
                        dangDoc = true;                       // không chồng nhiều lần đọc khi máy chậm
                        boQuet.detect(video).then(function (kq) {
                            dangDoc = false;
                            if (!luong || !kq || !kq.length) { return; }
                            var v = kq[0].rawValue, bayGio = Date.now();
                            var vanCon = v === maGanNhat && bayGio - lucThayCuoi < KHOANG_CHONG_TRUNG_MS;
                            lucThayCuoi = bayGio;
                            if (vanCon) { return; }          // mã cũ vẫn nằm trong khung: không tính lại
                            maGanNhat = v;
                            nhay();
                            them(v, "camera");
                        }).catch(function () { dangDoc = false; /* khung hình lỗi: bỏ qua, quét khung sau */ });
                    }, CHU_KY_QUET_MS);
                })
                .catch(function (loi) {
                    dung();
                    nho(false);
                    bao(goc, "Không mở được camera: " + (loi && loi.message ? loi.message : loi) +
                        ". Hãy cho phép trình duyệt dùng camera, hoặc gõ mã rồi nhấn Enter.", "loi");
                });
        }

        // Nhớ người dùng đang quét bằng camera (theo tab) để trang tải lại sau khi gửi form thì camera tự bật lại,
        // không phải bấm nút sau mỗi lần xác nhận. Chỉ tắt nhớ khi người dùng tự bấm "Tắt camera".
        function nho(bat) {
            try { if (bat) { global.sessionStorage.setItem(KHOA_NHO_CAMERA, "1"); } else { global.sessionStorage.removeItem(KHOA_NHO_CAMERA); } }
            catch (e) { /* trình duyệt chặn lưu trữ: bỏ qua */ }
        }
        function dangNho() {
            try { return global.sessionStorage.getItem(KHOA_NHO_CAMERA) === "1"; } catch (e) { return false; }
        }

        nutCamera.addEventListener("click", function () {
            if (luong) { dung(); nho(false); } else { nho(true); bat(); }
        });
        global.document.addEventListener("visibilitychange", function () { if (global.document.hidden) { dung(); } });
        global.addEventListener("pagehide", dung);
        if (dangNho()) { bat(); }
    }

    function khoiTaoTatCa(goc) {
        Array.prototype.forEach.call((goc || global.document).querySelectorAll("[data-quet-ma]"), khoiTao);
    }

    global.QuetMa = { khoiTao: khoiTao, khoiTaoTatCa: khoiTaoTatCa, bao: bao };

    if (global.document.readyState === "loading") {
        global.document.addEventListener("DOMContentLoaded", function () { khoiTaoTatCa(); });
    } else {
        khoiTaoTatCa();
    }
})(window);

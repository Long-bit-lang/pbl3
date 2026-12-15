// Vài tiện ích nhỏ cho các trang: khóa gửi lặp biểu mẫu tĩnh, và các hàm gọi qua IJSRuntime ("hoSoMat.<tên>").
window.hoSoMat = (() => {
    let cuoiCung = null; // phần tử ngoài hộp thoại có tiêu điểm gần nhất
    let truocHopThoai = null;
    let lanMo = 0; // tăng mỗi lần hộp thoại mở: lần trả tiêu điểm của hộp trước (còn đang chờ) thì thôi
    document.addEventListener('focusin', e => {
        if (!e.target.closest('.nen-hop-thoai')) cuoiCung = e.target;
    });

    // Biểu mẫu tĩnh (method=post: đăng nhập, đăng ký, đổi mật khẩu, đăng xuất) chỉ gửi một lần. Bấm đúp thì trình duyệt
    // bỏ phản hồi của lần gửi đầu (vd cookie mới sau khi đổi mật khẩu) và hiện kết quả sai của lần sau. Biểu mẫu tương
    // tác của Blazor không có method nên không bị ảnh hưởng.
    const khoaGui = (f, khoa) => {
        if (khoa) f.dataset.dangGui = '1'; else delete f.dataset.dangGui;
        for (const nut of f.elements) if (nut.type === 'submit') nut.disabled = khoa;
    };
    document.addEventListener('submit', e => {
        const f = e.target;
        if (!(f instanceof HTMLFormElement) || f.method !== 'post' || e.defaultPrevented) return;
        if (f.dataset.dangGui) { e.preventDefault(); return; }
        khoaGui(f, true);
        setTimeout(() => khoaGui(f, false), 15000); // bấm Dừng hay mạng treo: cho gửi lại
    });
    // Quay lại trang bằng Back (lấy từ bộ nhớ đệm của trình duyệt): mở khóa.
    addEventListener('pageshow', e => {
        if (e.persisted) document.querySelectorAll('form[data-dang-gui]').forEach(f => khoaGui(f, false));
    });

    return {
        // Hộp thoại vừa mở: nhớ nơi có tiêu điểm trước đó (nút vừa bấm có thể đã bị vô hiệu hóa nên lấy từ focusin).
        nhoTieuDiem() {
            truocHopThoai = cuoiCung;
            lanMo++;
        },

        // Hộp thoại vừa đóng: trả tiêu điểm về nơi cũ. Trang có thể chỉ bật lại nút đó ở lần vẽ sau nên chờ tối đa 1 giây;
        // nơi cũ không còn thì đặt vào tiêu đề trang (không cuộn) để Tab đi tiếp từ trang chứ không từ đầu tài liệu.
        // Người dùng đã tự đặt tiêu điểm nơi khác, hay một hộp thoại khác vừa mở, thì thôi.
        traTieuDiem() {
            const e = truocHopThoai, cuaLanMo = lanMo;
            truocHopThoai = null;
            let lan = 0;
            const thu = () => {
                if (cuaLanMo !== lanMo || (document.activeElement && document.activeElement !== document.body)) return;
                if (e && e.isConnected) {
                    if (!e.matches(':disabled')) {
                        e.focus();
                        if (document.activeElement === e) return;
                    }
                    if (++lan < 20) return setTimeout(thu, 50);
                }
                const h1 = document.querySelector('main h1');
                if (h1) {
                    h1.tabIndex = -1;
                    h1.focus({ preventScroll: true });
                }
            };
            setTimeout(thu);
        },

        // Ô nhập của hộp nhập chuỗi: đặt tiêu điểm và chọn sẵn chữ mặc định để gõ đè được ngay.
        chonHet(e) {
            if (!e) return;
            e.focus();
            e.select();
        },

        // Khung cuộn flex-direction: column-reverse: scrollTop 0 là đáy (tin mới nhất).
        cuonXuongCuoi(e) { if (e) e.scrollTop = 0; },
    };
})();

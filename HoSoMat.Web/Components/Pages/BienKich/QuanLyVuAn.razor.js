// Ctrl+S (⌘S trên máy Mac) ở trang Quản lý vụ án = bấm "Lưu", như phím tắt của bản desktop.
export function ganPhimTat(khung, dotnet) {
    const nghe = e => {
        // Trang đã bị gỡ (chuyển sang trang khác): thôi nghe, trả Ctrl+S về cho trình duyệt.
        if (!khung.isConnected) {
            document.removeEventListener('keydown', nghe);
            return;
        }
        // Đúng Ctrl+S như bản desktop: Ctrl+Shift+S, Ctrl+Alt+S là phím của trình duyệt. e.key có thể thiếu (sự kiện giả
        // của tự điền mật khẩu/biểu mẫu).
        if (!(e.ctrlKey || e.metaKey) || e.altKey || e.shiftKey || e.key?.toLowerCase() !== 's') {
            return;
        }
        e.preventDefault();
        // Ô nhập chỉ gửi giá trị khi mất tiêu điểm (sự kiện change): bỏ tiêu điểm trước để chữ vừa gõ tới máy chủ
        // trước lệnh lưu (cùng một kết nối nên đúng thứ tự), xong thì trả lại ô đó. Nút, nút cây thì giữ nguyên tiêu điểm.
        let dangGo = document.activeElement;
        if ((dangGo instanceof HTMLInputElement || dangGo instanceof HTMLTextAreaElement
             || dangGo instanceof HTMLSelectElement) && khung.contains(dangGo)) {
            dangGo.blur();
        } else {
            dangGo = null;
        }
        // Lần vẽ cuối tới trước kết quả này. Trang tự đặt tiêu điểm (ô nhập sai) thì lệnh đó vẫn thắng: tới sau thì đè,
        // tới trước thì tiêu điểm đã rời <body>.
        dotnet.invokeMethodAsync('LuuBangPhimTat').then(() => {
            if (dangGo?.isConnected && !dangGo.matches(':disabled') && document.activeElement === document.body) {
                dangGo.focus();
            }
        }).catch(() => { });
    };
    document.addEventListener('keydown', nghe);
}

// Chân form dính đáy màn hình. Ô nhận tiêu điểm được cuộn lên trên nó nhờ scroll-margin-bottom (QuanLyVuAnForm.razor.css),
// trừ ô nhiều dòng: với ô đó trình duyệt chỉ cuộn cho thấy dấu nháy, nên ô có thể nằm ngay dưới chân form. Cuộn cả ô.
export function cuonONhieuDong(khung) {
    khung.addEventListener('focusin', e => {
        if (e.target instanceof HTMLTextAreaElement) {
            e.target.scrollIntoView({ block: 'nearest' });
        }
    });
}

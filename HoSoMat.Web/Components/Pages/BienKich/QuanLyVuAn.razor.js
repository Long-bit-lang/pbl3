// Ctrl+S (⌘S trên máy Mac) ở trang Quản lý vụ án = bấm "Lưu", như phím tắt của bản desktop.
export function ganPhimTat(khung, dotnet) {
    const nghe = e => {
        // Trang đã bị gỡ (chuyển sang trang khác): thôi nghe, trả Ctrl+S về cho trình duyệt.
        if (!khung.isConnected) {
            document.removeEventListener('keydown', nghe);
            return;
        }
        // e.key có thể thiếu (sự kiện giả của tự điền mật khẩu/biểu mẫu).
        if (!(e.ctrlKey || e.metaKey) || e.altKey || e.key?.toLowerCase() !== 's') {
            return;
        }
        e.preventDefault();
        // Ô nhập chỉ gửi giá trị khi mất tiêu điểm (sự kiện change): bỏ tiêu điểm trước để chữ vừa gõ tới máy chủ
        // trước lệnh lưu (cùng một kết nối nên đúng thứ tự).
        const dangGo = document.activeElement;
        if (dangGo instanceof HTMLElement && khung.contains(dangGo)) {
            dangGo.blur();
        }
        dotnet.invokeMethodAsync('LuuBangPhimTat').catch(() => { });
    };
    document.addEventListener('keydown', nghe);
}
